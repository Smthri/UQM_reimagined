using System.Collections.Generic;
using UQM.Dialogue;
using UQM.Campaign;
using UnityEngine;
using static UQM.SolarSystem.SystemPatrolState;

namespace UQM.SolarSystem
{
    public sealed partial class SolarSystemScene
    {
        [SerializeField] FleetContactView fleetContact;
        readonly Dictionary<Group,FleetContactView> patrols = new();
        Group trader;
        PlanetHalo traderHalo;
        internal bool IsPatrolCall(DialogueRequest request) => (Current.special,request.Group) switch {
            ("START_COLONY","urquan") => request.Context == EncounterContext.Colony,
            (_, "melnorme") or ("SHOFIXTI","shofixti") or
                ("ZOQ_SCOUT","zoqfotpik") => true, _ => false
        };
        internal Group PatrolFor(string channel) =>
            Profile.Patrols.Groups.Find(g => g.Available && g.Fleet.Group == channel);
        internal Group Incoming { get; private set; }
        // Fit each of the sixteen guards into its arc of the nine-unit ring.
        float GroupDiameter => fleetContact.SystemDiameter(Ship.localScale.x,Current.special == "SAMATRA");

        void LoadPatrols()
        {
            foreach (var view in patrols.Values) view.Retire();
            patrols.Clear();
            Incoming = null;
            Profile.Patrols = SystemPatrolState.Enter(this);
            trader = PatrolFor("melnorme");
            traderHalo?.Show(default, 0, 0);
            messenger = null;
            foreach (var group in Profile.Patrols.Groups) ShowPatrol(group);
        }

        void ShowPatrol(Group group)
        {
            if (group.Race == FleetId.EarthProbe) messenger = group;
            patrols.Add(group,fleetContact.Spawn(transform,group.Fleet));
        }

        void ShowTrader(Group hovered)
        {
            if (trader == null || !trader.Available)
            {
                traderHalo?.Show(default, 0, 0);
                return;
            }

            // An explorer has a target planet even while crossing the system.
            // Only mark that world once the trader actually follows its track.
            var host = trader.Order != Orders.Intercept && trader.OnTrack(this) ? system.planets[trader.Planet] : null;
            traderHalo ??= new PlanetHalo(transform, trader:true);
            traderHalo.Show(host?.Position ?? trader.Position, host?.Diameter ?? GroupDiameter, hovered == trader ? 1 : .85f);
        }

        Group PickPatrol(Vector2 screen, Orrery.Orbit body)
        {
            float radiusScale = View.pixelHeight / (4 * View.orthographicSize);
            float best = Mathf.Max(11, GroupDiameter * radiusScale + 4);
            Group hit = null;
            foreach (var group in Profile.Patrols.Groups)
            {
                if (!group.Available) continue;
                if (group == trader)
                {
                    // The center of a marked planet still sets a course.
                    if (body != null && Vector2.Distance(screen, View.WorldToScreenPoint(body.Position))
                        <= body.Diameter * radiusScale) continue;
                    if (traderHalo?.ContainsRing(View, screen) == true) return group;
                }
                float d = Vector2.Distance(View.WorldToScreenPoint(group.Position), screen);
                if (d >= best) continue;
                best = d;
                hit = group;
            }
            return hit;
        }

        // A captain can hail just beyond patrol detection. Close to a planet
        // use the same range as local scan and station controls.
        bool InHailRange(Vector2 target) => Vector2.Distance(position,target) <= Mathf.Lerp(18,7,Zoom);

        void OpenPatrol(Group group, DialogueRequest? hail = null)
        {
            hud.OpenContact(View, group.Fleet.Name, () => group.Position,
                () => patrols.ContainsKey(group) && group.Available,
                () => InHailRange(group.Position), () => Meet(group,hail));
        }

