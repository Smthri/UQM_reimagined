using System;
using System.Linq;
using UQM.Campaign;
using UQM.Dialogue;
using UQM.Hyperspace;
using UQM.PlanetSurface;
using UQM.Title;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace UQM.SolarSystem
{
    public sealed partial class SolarSystemScene : MonoBehaviour
    {
        [Tooltip("Any system JSON from SolarSystem/Resources/StarSystems")]
        public TextAsset startingSystem;
        public AudioClip music, printClip;
        public Material drive;
        public Texture2D type;
        public StarSystem Current { get; private set; }
        public StarHeader[] Stars { get; private set; }
        public Transform Ship { get; private set; }
        public Camera View { get; private set; }
        public int Destination { get; private set; } = -1;
        public float Zoom { get; private set; }
        public float SunZoom { get; private set; }
        public int Nearest { get; private set; }
        internal Orrery.Orbit Nearby => system.planets[Nearest];
        public Vector2 PlanetPosition(int i) => system.planets[i].Position;

        Orrery system;
        Orrery.Orbit touching;
        public PlayerProfile Profile { get; private set; }
        internal Survey Visiting { get; private set; }
        NavigationHud hud;
        PlanetHalo selection, hover;
        FlagshipExhaust exhaust;
        GameplayClock clock;
        double elapsed;
        Vector2 position, velocity, offset, focus;
        float heading, bank, zoomVelocity, solarZoomVelocity;
        // Interpolate the view only. Navigation, patrols and saves always
        // use the last completed simulation step.
        (Vector2 position, Vector2 center, float heading, float bank, float zoom, float sunZoom, double time) previous;
        Vector2 center;
        DriveClock driveClock;
        float TravelScale => Mathf.Lerp(1, .25f, Mathf.Max(Zoom, SunZoom));
        public Vector2 Velocity => velocity;
        const float CameraZ = -300;

        void Awake()
        {
            Profile = PlayerProfile.EnterGame();
            if (Profile.ResumeScene != "Solar System")
            {
                // Direct Play can resume a captain anywhere in the campaign.
                enabled = false;
                SceneFade.Load(Profile.ResumeScene, fromBlack:true);
                return;
            }
            View = Camera.main;
            var settings = TitleSettings.Current;
            settings.ApplyGraphics(View,FindAnyObjectByType<Volume>());
            var audio = gameObject.AddComponent<AudioSource>();
            audio.clip = music;
            audio.volume = settings.MusicVolume;
            audio.loop = true;
            audio.Play();
            Stars = StarCatalog.All;
            Ship = FlagshipModel.Create(transform, Profile.Ship).transform;
            exhaust = new FlagshipExhaust(Ship, drive);
            selection = new PlanetHalo(transform);
            hover = new PlanetHalo(transform);
            hud = NavigationHud.Create(this);
            var saved = Array.Find(Stars, s => s.id == Profile.CurrentStar);
            Load(saved?.asset ?? startingSystem);
            SceneFade.Arrival?.Bind(View, hud, zoomIn: true);
            // ChangeSpace commits the destination before unloading HyperSpace.
            // Complete that checkpoint with the actual draw and patrol tracks.
            if (Profile.Arriving)
            {
                Profile.Arriving = false;
                CaptureFlight();
                if (!Profile.Save()) hud.SaveFailed();
            }
        }

        public void LoadSystem(int id)
        {
            var star = Array.Find(Stars, s => s.id == id);
            if (star == null) throw new ArgumentOutOfRangeException(nameof(id));
            Load(star.asset);
        }

        void Load(TextAsset config)
        {
            Current = StarSystem.Read(config);
            Profile.CurrentStar = Current.id;
            for (int i = 0; i < Current.planets.Length; i++)
            {
                var planet = Current.planets[i];
                planet.shielded = Profile.Quests.Shielded(Current.id,i,-1,planet.shielded);
            }
            system?.Dispose();
            system = new Orrery(transform, Current);
            elapsed = heading = bank = 0;
            clock = default;
            driveClock = default;
            Zoom = SunZoom = zoomVelocity = solarZoomVelocity = 0;
            Destination = -1;
            focus = velocity = Vector2.zero;
            position = new Vector2(0, -system.extent * .54f);
            RestoreFlight();
            system.Place(elapsed, Zoom, position);
            LoadPatrols();
            hud.Populate();
            Tick(0);
        }

        public void FlyTo(int planet)
        {
            Destination = planet;
            // Hold station alongside the moving world once we reach it.
            float side = position.x < PlanetPosition(planet).x ? -1 : 1;
            offset = new Vector2(2.55f * side, -.6f);
        }

        public void LeaveSystem(int course = HyperFlight.Manual)
        {
            if (Visiting != null || SceneFade.Busy || DialogueScene.Busy) return;
            var departure = HyperFlight.Depart(Current, course, heading);
            if (Profile.ChangeSpace(departure))
                SceneFade.Travel(Profile.ResumeScene, View, Warp);
            else hud.SaveFailed();
        }

        void Update()
        {
            if (PauseMenu.Blocked || Visiting != null || SceneFade.Busy || DialogueScene.Busy) return;
            if (DialogueEncounters.ForcedCall(Profile) is { } forced)
            {
                Hail(forced);
                return;
            }
            if (hud.HandleReport() || hud.HandleMenu())
            {
                selection.Show(default, 0, 0);
                hover.Show(default, 0, 0);
                return;
            }
            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame &&
                View.pixelRect.Contains(mouse.position.ReadValue()) && !hud.OverScan(mouse.position.ReadValue()))
            {
                var screen = mouse.position.ReadValue();
                var body = PickBody(screen);
                if (PickPatrol(screen, body) is { } patrol)
                {
                    OpenPatrol(patrol);
                }
                else
                {
                    if (EnterOrbit(body)) return;
                    int pick = Array.IndexOf(system.planets, body);
                    if (pick >= 0) FlyTo(pick);
                }
            }
            Tick(GameplayTime.Delta);
        }

        public int Pick(Vector2 screen) => Array.IndexOf(system.planets, PickBody(screen));

        internal void Hail(DialogueRequest request)
        {
            if (Visiting != null || SceneFade.Busy || DialogueScene.Busy) return;
            if (request.Fleet == null && IsPatrolCall(request))
            {
                if (PatrolFor(request.Group) is { } responder)
                {
                    if (request.Orbit.HasValue && InHailRange(responder.Position)) Meet(responder,request);
                    else OpenPatrol(responder,request);
                }
                return;
            }
            hud.CloseContact();
            if (request.Context is EncounterContext.Home or EncounterContext.GuardedSite)
                Profile.Patrols.AllClear(request.Group switch {
                    "safeones" => "spathi", "talkingpet" => "umgah", _ => request.Group
                });
            CaptureFlight();
            if (request.Group == "starbase" && Profile.Quests.Starbase.Available)
            {
                if (Profile.DockFromOrbit()) SceneFade.Load(Profile.ResumeScene);
                else hud.SaveFailed();
                return;
            }
            // Like closestPlanetInterPlanetary in solarsys.c, use the world
            // nearest the flagship at contact unless a specific body was hailed.
            if (!request.Orbit.HasValue && request.Position == StarCatalog.Position(Current))
                request = request.Near(Current,Nearest);
            var driveSlots = Profile.Ship.DriveSlots;
            var jets = Profile.Ship.JetSlots;
            var spine = Profile.Ship.ModuleSlots;
            bool bomb = Profile.Ship.BombInstalled;
            DialogueScene.Open(Profile, request, outcome => {
                if (!this) return;
                if (request.Fleet?.Complete(Profile, outcome) == false) hud.SaveFailed();
                if (Current.special == "CHMMR") system.planets[1].SetShield(!Profile.Quests.Chmmr.Unleashed);
                hud.ContactEnded(outcome);
                // Melnorme rescue and Chmmr upgrades can change the fitted hull.
                if (bomb == Profile.Ship.BombInstalled && driveSlots.SequenceEqual(Profile.Ship.DriveSlots) &&
                    jets.SequenceEqual(Profile.Ship.JetSlots) &&
                    spine.SequenceEqual(Profile.Ship.ModuleSlots))
                {
                    FlagshipModel.RefreshFuel(Ship, Profile.Ship);
                    return;
                }
                var old = Ship;
                Ship = FlagshipModel.Create(transform, Profile.Ship).transform;
                Ship.SetPositionAndRotation(old.position, old.rotation);
                Ship.localScale = old.localScale;
                exhaust = new FlagshipExhaust(Ship,drive);
                old.gameObject.SetActive(false);
                Destroy(old.gameObject);
            });
        }

        Orrery.Orbit PickBody(Vector2 screen)
        {
            float pixelsPerUnit = View.pixelHeight / (2 * View.orthographicSize);
            float padding = Mathf.Max(4, View.pixelHeight * .008f);
            float best = float.PositiveInfinity;
            bool direct = false;
            Orrery.Orbit hit = null;
            void Consider(Orrery.Orbit body, float minimum)
            {
                Vector2 pixel = View.WorldToScreenPoint(body.Position);
                float distance = Vector2.Distance(screen, pixel);
                float radius = body.Diameter * .5f * pixelsPerUnit;
                if (distance > Mathf.Max(minimum, radius + padding)) return;
                // Don't let the extra padding of one target steal a direct
                // hit on its neighbour. Break ties by distance to the centre.
                bool inside = distance <= radius;
                if (!inside && direct) return;
                if (inside == direct && distance >= best) return;
                direct = inside;
                best = distance;
                hit = body;
            }

            foreach (var planet in system.planets)
                Consider(planet, Mathf.Max(12, View.pixelHeight * .018f));
            foreach (var moon in Nearby.moons)
                if (hud.HasAction(moon)) Consider(moon, 8);
            return hit;
        }

        internal bool InOrbitRange(Orrery.Orbit body)
        {
            if (Intercepting || Zoom < .65f || body == null || !body.Visible) return false;
            var planet = system.planets[Nearest];
            return Vector2.Distance(position, planet.Position) < 7 &&
                (body == planet || Array.IndexOf(planet.moons, body) >= 0);
        }

        internal DialogueRequest? OrbitContact(Orrery.Orbit body) => DialogueEncounters.OrbitAt(
            Current,Nearest,Array.IndexOf(Nearby.moons,body),Profile);

        // In the remake, starbase hails and docking require a HUD command.
        // A collision or model click can still trigger other orbital encounters.
        internal bool EnterOrbit(Orrery.Orbit body, bool fromButton = false)
        {
            if (Visiting != null || SceneFade.Busy || DialogueScene.Busy || !InOrbitRange(body)) return false;
            if (OrbitContact(body) is { } contact)
            {
                if (body.data.IsStarbase && !fromButton) return false;
                Hail(contact);
            }
            else if (!string.IsNullOrEmpty(body.data.orbitReport)) hud.ShowReport(body.data);
            else if (fromButton && body.data.surface != null)
            {
                int moon = Array.IndexOf(Nearby.moons,body);
                CaptureFlight();
                Visiting = Profile.Visit(Current,Nearest,moon);
                SceneFade.Load("Planet Surface", LoadSceneMode.Additive);
            }
            else return false;
            return true;
        }

        // Like CheckIntersect in solarsys.c, only trigger on first contact
        // with the body. Restoring a save or ending a call inside it is safe.
        // Autopilot parks alongside a planet so its moons remain reachable.
        void CheckOrbitalContact(float dt)
        {
            bool Touches(Orrery.Orbit body) => body.Visible &&
                Vector2.Distance(position,body.Position) <= .5f * (body.Diameter + 1.05f);

            Orrery.Orbit hit = null;
            if (InOrbitRange(Nearby))
            {
                if (Touches(Nearby)) hit = Nearby;
                else foreach (var moon in Nearby.moons)
                    if (Touches(moon)) { hit = moon; break; }
            }
            if (hit == touching) return;
            touching = hit;
            if (hit != null && dt > 0 && Destination < 0) EnterOrbit(hit);
        }

        // Suspend just the active roots so we can restore the exact flight,
        // including orbital phase, destination and momentum, on leaving orbit.
        internal Action SuspendFlight()
        {
            var active = Array.FindAll(gameObject.scene.GetRootGameObjects(), root => root.activeSelf);
            foreach (var root in active) root.SetActive(false);
            return () => {
                SceneManager.SetActiveScene(gameObject.scene);
                foreach (var root in active) root.SetActive(true);
                FlagshipModel.RefreshFuel(Ship, Profile.Ship);
                Visiting = null;
            };
        }

        void UpdateHighlights()
        {
            hud.NearbyScans();
            var selected = Destination >= 0 ? system.planets[Destination] : null;
            var mouse = Mouse.current;
            Orrery.Orbit pointed = null;
            SystemPatrolState.Group patrol = null;
            if (mouse != null)
            {
                Vector2 point = mouse.position.ReadValue();
                if (View.pixelRect.Contains(point) && !hud.OverScan(point))
                {
                    pointed = PickBody(point);
                    patrol = PickPatrol(point, pointed);
                    if (patrol != null) pointed = null;
                }
            }
            hud.Refresh(Array.IndexOf(system.planets, pointed), pointed, patrol);
            ShowTrader(patrol);
            var highlighted = pointed ?? hud.ScanTarget;
            selection.Show(selected?.Position ?? default, selected?.Diameter ?? 0, selected != null ? 1 : 0);
            bool showHover = highlighted != null && highlighted != selected;
            if (patrol != null) hover.Show(patrol.Position,GroupDiameter,.8f);
            else hover.Show(highlighted?.Position ?? default, highlighted?.Diameter ?? 0, showHover ? .45f : 0);
        }

        void Tick(float dt)
        {
            View.rect = NavigationHud.Viewport();
            if (dt == 0)
            {
                Advance(0);
                previous = (position, center, heading, bank, Zoom, SunZoom, elapsed);
            }
            int count = dt > 0 ? clock.Advance(dt) : 0;
            for (int i = 0; i < count; ++i)
            {
                previous = (position, center, heading, bank, Zoom, SunZoom, elapsed);
                Advance(GameplayTime.Step);
                if (SceneFade.Busy || DialogueScene.Busy || hud.Reporting) break;
            }

            float t = SceneFade.Busy || DialogueScene.Busy ? 1 : clock.Alpha;
            Vector2 hull = Vector2.Lerp(previous.position, position, t);
            var rotation = Quaternion.Euler(0, 0, Mathf.LerpAngle(previous.heading, heading, t)) *
                Quaternion.AngleAxis(Mathf.Lerp(previous.bank, bank, t), Vector3.up);
            Ship.SetPositionAndRotation(new Vector3(hull.x, hull.y, -10), rotation);
            Vector2 camera = Vector2.Lerp(previous.center, center, t);
            View.transform.position = new Vector3(camera.x, camera.y, CameraZ);
            float zoom = Mathf.Lerp(previous.zoom, Zoom, t);
            ApplyLens(View.aspect, zoom, Mathf.Lerp(previous.sunZoom, SunZoom, t));
            system.Place(previous.time + (elapsed - previous.time) * t, zoom, hull);
            system.Background(camera);
            UpdateHighlights();
        }

        void Advance(double seconds)
        {
            elapsed += seconds;
            Profile.Clock.Advance(seconds);
            if (seconds > 0 && DialogueEncounters.ForcedCall(Profile) is { } forced)
            {
                Hail(forced);
                return;
            }
            float dt = (float)seconds;
            system.Place(elapsed, Zoom, position);
            // The first tick places the restored ship without advancing its
            // momentum or cancelling a saved course because a key is held.
            if (dt > 0) Fly(seconds);
            else exhaust.SetThrust(0, 0);
            float closest = float.PositiveInfinity;
            for (int i = 0; i < system.planets.Length; i++)
            {
                float d = Vector2.Distance(position, PlanetPosition(i));
                if (d >= closest) continue;
                closest = d;
                Nearest = i;
            }

            // No view swap or teleport at the boundary. Zoom follows proximity even
            // when passing a different planet en route to the selected destination.
            float target = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(13, 3, closest));
            if (dt > 0) Zoom = Mathf.SmoothDamp(Zoom, target, ref zoomVelocity, .23f, Mathf.Infinity, dt);
            // The system view closes in on the central star first. A nearby
            // planet can take over at any point without a change of camera.
            float solarTarget = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(
                system.extent * .45f, system.sunRadius + 2, position.magnitude));
            if (dt > 0) SunZoom = Mathf.SmoothDamp(SunZoom, solarTarget, ref solarZoomVelocity, .3f, Mathf.Infinity, dt);
            ApplyLens(View.aspect);
            center = position * Mathf.Lerp(.55f * SunZoom, 1, Zoom);
            // Near a planet ease towards the midpoint, without snapping if
            // two planets exchange nearest status.
            Vector2 bias = Vector2.ClampMagnitude(PlanetPosition(Nearest) - position, 3);
            focus = Vector2.Lerp(focus, bias * .47f, 1 - Mathf.Exp(-6 * dt));
            center += focus * Zoom * Zoom;
            CheckMessenger();
            CheckOrbitalContact(dt);
            if (dt == 0 || !SceneFade.Busy && !DialogueScene.Busy && !hud.Reporting) UpdatePatrols(seconds);
        }

        public void ApplyLens(float aspect) => ApplyLens(aspect, Zoom, SunZoom);

        void ApplyLens(float aspect, float zoom, float sunZoom)
        {
            float wide = system.extent * Mathf.Max(.64f, 1.04f / aspect);
            float close = Mathf.Max(5.5f, 8.85f / aspect);
            float stellar = system.sunRadius * Mathf.Max(3.2f, 4f / aspect);
            float systemSize = Mathf.Lerp(wide, stellar, sunZoom);
            View.orthographicSize = Mathf.Lerp(systemSize, close, zoom);
            Ship.localScale = Vector3.one * Mathf.Lerp(systemSize * .093f, 1.05f, zoom);
        }

        void Fly(double seconds)
        {
            float dt = (float)seconds;
            var keys = Keyboard.current;
            float thrust = 0, turn = 0;
            bool brake = false;
            if (keys != null)
            {
                turn = keys.aKey.ReadValue() - keys.dKey.ReadValue();
                thrust = keys.wKey.ReadValue() - keys.sKey.ReadValue();
                brake = keys.spaceKey.isPressed;
            }
            if (thrust != 0 || turn != 0 || brake) Destination = -1;

            // Like ipdisp.c, scale displacement for close maneuvers while
            // preserving the stored momentum through changes of zoom.
            float travelScale = TravelScale;
            float step = Profile.Ship.DegreesPerSecond * dt;
            Vector2? course = null;
            if (Destination >= 0)
            {
                var orbit = system.planets[Destination];
                Vector2 delta = orbit.Position + offset - position;
                bool holding = delta.sqrMagnitude < 1;
                Vector2 direction = holding ? orbit.Position - position : delta;
                float bearing = Mathf.Atan2(-direction.x, direction.y) * Mathf.Rad2Deg;
                turn = step > 0 ? Mathf.Clamp(Mathf.DeltaAngle(heading, bearing) / step, -1, 1) : 0;
                heading += turn * step;
                Vector2 forward = Quaternion.Euler(0, 0, heading) * Vector3.up;
                // As in HyperSpace, brake while the fitted jets turn the bow
                // onto a new course. At the parking offset, match the planet's
                // motion while facing it so a slow turn cannot break orbit.
                Vector2 desired = Vector2.zero;
                if (holding || Vector2.Dot(forward, delta.normalized) >= .999f)
                {
                    float approach = Mathf.Sqrt(2 * DriveClock.Acceleration * travelScale * delta.magnitude);
                    desired = (orbit.Velocity + Vector2.ClampMagnitude(delta * 2, approach)) / travelScale;
                }
                // Light the drives on departure, then the retro jets on approach.
                thrust = Mathf.Clamp(Vector2.Dot(desired - velocity, forward) / 4, -1, 1);
                course = desired;
            }
            else
            {
                heading += turn * step;
                if (brake)
                    thrust = Mathf.Clamp(-Vector2.Dot(velocity, Quaternion.Euler(0, 0, heading) * Vector3.up) / 5, -1, 1);
            }
            exhaust.SetThrust(thrust, dt);
            bank = Mathf.Lerp(bank, turn * Melee.Ship.MaxBank, 1 - Mathf.Exp(-15 * dt));
            float power = thrust > 0 ? thrust : thrust * .48f;
            position += driveClock.Advance(seconds, ref velocity, Profile.Ship, heading,
                turn, power, brake, course) * travelScale;
            // A manual crossing lifts the ship into HyperSpace. Keep a
            // moving outer planet's autopilot offset inside the system.
            float x = system.extent * .985f, y = system.extent * .575f;
            if (Destination < 0 && (Mathf.Abs(position.x) > x || Mathf.Abs(position.y) > y))
                LeaveSystem();
            if (Mathf.Abs(position.x) > x) velocity.x = 0;
            if (Mathf.Abs(position.y) > y) velocity.y = 0;
            position.x = Mathf.Clamp(position.x, -x, x);
            position.y = Mathf.Clamp(position.y, -y, y);
        }

        void OnDestroy()
        {
            selection?.Dispose();
            hover?.Dispose();
            traderHalo?.Dispose();
            system?.Dispose();
        }
    }
}
