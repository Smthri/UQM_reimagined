using System;
using UQM.Campaign;
using UQM.Dialogue;
using UQM.SolarSystem;
using UQM.Title;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using static UQM.Title.GameLanguage;

namespace UQM.PlanetSurface
{
    public sealed class PlanetSurfaceScene : MonoBehaviour
    {
        [Header("Direct play in the editor")]
        public TextAsset startingSystem;
        public int planetIndex;
        [Tooltip("Use -1 for the planet itself.")]
        public int moonIndex = -1;
        [Header("Presentation")]
        public Texture2D type;
        public Material drive;
        [SerializeField] LanderShield shieldPrefab;
        [SerializeField] DustProfiles dustProfiles;
        public SurfaceImages images;
        public AudioClip printClip;

        public enum Mode { Orbit, Descending, Exploring, Ascending, Destroyed, Leaving }
        public Mode State { get; private set; }
        public Survey Survey { get; private set; }
        public float Flight { get; private set; }
        public bool Moving => State == Mode.Exploring && !Reporting && Trip.Throttle != Vector2.zero;
        public bool Reporting => hud && hud.Reporting;

        Expedition Trip => Survey.Trip;
        SurveyHud hud;
        bool scansChanged;
        SurfaceView view;
        Action resume;
        float explosion = -1;
        AudioSource music, sounds, engine, failure;
        float engineGain;
        readonly AudioClip[] clips = new AudioClip[(int)Cue.RobotBlast + 1];

        void Start()
        {
            SurfaceSave restored = null;
            var flight = FindAnyObjectByType<SolarSystemScene>();
            if (flight && flight.Visiting != null)
            {
                Survey = flight.Visiting;
                SceneManager.SetActiveScene(gameObject.scene);
                resume = flight.SuspendFlight();
            }
            else
            {
                var profile = PlayerProfile.EnterSurface();
                Survey = profile.ResumeSurface(out restored);
                if (Survey == null)
                {
                    var star = StarSystem.Read(startingSystem);
                    var planet = star.planets[planetIndex];
                    World world = moonIndex < 0 ? planet : planet.moons[moonIndex];
                    if (world.surface == null) throw new ArgumentException("Select a planet or natural satellite");
                    Survey = profile.Visit(star,planetIndex,moonIndex);
                }
            }

            var settings = TitleSettings.Current;
            var cam = Camera.main;
            settings.ApplyGraphics(cam,FindAnyObjectByType<Volume>());
            music = gameObject.AddComponent<AudioSource>();
            music.clip = Resources.Load<AudioClip>("SurfaceAudio/orbit" + (Survey.World.typeId % 5 + 1));
            music.loop = true;
            music.Play();
            sounds = gameObject.AddComponent<AudioSource>();
            failure = gameObject.AddComponent<AudioSource>();
            failure.clip = Resources.Load<AudioClip>("SurfaceAudio/failure");
            engine = gameObject.AddComponent<AudioSource>();
            engine.clip = Resources.Load<AudioClip>("SurfaceAudio/engine");
            engine.loop = true;
            ApplyAudio(settings);
            string[] ids = { "bit","qua","lig","hot","hrt","sht","hit","can","get","ful","lau","awa","die" };
            for (int i = 0; i < ids.Length; ++i)
                clips[i] = Resources.Load<AudioClip>("SurfaceAudio/land_" + ids[i]);
            clips[(int)Cue.RobotBlast] = Resources.Load<AudioClip>("Audio/Battle/01 shipdies");
            Trip.Sound += Play;
            Trip.Collected += Collect;
            view = new SurfaceView(transform, cam, Survey, drive, images, shieldPrefab, dustProfiles);
            hud = SurveyHud.Create(this, view);
            Trip.ShieldHit += Deflect;
            if (restored?.Present == true)
            {
                State = restored.SceneMode;
                Flight = restored.Flight;
                explosion = restored.Explosion;
                hud.ShowScans(restored.ScanMenu);
                if (restored.Report.Page > 0) hud.Report.Restore(restored.Report);
            }
            else Survey.Profile.Save();
            // Opening a shielded world still shows the coarse orbital readings.
            if (flight && Survey.World.shielded) failure.Play();
            Refresh();
        }

        internal void ApplyAudio(TitleSettings settings)
        {
            music.volume = settings.MusicVolume;
            failure.volume = sounds.volume = settings.EffectsVolume;
            engine.volume = sounds.volume * .45f * engineGain;
        }

        public bool SaveManual() => Survey != null && State != Mode.Leaving &&
            Survey.Profile.SaveManual(Survey.Capture(State, Flight, explosion,
                Reporting ? hud.Report.Capture() : default, hud.ScanMenu));