        bool SeeksContact(Group group)
        {
            // Deciding to intercept is separate from touching the flagship.
            // A trader at its post and friendly patrols wait for the captain.
            var story = Profile.Story;
            if (story.Allied(group.Race)) return false;
            return group.Fleet.Group switch {
                "orz" => story["ORZ_MANNER"] == 2,
                "pkunk" => story["PKUNK_MANNER"] == 2,
                "spathi" => story["SPATHI_MANNER"] == 2,
                "supox" => story["SUPOX_HOSTILE"] != 0,
                "utwig" => story["UTWIG_HOSTILE"] != 0,
                "umgah" => story["UMGAH_HOSTILE"] != 0,
                "druuge" => story["DRUUGE_MANNER"] != 0,
                "thraddash" => story["THRADD_MANNER"] == 0,
                "melnorme" => story["MELNORME_ANGER"] >= 3,
                "shofixti" or "zoqfotpik" or "probe" or "urquan" or "kohrah" or
                    "vux" or "ilwrath" or "mycon" or "yehat" => true,
                _ => false
            };
        }

        void Meet(Group contact, DialogueRequest? hail = null)
        {
            Incoming = null;
            if (!contact.Available) return;
            if (contact == messenger)
            {
                Hail(DialogueRequest.At(Current,"urquan",EncounterContext.EarthProbe));
                return;
            }
            if (Current.special == "SAMATRA")
            {
                // gensam.c pushes the ship back outside the ring after a
                // collision. A voluntary hail from farther away stays there.
                Vector2 planet = PlanetPosition(4);
                Vector2 delta = position - planet;
                if (delta.magnitude < 11.25f)
                {
                    position = planet + (delta == Vector2.zero ? Vector2.up : delta.normalized) * 11.25f;
                    velocity = Vector2.zero;
                    Destination = -1;
                }
                foreach (var group in Profile.Patrols.Groups) group.Reform = 100.0 / 30;
            }
            else Profile.Patrols.AllClear(contact.Fleet.Group);
            contact.Reform = 100.0 / 30;
            var context = Current.special switch {
                "START_COLONY" => EncounterContext.Colony,
                "SAMATRA" => EncounterContext.SaMatra,
                _ => EncounterContext.Interplanetary
            };
            var fleet = new EncounterFleet(Profile, contact);
            var request = new DialogueRequest(contact.Fleet.Group, context, new Vector2Int(Current.x,Current.y),
                ships:contact.Ships, survivors:fleet.Survivors(Profile, RemoveModel), fleet:fleet, orbit:hail?.Orbit);
            // The blockade belongs to its host even when another planet passes closer.
            Hail(context == EncounterContext.SaMatra ? request.Near(Current,contact.Planet) : request);
        }

        void RemoveModel(Group group)
        {
            if (group == messenger) messenger = null;
            if (group == trader)
            {
                trader = null;
                traderHalo?.Show(default, 0, 0);
            }
            if (patrols.Remove(group,out var view)) view.Retire();
        }

        // The Earth messenger delivers a scripted warning, even on a
        // protected return from HyperSpace.
        internal bool CanApproach(Group group) => group == messenger || !Profile.FleetGraceActive;

        void UpdatePatrols(double dt)
        {
            Profile.AdvanceFleetGrace(dt);
            var state = Profile.Patrols;
            if (state.LastDay != Profile.Clock.Days) state.ApplyStory(Profile.Quests);
            state.LastDay = Profile.Clock.Days;
            Incoming = null;
            Group contact = null;
            float nearest = float.PositiveInfinity;
            for (int i = state.Groups.Count - 1; i >= 0; --i)
            {
                var group = state.Groups[i];
                bool canApproach = CanApproach(group);
                if (dt > 0) MoveGroup(group,dt,canApproach);
                if (group.Order == Orders.Flee && group.Position.magnitude > system.extent * 1.3f)
                {
                    state.Groups.RemoveAt(i);
                    RemoveModel(group);
                    continue;
                }
                patrols[group].Place(group.Position,group.Heading,GroupDiameter);
                if (!canApproach) continue;
                // The blockade challenges intruders from its fixed ring.
                bool defender = Current.special == "SAMATRA" && group.Order == Orders.Watch;
                if (group.Order != Orders.Intercept && !defender) continue;
                float distance = Vector2.Distance(position,group.Position);
                if (distance >= nearest || group.Reform > 0) continue;
                nearest = distance;
                if (group.Order == Orders.Intercept) Incoming = group;
                float contactRange = group == messenger ? Mathf.Min(Ship.localScale.x,1.1f) : Ship.localScale.x * .91f;
                if (distance <= contactRange) contact = group;
            }
            if (dt > 0 && elapsed > .5 && contact != null) Meet(contact);
        }

