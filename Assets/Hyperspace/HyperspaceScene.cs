using System;
using System.Collections;
using UQM.Dialogue;
using UQM.Campaign;
using UQM.SolarSystem;
using UQM.Title;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace UQM.Hyperspace
{
    public sealed class HyperspaceScene : MonoBehaviour
    {
        [SerializeField] bool quasi;
        [SerializeField] FleetContactView fleetContact;
        public AudioClip music;
        public Material drive;
        public Texture2D type;
        public Camera View { get; private set; }
        public PlayerProfile Profile { get; private set; }
        public HyperFlight Flight => Profile.Transit;
        public bool PortalOpen => Profile.Quests.Portal.GateOpen;
        internal bool HasSpawner => !quasi && Profile.Quests.Portal.HasSpawner;
        internal bool CanBroadcast => !quasi && Profile.Ship.Fuel > 0 && Profile.Encounters.Trader == null &&
            HyperEncounters.CanCall(Profile);

        HyperspaceHud hud;
        HyperView space;
        Transform ship;
        FlagshipExhaust exhaust;
        int gaugeUnits;
        const float ShipSize = 36, FlightSize = 240;
        Vector2 center;
        float heading, bank, burn;

        void Awake()
        {
            Profile = PlayerProfile.EnterHyperspace(quasi);
            var settings = TitleSettings.Current;
            View = Camera.main;
            settings.ApplyGraphics(View, FindAnyObjectByType<Volume>());
            var audio = gameObject.AddComponent<AudioSource>();
            audio.clip = music;
            audio.volume = settings.MusicVolume;
            audio.loop = true;
            audio.Play();

            center = Flight.Position;
            heading = Flight.Heading;
            bank = Flight.Bank;
            FitShip();
            space = new HyperView(transform,fleetContact,quasi);
            hud = HyperspaceHud.Create(this);
            RenderFlight(0, 0);
            SceneFade.Arrival?.Bind(View, hud, quasi, PlaceArrival);
        }

        void PlaceArrival(float progress)
        {
            // On the return trip the exit covers the centre until it contracts.
            float emerge = quasi ? progress : Mathf.InverseLerp(.65f, 1, progress);
            ship.localScale = Vector3.one * (ShipSize * Mathf.SmoothStep(0, 1, emerge));
            if (progress == 0)
            {
                // Cover the widest view once. Keep the course and its marker off
                // the departing scene and avoid rebuilding stars during the zoom.
                hud.ShowLabels(false);
                space.Place(center, Mathf.Max(FlightSize, View.orthographicSize), View.aspect,
                    HyperFlight.Manual, PortalOpen, 0);
            }
            else if (progress == 1)
            {
                hud.ShowLabels(true);
                ApplyLens(View.aspect);
            }
        }

        void FitShip()
        {
            if (ship)
            {
                ship.gameObject.SetActive(false);
                Destroy(ship.gameObject);
            }
            ship = FlagshipModel.Create(transform, Profile.Ship).transform;
            gaugeUnits = FlagshipModel.GaugeUnits(Profile.Ship.Fuel);
            ship.localScale = Vector3.one * ShipSize;
            exhaust = new FlagshipExhaust(ship, drive);
        }

        public void Engage(int id)
        {
            var flight = Flight;
            if (PauseMenu.Blocked || SceneFade.Busy || DialogueScene.Busy || !flight.IsDestination(id) ||
                id == flight.NaturalGate && !PortalOpen) return;
            if (HyperFlight.FuelCost(flight.Position, id) > Profile.Ship.Fuel) return;
            if (flight.InRange(id))
            {
                Enter(id);
                return;
            }
            flight.Course = id;
            Profile.Transit = flight;
        }

        internal void Stop()
        {
            var flight = Flight;
            flight.Cancel();
            Profile.Transit = flight;
        }

        bool ClickedFlagship(Vector2 world)
        {
            // The rendered flagship is one model unit long, bow along local Y.
            Vector2 local = Quaternion.Euler(0, 0, -heading) * (world - center) / ship.localScale.x;
            return Mathf.Abs(local.y) <= .5f && Mathf.Abs(local.x) <= .25f;
        }

        void SelectFleet(HyperEncounters.Group group)
        {
            var encounters = Profile.Encounters;
            hud.OpenContact(View, hud.FleetLabel(group).name, () => group.Position,
                () => encounters.Available(Profile, group), () => encounters.InRange(Profile, group),
                () => {
                    if (!PauseMenu.Blocked && !SceneFade.Busy && !DialogueScene.Busy &&
                        encounters.TryHail(Profile, group)) Intercept(group);
                });
        }

        void Intercept(HyperEncounters.Group group)
        {
            hud.CloseContact();
            Stop();
            var fleet = new EncounterFleet(group);
            var request = new DialogueRequest(group.Fleet.Group, EncounterContext.Space,
                Vector2Int.RoundToInt(Flight.Position), ships:group.Ships,
                survivors:fleet.Survivors(Profile), fleet:fleet);
            DialogueScene.Open(Profile, request, result => {
                if (!this) return;
                if (!fleet.Complete(Profile, result)) hud.SaveFailed();
                // The price of rescue can include installed equipment.
                if (group.Trader) FitShip();
                RenderFlight(0, 0);
            });
        }

        void Enter(int id)
        {
            if (id == QuasiSpace.Home)
            {
                var visit = Flight;
                visit.Cancel();
                visit.Departure = id;
                Profile.Transit = visit;
                RenderFlight(0, 0);
                DialogueScene.Open(Profile, new DialogueRequest("arilou", EncounterContext.ArilouHome,
                    Vector2Int.RoundToInt(QuasiSpace.Position(id))));
            }
            else if (quasi || id == HyperFlight.Gate) CrossPortal(id, false);
            else if (Profile.ChangeSpace(default, id)) BeginCrossing(id);
            else
            {
                Stop();
                hud.SaveFailed();
            }
        }

        internal void UseSpawner()
        {
            if (SceneFade.Busy || DialogueScene.Busy || PauseMenu.Blocked || !HasSpawner ||
                Profile.Ship.Fuel < QuasiSpace.SpawnerCost) return;
            CrossPortal(HyperFlight.Gate, true);
        }

        void CrossPortal(int id, bool spawned)
        {
            bool crossed = quasi ? Profile.ChangeSpace(HyperFlight.ThroughPortal(id, Flight.Heading)) :
                Profile.EnterQuasiSpace(spawned);
            if (!crossed)
            {
                var stopped = Flight;
                stopped.Cancel();
                if (!spawned) stopped.Departure = id;
                Profile.Transit = stopped;
                hud.SaveFailed();
                return;
            }
            BeginCrossing(id, spawned);
        }

        void BeginCrossing(int id, bool spawned = false)
        {
            hud.CloseContact();
            hud.ShowLabels(false);
            var body = space.Crossing(id, spawned, center);
            SceneFade.Travel(Profile.ResumeScene, View, (_, mix) => Cross(mix, body));
        }

        IEnumerator Cross(Action<float> mix, Transform body)
        {
            var sound = gameObject.AddComponent<AudioSource>();
            sound.PlayOneShot(Resources.Load<AudioClip>("Audio/skiff/01 secondary"), .55f * TitleSettings.Current.EffectsVolume);
            var hull = ship.localScale;
            var initialScale = body.localScale;
            var start = ship.position;
            var end = new Vector3(body.position.x, body.position.y, start.z);
            var camera = View.transform.position;
            float lens = View.orthographicSize;
            for (float t = 0; ; t += SceneFade.FrameTime / .65f)
            {
                float pull = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.25f, 1, t));
                body.localScale = Vector3.Lerp(initialScale, Vector3.one * 128, Mathf.SmoothStep(0, 1, t * 1.6f));
                ship.position = Vector3.Lerp(start, end, pull);
                ship.localScale = hull * (1 - pull);
                View.transform.position = camera + (end - start) * pull;
                View.orthographicSize = lens * Mathf.Lerp(1, .8f, pull);
                mix(Mathf.SmoothStep(1, 0, Mathf.InverseLerp(.72f, 1, t)));
                if (t >= 1) yield break;
                yield return null;
            }
        }

        void Update()
        {
            if (PauseMenu.Blocked || SceneFade.Busy || DialogueScene.Busy) return;
            if (DialogueEncounters.ForcedCall(Profile) is { } forced)
            {
                DialogueScene.Open(Profile,forced);
                return;
            }
            if (hud.HandleMenu()) return;
            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                Vector2 point = mouse.position.ReadValue();
                if (View.pixelRect.Contains(point) && !hud.OverContact(point))
                {
                    Vector2 world = View.ScreenToWorldPoint(point);
                    if (CanBroadcast && ClickedFlagship(world))
                    {
                        Profile.Encounters.Call(Profile);
                        DeviceSound.Play(gameObject);
                        Stop();
                    }
                    else if (!quasi && space.PickFleet(world, View, point) is { } group) SelectFleet(group);
                    else
                    {
                        int target = space.Pick(world);
                        if (target != HyperFlight.Manual) Engage(target);
                    }
                    if (SceneFade.Busy || DialogueScene.Busy) return;
                }
            }

            float dt = GameplayTime.Delta;
            var keys = Keyboard.current;
            float turn = keys == null ? 0 : keys.aKey.ReadValue() - keys.dKey.ReadValue();
            float power = keys == null ? 0 : keys.wKey.ReadValue() - keys.sKey.ReadValue() * .48f;
            bool brake = keys?.spaceKey.isPressed == true;
            var flight = Flight;
            int count = flight.Clock.Advance(dt);
            Profile.Transit = flight; // Preserve partial time even on frames without a step.
            double step = GameplayTime.Step;
            for (int i = 0; i < count; ++i)
            {
                Vector2 before = flight.Position;
                // clock.h advances one day per five seconds in HyperSpace.
                Profile.Clock.Advance(step * (CampaignClock.SecondsPerDay / 5.0));
                if (Profile.Story.CampaignLost) return;
                int arrival = flight.Advance(step, Profile.Ship, turn, power, brake, out burn, PortalOpen);
                // Send one distress signal per empty tank, including across
                // saves. Declining rescue leaves only the normal daily rolls.
                bool empty = !quasi && Profile.Ship.Fuel == 0;
                bool distress = !flight.DistressSent && empty;
                flight.DistressSent = empty;
                Profile.Transit = flight;
                if (arrival != HyperFlight.Manual)
                {
                    Enter(arrival);
                    return;
                }
                if (quasi)
                {
                    Profile.AdvanceFleetGrace(step);
                    continue;
                }
                if (distress) Profile.Encounters.Call(Profile);
                if (Profile.Encounters.Advance(Profile, before, step) is { } contact)
                {
                    Intercept(contact);
                    break;
                }
            }
            RenderFlight(dt, burn);
        }

        void RenderFlight(float dt, float burn)
        {
            int units = FlagshipModel.GaugeUnits(Profile.Ship.Fuel);
            if (units != gaugeUnits)
            {
                FlagshipModel.RefreshFuel(ship, Profile.Ship);
                gaugeUnits = units;
            }
            // Smooth the simulation poses and drive pulses for the render camera.
            float blend = 1 - Mathf.Exp(-20 * dt);
            center = Vector2.Lerp(center, Flight.Position, blend);
            heading = Mathf.LerpAngle(heading, Flight.Heading, blend);
            bank = Mathf.Lerp(bank, Flight.Bank, blend);
            View.rect = FlightHud.Viewport();
            View.orthographicSize = FlightSize;
            View.transform.position = new Vector3(center.x, center.y, -300);
            ship.SetPositionAndRotation(new Vector3(center.x, center.y, -40),
                Quaternion.Euler(0, 0, heading) * Quaternion.AngleAxis(bank, Vector3.up));
            exhaust.SetThrust(burn, dt);
            ApplyLens(View.aspect, dt);
        }

        // The editor can render to a target wider than the Game view.
        public void ApplyLens(float aspect, float dt = 0)
        {
            space.Place(center, View.orthographicSize, aspect, Flight.Course, PortalOpen, dt);
            if (!quasi) space.Fleets(Profile);
            hud.Refresh(space.Visible, center, dt);
        }

        void OnDestroy() => space?.Dispose();
    }
}