        void Play(Cue cue)
        {
            sounds.PlayOneShot(clips[(int)cue]);
            if (cue == Cue.Full) hud.Notify(Text("Hold full","Отсек заполнен"));
            if (cue == Cue.Hurt)
            {
                view.Shield.Hide();
                hud.Damage();
            }
        }

        void Deflect(LanderUpgrade shield)
        {
            view.Shield.Flash();
            hud.Shield(shield);
        }

        internal void PrintCharacter() => sounds.PlayOneShot(printClip,.55f);

        void Collect(Site site)
        {
            bool report = !string.IsNullOrWhiteSpace(site.Report);
            // Zex's Beauty awards bio data and transmits a report in the same tick.
            if (site.Retrieved > 0 || !report) hud.ShowPickup(site);
            if (report) hud.Report.Open(site.Name,site.Report);
        }

        public void OpenScans()
        {
            if (State != Mode.Orbit || Survey.Scanning) return;
            if (Survey.World.shielded) failure.Play();
            hud.ShowScans(true);
        }

        public void Scan(int kind = -1)
        {
            if (State != Mode.Orbit || Survey.Scanning) return;
            if (!hud.ScanMenu) hud.ShowScans(true);
            if (Survey.World.shielded) failure.Play();
            else Survey.Scan(kind);
        }

        public void Sweep(float dt, bool skip)
        {
            int channel = Survey.Channel;
            Survey.Sweep(dt,skip);
            if (Survey.Channel != channel) scansChanged = true;
        }

        internal void CloseScans()
        {
            if (Survey.Scanning) return;
            hud.ShowScans(false);
            SaveScans();
        }

        void SaveScans()
        {
            if (scansChanged && Survey.Profile.Save()) scansChanged = false;
        }

        public void Launch()
        {
            if (State != Mode.Orbit || Survey.Scanning) return;
            // Leaving the menu to land must preserve the pre-launch fuel and crew.
            if (Trip.CanLaunch) SaveScans();
            if (!Trip.Launch(Survey.Target))
            {
                failure.Play();
                return;
            }
            State = Mode.Descending;
            explosion = -1;
            hud.Notify("");
        }

        public void Recall()
        {
            if (State != Mode.Exploring || Reporting) return;
            Trip.Return();
            Survey.Profile.Save();
            State = Mode.Ascending;
        }

        public void Leave()
        {
            if (State != Mode.Orbit || SceneFade.Busy || DialogueScene.Busy) return;
            Survey.Profile.Save();
            State = Mode.Leaving;
            if (resume == null)
                SceneFade.Load("Solar System");
            else SceneFade.Change(() =>
            {
                var scene = gameObject.scene;
                foreach (var root in scene.GetRootGameObjects()) root.SetActive(false);
                resume();
                return SceneManager.UnloadSceneAsync(scene);
            });
        }

        void Update()
        {
            if (PauseMenu.Blocked || SceneFade.Busy || DialogueScene.Busy) return;
            var keys = Keyboard.current;
            bool cancel = keys?.backspaceKey.wasPressedThisFrame == true;
            bool enter = keys?.enterKey.wasPressedThisFrame == true;
            float dt = GameplayTime.Delta;
            if (hud.Profile.HandleInput()) return;
            if (Reporting)
            {
                if (State == Mode.Exploring) Refresh();
                if (cancel && State == Mode.Orbit) hud.Report.gameObject.SetActive(false);
                else if (enter || cancel || keys?.spaceKey.wasPressedThisFrame == true) hud.Report.Next();
                return;
            }
            if (State == Mode.Orbit && keys?.pKey.wasPressedThisFrame == true)
            {
                hud.Profile.Open();
                return;
            }
            if (State == Mode.Orbit && !Survey.Scanning && keys?.lKey.wasPressedThisFrame == true)
            {
                hud.Profile.OpenLog();
                return;
            }
            switch (State)
            {
                case Mode.Orbit:
                    if (Survey.Scanning)
                        Sweep(dt,cancel || enter || keys?.spaceKey.wasPressedThisFrame == true);
                    else if (cancel && hud.ScanMenu) CloseScans();
                    else if (cancel) { Leave(); return; }
                    else if (enter) Launch();
                    else if (keys != null) SurveyInput(keys,dt);
                    break;
                case Mode.Descending:
                    float remaining = (1-Flight)*2.35f;
                    Flight = Mathf.MoveTowards(Flight,1,dt/2.35f);
                    if (Flight >= 1)
                    {
                        State = Mode.Exploring;
                        if (dt > remaining) Drive(keys,dt-remaining);
                    }
                    break;
                case Mode.Exploring:
                    if (cancel || Trip.TakeoffRequested || keys?.rKey.wasPressedThisFrame == true ||
                        Mouse.current?.rightButton.wasPressedThisFrame == true) Recall();
                    else Drive(keys,dt);
                    break;
                case Mode.Destroyed:
                    explosion += dt/.75f;
                    if (explosion < 1) break;
                    State = Mode.Ascending;
                    dt = (explosion-1)*.75f;
                    explosion = 1;
                    goto case Mode.Ascending;
                case Mode.Ascending:
                    Flight = Mathf.MoveTowards(Flight,0,dt/2.15f);
                    if (Flight <= 0)
                    {
                        State = Mode.Orbit;
                        if (Survey.Pluto && Survey.Profile.Story["FOUND_PLUTO_SPATHI"] == 1)
                            DialogueScene.Open(Survey.Profile,new DialogueRequest("spathi",EncounterContext.Pluto)
                                .Near(Hyperspace.StarCatalog.Sol,8),
                                _ => { if (this) Refresh(); });
                    }
                    break;
                case Mode.Leaving: return;
            }
            Refresh();
        }