        void MoveGroup(Group g, double seconds, bool canApproach)
        {
            double waiting = g.Reform;
            g.Reform = waiting - seconds > 1e-10 ? waiting - seconds : 0;
            float dt = (float)seconds;
            var before = g.Position;
            float range = Vector2.Distance(before,position);
            // Detection in the outer system and in the same planet's view.
            // The remake blends between the two views as we approach a world.
            if (canApproach && g.Order == Orders.Watch && g.Reform <= 0 && range < Mathf.Lerp(12,5.8f,Zoom) && SeeksContact(g))
                Profile.Patrols.Alert(g.Race);

            float speed = g.Fleet.Speed * DriveClock.SpeedScale;
            if (g == messenger && g.Order == Orders.Intercept)
                ApproachFlagship(g,dt);
            else if (g.Order == Orders.Intercept)
            {
                if (!canApproach || waiting >= seconds) return;
                dt = (float)(seconds - waiting);
                // TRACK_WAIT = 5 at 30 Hz. The original homes on the current
                // location. Carry any overshoot into the next correction.
                const double tracking = 6.0 / 30;
                if (g.TrackWait <= 1e-10 || range < speed * tracking)
                {
                    g.Course = (position - before).normalized;
                    g.TrackWait = tracking + System.Math.Min(0, g.TrackWait);
                }
                g.TrackWait -= seconds - waiting;
                float step = speed * Mathf.Lerp(TravelScale,1,Mathf.InverseLerp(6,15,range)) * dt;
                g.Position += g.Course * Mathf.Min(step, Mathf.Max(0,range - Ship.localScale.x * .86f));
            }
            else if (g.Order == Orders.Flee)
                g.Position += (before == Vector2.zero ? Vector2.up : before.normalized) * (speed * dt);
            else
            {
                // ORBIT_SPEED = 60 per update on the 2400/1600-unit tracks.
                // Explorers complete up to four revolutions, then pick a planet.
                if (g.OnTrack(this))
                {
                    float arc = (g.Task == Mission.Station ? 1.125f : .75f) * dt;
                    g.Phase = Mathf.Repeat(g.Phase + arc,2 * Mathf.PI);
                    if (g.Task == Mission.Explore && (g.RemainingArc -= arc) <= 0)
                    {
                        g.Planet = Random.Range(0,system.planets.Length);
                        g.RemainingArc += Random.Range(0,5) * (2 * Mathf.PI);
                    }
                }
                g.Position = Vector2.MoveTowards(before,g.Waypoint(this),speed * dt);
            }
            // As in ip_group_collision, keep converging groups from merging
            // into a single icon. Don't break the fixed Sa-Matra formation.
            if (g.Available && Current.special != "SAMATRA")
                foreach (var other in Profile.Patrols.Groups)
                {
                    if (other == g || !other.Available) continue;
                    Vector2 apart = g.Position - other.Position;
                    float overlap = Mathf.Min(GroupDiameter,2.5f) - apart.magnitude;
                    if (overlap > 0) g.Position += apart.normalized * (overlap * Mathf.Min(.5f,6 * dt));
                }
            Vector2 delta = g.Position - before;
            if (g == messenger) g.Heading = (float)(elapsed * 110 % 360);
            else if (delta.sqrMagnitude > .0000001f)
                g.Heading = Mathf.MoveTowardsAngle(g.Heading, Mathf.Atan2(-delta.x,delta.y) * Mathf.Rad2Deg, 360 * dt);
        }
    }
}
