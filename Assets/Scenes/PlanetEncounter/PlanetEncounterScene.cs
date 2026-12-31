using UQM.Campaign;
using UQM.SolarSystem;
using UQM.Title;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace UQM.Dialogue
{
    public sealed class PlanetEncounterScene : MonoBehaviour
    {
        internal const string SceneName = "Planet Encounter";
        [SerializeField] Camera view;
        [SerializeField] Volume lighting;
        [SerializeField] Renderer starField;
        [SerializeField] FleetContactView ship;
        [SerializeField] EncounterPanel panel;
        [SerializeField] AudioClip redAlert, signal;
        [Header("Direct Play in the editor")]
        [SerializeField] TextAsset startingSystem;
        [SerializeField] int planet, moon = -1;

        PlayerProfile profile;
        DialogueRequest request;
        AudioSource sound;
        Transform formation;
        float elapsed, duration;
        internal bool Connected { get; private set; }

        void Start()
        {
            // An additive load is bound by the transition that suspended flight.
            if (DialogueScene.Busy) return;
            if (PlayerProfile.Current?.PendingEncounter is { InOrbit: true } saved)
            {
                DialogueTransition.Open(PlayerProfile.Current,saved.Request,null,directEncounter:this);
                return;
            }
#if UNITY_EDITOR
            var system = StarSystem.Read(startingSystem);
            var pilot = new PlayerProfile(System.IO.Path.Combine(Application.temporaryCachePath,"OrbitPreview.json"))
                { CurrentStar = system.id };
            if (DialogueEncounters.OrbitAt(system,planet,moon,pilot) is { } contact)
                DialogueTransition.Open(pilot,contact,null,preview:true,directEncounter:this);
            else Debug.LogError("Choose a planet or moon with an orbital contact for Direct Play.",this);
#endif
        }

        internal void Begin(PlayerProfile captain, DialogueRequest call, float seconds)
        {
            profile = captain;
            request = call;
            var site = call.Orbit.Value;
            var system = site.star as StarSystem ?? StarSystem.Read(site.star.asset);
            var primary = system.planets[site.planet];
            var satellite = site.moon < 0 ? null : primary.moons[site.moon];
            var fleet = new OrbitalFleet(captain,call);
            TitleSettings.Current.ApplyGraphics(view,lighting);
            Frame();
            // The same star always gets the same patch of the flight sky.
            var sky = new MaterialPropertyBlock();
            sky.SetVector("_Travel",new Vector4(system.x,system.y));
            starField.SetPropertyBlock(sky);
            var globe = CelestialArt.CreatePlanet(transform,primary.typeId,unchecked((int)primary.seed),
                captain.Quests.Shielded(system.id,site.planet,-1,primary.shielded),primary.name).transform;
            globe.localScale *= fleet.Count == 0 ? 9.4f : 7.5f;
            if (satellite != null)
            {
                var model = CelestialArt.CreatePlanet(transform,satellite.typeId,unchecked((int)satellite.seed),
                    satellite.shielded,satellite.name);
                model.transform.localPosition = new Vector3(2.1f,-2.05f,-5);
                model.transform.localScale *= satellite.typeId == 254 ? 3.6f : 2.35f;
            }
            if (fleet.Count > 0) Deploy(fleet);
            panel.Bind(captain,system,satellite ?? primary,call,fleet,Connect);

            sound = gameObject.AddComponent<AudioSource>();
            sound.playOnAwake = false;
            sound.clip = fleet.Count > 0 ? redAlert : signal;
            duration = fleet.Count > 0 ? redAlert.length : 2.5f;
            SetTime(Mathf.Min(seconds,duration));
            Mix(0);
        }

        // InitEncounter's five mirrored pairs in screen tenths, with Unity Y up.
        // The open sector above the planet leaves the location readable.
        static readonly Vector2[] Bearings = {
            new(1,-5.1f), new(3.3f,-4), new(4.9f,-1.8f), new(5.2f,.6f), new(4.4f,2.7f)
        };

        void Deploy(OrbitalFleet fleet)
        {
            formation = new GameObject("Orbital fleet").transform;
            formation.SetParent(transform,false);
            float diameter = fleet.Count == 1 ? 2.9f : fleet.Count <= 6 ? 1.8f : 1.46f;
            for (int i = 0; i < fleet.Count; ++i)
            {
                bool left = i % 2 == 1;
                var bearing = Bearings[i / 2 % Bearings.Length];
                if (left) bearing.x = -bearing.x;
                int rank = i / (2 * Bearings.Length);
                var offset = bearing + bearing.normalized * (fleet.Count == 1 ? .85f : rank * 1.8f);
                var defender = ship.Spawn(formation,left && fleet.Second != null ? fleet.Second : fleet.First);
                defender.Place((Vector2)transform.position + offset,Mathf.Atan2(-offset.x,offset.y) * Mathf.Rad2Deg,diameter);
            }
        }

        internal bool SaveManual() => profile.SaveManual(EncounterSave.Incoming(request,elapsed));

        internal void Receive()
        {
            if (elapsed >= sound.clip.length) return;
            if (elapsed > 0) sound.time = elapsed;
            sound.Play();
        }

        internal void Mix(float gain)
        {
            var settings = TitleSettings.Current;
            sound.volume = gain * (sound.clip == redAlert ? settings.MusicVolume : settings.EffectsVolume);
        }

        void Frame()
        {
            view.rect = FlightHud.Viewport();
            view.orthographicSize = Mathf.Max(9.6f,10 / view.aspect);
        }

        void Connect()
        {
            if (!PauseMenu.Blocked && DialogueTransition.Interactive) Connected = true;
        }

        void SetTime(float seconds)
        {
            elapsed = seconds;
            if (formation) formation.localRotation = Quaternion.Euler(0,0,elapsed * 1.25f);
            panel.Progress(elapsed / duration);
        }

        void Update()
        {
            if (!sound || PauseMenu.Blocked || !DialogueTransition.Interactive || Connected) return;
            Frame();
            // The captain already chose Hail in flight. Let the cue finish or
            // open the channel early without introducing a second combat choice.
            SetTime(elapsed + DialogueTransition.FrameTime);
            if (elapsed >= duration || MenuBindings.Pressed(4) || Keyboard.current?.spaceKey.wasPressedThisFrame == true ||
                Gamepad.current?.buttonSouth.wasPressedThisFrame == true) Connect();
        }
    }
}