        static Vector2 Direction(Keyboard keys)
        {
            Vector2 move = Vector2.zero;
            if (keys.wKey.isPressed || keys.upArrowKey.isPressed) move.y++;
            if (keys.sKey.isPressed || keys.downArrowKey.isPressed) move.y--;
            if (keys.aKey.isPressed || keys.leftArrowKey.isPressed) move.x--;
            if (keys.dKey.isPressed || keys.rightArrowKey.isPressed) move.x++;
            return move;
        }

        void SurveyInput(Keyboard keys, float dt)
        {
            if (keys.digit1Key.wasPressedThisFrame) Scan(0);
            else if (keys.digit2Key.wasPressedThisFrame) Scan(1);
            else if (keys.digit3Key.wasPressedThisFrame) Scan(2);
            else if (keys.digit4Key.wasPressedThisFrame) Scan();
            else if (Trip.CanLaunch)
            {
                var move = Direction(keys);
                if (move == Vector2.zero) return;
                // The chart starts at the north pole. Only longitude wraps.
                move.y = -move.y;
                Survey.Target = Expedition.Bound(Survey.Target + move * dt * (keys.shiftKey.isPressed ? 6 : 44));
                hud.InspectTarget();
            }
        }

        void Drive(Keyboard keys, float dt)
        {
            Vector2 move = Vector2.zero;
            bool fire = false;
            if (keys != null)
            {
                // Forward and starboard are local to the current mouse bearing.
                move = Direction(keys);
                fire = keys.spaceKey.isPressed || keys.leftCtrlKey.isPressed;
            }
            float aim = Trip.Heading;
            var mouse = Mouse.current;
            if (mouse != null)
            {
                Vector2 pointer = mouse.position.ReadValue();
                Vector2 d = pointer - (Vector2)Camera.main.WorldToScreenPoint(view.LanderPosition);
                if (d.sqrMagnitude > 4) aim = Mathf.Atan2(d.x,d.y) * Mathf.Rad2Deg;
                fire |= hud.OverTerrain(pointer) && (mouse.leftButton.isPressed || mouse.leftButton.wasPressedThisFrame);
            }
            Trip.Advance(dt,aim,move,fire);
            if (Trip.Lost)
            {
                State = Mode.Destroyed;
                Survey.Profile.Save();
                explosion = 0;
            }
        }

        // A separate loop keeps the engine under the weapon and hazard cues.
        // Run during reports and takeoff too so interrupted thrust fades out.
        void LateUpdate()
        {
            if (PauseMenu.Blocked) return;
            bool thrust = Moving;
            if (!thrust && engineGain == 0) return;
            engineGain = Mathf.MoveTowards(engineGain, thrust ? 1 : 0, GameplayTime.Delta * 10);
            engine.volume = sounds.volume * .45f * engineGain;
            engine.pitch = Mathf.Lerp(.50f,.88f,Trip.Velocity.magnitude / Trip.MaxSpeed);
            if (engineGain == 0) engine.Stop();
            else if (!engine.isPlaying) engine.Play();
        }

        void Refresh()
        {
            view.Draw(Flight,Moving,explosion,State==Mode.Ascending,Reporting);
            hud.Refresh();
        }

        void OnDestroy()
        {
            if (Survey != null)
            {
                Trip.Sound -= Play;
                Trip.Collected -= Collect;
                Trip.ShieldHit -= Deflect;
            }
            view?.Dispose();
        }
    }
}
