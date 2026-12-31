using System;
using System.Collections.Generic;
using UQM.Campaign;
using UQM.Hyperspace;
using UnityEngine;
using Random = UnityEngine.Random;

namespace UQM.SolarSystem
{
    // grpinfo.c keeps the last system's random groups for seven days, plus
    // permanent records of individual story ships destroyed in combat.
    [Serializable]
    public sealed class SystemPatrolState
    {
        public enum Mission { Orbit, Explore, Station }
        public enum Orders { Watch, Intercept, Ignore, Flee }

        [Serializable]
        public sealed class Group
        {
            public int Race, Ships, Planet;
            public Mission Task;
            public Orders Order;
            public Vector2 Position, Course;
            public float Phase, Heading;
            public double RemainingArc, TrackWait, Reform;

            public AlienRegion Fleet => AlienRegion.All[Race];
            internal bool Available => Order != Orders.Flee && Ships > 0;
            internal bool Summon()
            {
                if (!Available || Order == Orders.Intercept) return false;
                Order = Orders.Intercept;
                TrackWait = 0;
                return true;
            }

            internal bool Valid => Race is >= FleetId.Orz and <= FleetId.EarthProbe and not FleetId.Syreen &&
                Ships is >= 1 and <= 14 &&
                Planet is >= 0 and < 9 && (uint)Task <= (uint)Mission.Station && (uint)Order <= (uint)Orders.Flee &&
                float.IsFinite(Position.sqrMagnitude) && float.IsFinite(Course.sqrMagnitude) &&
                float.IsFinite(Phase) && double.IsFinite(RemainingArc) && float.IsFinite(Heading) &&
                double.IsFinite(TrackWait) && double.IsFinite(Reform);

            // The continuous orrery gives on-station ships the outer track,
            // while orbiting ships and explorers share the inner moon view.
            internal Vector2 Waypoint(SolarSystemScene scene) => scene.PlanetPosition(Planet) +
                new Vector2(Mathf.Cos(Phase), Mathf.Sin(Phase)) * (Task == Mission.Station ? 9 : 3.8f);

            internal bool OnTrack(SolarSystemScene scene) => Vector2.Distance(Position, Waypoint(scene)) < 1.5f;

            internal void Patrol(SolarSystemScene scene)
            {
                int count = scene.Current.planets.Length;
                Task = (Mission)Random.Range(0,3);
                if (Task == Mission.Explore && count == 1) Task = Mission.Orbit;
                Planet = Random.Range(0,count);
                Order = Orders.Watch;
                Phase = Random.Range(0,16) * (Mathf.PI / 8);
                Heading = Phase * Mathf.Rad2Deg;
                RemainingArc = Random.Range(0,5) * (2 * Mathf.PI);
                Position = Waypoint(scene);
                if (Task != Mission.Station) Position += Random.insideUnitCircle * 2;
                TrackWait = Reform = 0;
            }
        }

        public int Star = -1, LastDay, Destroyed;
        public List<Group> Groups = new();
        public bool IsValid => Star is >= -1 and < 502 && LastDay >= 0 && Destroyed is >= 0 and < 1024 &&
            Groups != null && Groups.Count <= 32 && !Groups.Exists(g => g == null || !g.Valid ||
                g.Race == FleetId.EarthProbe && (Star != 82 || g.Planet != 2 || g.Ships != 1 ||
                    g.Order is not (Orders.Intercept or Orders.Flee)));

        // Change orders before the dialogue checkpoint. Returning to the same
        // view (or loading mid-departure) keeps the ships visible but harmless.
        internal void ApplyStory(QuestBook quests, bool rebellion = false)
        {
            var story = quests.Story;
            bool diverted = Star == 313 && !quests.Assault.CheckBlockade();
            foreach (var group in Groups)
            {
                if (diverted || story.Gone(group.Race) ||
                    group.Race == FleetId.EarthProbe && quests.Starbase.WarningDelivered ||
                    group.Race == FleetId.Spathi && quests.Spathi.Shielded ||
                    group.Race == FleetId.ZoqFotPik && quests.ZoqFotPik.Met ||
                    group.Race == FleetId.Shofixti && quests.Shofixti.Recruited ||
                    rebellion && group.Race == FleetId.Yehat && group.Order == Orders.Ignore)
                    group.Order = Orders.Flee;
            }
        }

        // NotifyOthers(IPNL_ALL_CLEAR) returns interceptors to their patrols
        // when the captain opens a homeworld or guarded-site channel.
        internal void AllClear(string channel)
        {
            if (Star == 313) return;
            foreach (var group in Groups)
                if (group.Available && group.Fleet.Group == channel)
                {
                    group.Order = Orders.Ignore;
                    group.TrackWait = 0;
                }
        }

        // ipdisp.c NotifyOthers directs every group of the detecting race
        // to the flagship. The Sa-Matra guards stay on their assigned ring.
        internal void Alert(int race)
        {
            if (StarCatalog.Find(Star).special == "SAMATRA") return;
            foreach (var group in Groups)
                if (group.Race == race) group.Summon();
        }

        // The nine Melnorme posts use separate, persistent group records in
        // genmel.c. The single Vela patrol has its own record in gencol.c.
        internal static int UniqueShip(StarHeader star) => star.special == "START_COLONY" ? 1 << 9 :
            star.special?.StartsWith("MELNORME", StringComparison.Ordinal) == true ?
                1 << (star.special[^1] - '0') : 0;

        internal static SystemPatrolState Enter(SolarSystemScene scene)
        {
            var profile = scene.Profile;
            var star = scene.Current;
            var previous = profile.Patrols;
            if (previous != null && previous.Star == star.id && previous.IsValid &&
                !previous.Groups.Exists(g => g.Planet >= star.planets.Length))
            {
                if (profile.Flight.Saved && profile.Flight.Star == star.id)
                {
                    previous.ApplyStory(profile.Quests);
                    return previous;
                }
                if (profile.Clock.Days - previous.LastDay < 7 &&
                    !(star.special == "ZOQFOT" && profile.Quests.Rescue.UnderAttack) &&
                    star.special is not ("SOL" or "SAMATRA" or "START_COLONY" or "ZOQ_SCOUT" or "SHOFIXTI"))
                {
                    previous.Groups.RemoveAll(g => !g.Available || profile.Story.Gone(g.Race) ||
                        g.Race == FleetId.Spathi && profile.Quests.Spathi.Shielded);
                    foreach (var g in previous.Groups) g.Patrol(scene);
                    return previous;
                }
            }
            var state = new SystemPatrolState {
                Star = star.id, LastDay = profile.Clock.Days, Destroyed = previous?.Destroyed ?? 0
            };
            state.Populate(scene);
            return state;
        }

        void Populate(SolarSystemScene scene)
        {
            var profile = scene.Profile;
            var star = scene.Current;
            var story = profile.Story;
            var quests = profile.Quests;
            Group Add(int race, int ships = 1)
            {
                var group = new Group { Race = race, Ships = ships };
                group.Patrol(scene);
                Groups.Add(group);
                return group;
            }

            // The generators in planets/generate replace the usual draw in
            // these systems. The Sol messenger launches on approach to Earth.
            if ((Destroyed & UniqueShip(star)) != 0) return;
            switch (star.special)
            {
                case "SOL":
                case "BOMB" when !quests.Bomb.CheckCompleted():
                case "ZOQFOT" when quests.Rescue.UnderAttack:
                    return;
                case "START_COLONY":
                    var guard = Add(FleetId.UrQuan);
                    guard.Task = Mission.Orbit;
                    guard.Planet = 0;
                    guard.Position = guard.Waypoint(scene);
                    return;
                case "ZOQ_SCOUT" when quests.ZoqFotPik.CheckScout():
                    Add(FleetId.ZoqFotPik);
                    quests.ZoqFotPik.LocateScout();
                    return;
                case "SHOFIXTI" when quests.Shofixti.CheckSurvivor():
                    Add(FleetId.Shofixti);
                    return;
                case "SAMATRA":
                    if (!quests.Assault.CheckBlockade()) return;
                    // gensam.c places four of the losing side at the cardinal
                    // points and twelve of the prevailing side between them.
                    for (int i = 0; i < 16; ++i)
                    {
                        bool dreadnought = (i % 4 == 0) == quests.War.Frenzy;
                        var sentry = Add(dreadnought ? FleetId.UrQuan : FleetId.KohrAh,14);
                        sentry.Task = Mission.Station;
                        sentry.Planet = 4;
                        sentry.Phase = i * Mathf.PI / 8;
                        sentry.Heading = i * 22.5f;
                        sentry.Position = sentry.Waypoint(scene);
                    }
                    return;
            }
            if (UniqueShip(star) != 0) { Add(FleetId.Melnorme); return; }

            // BuildGroups: a single race wins even in overlapping spheres.
            // Finite spheres use distance, probes use the campaign multiplier.
            int home = star.HomeRace;
            if (home is FleetId.Supox or FleetId.Utwig && quests.Intervention.AtFront) home = -1;
            int best = 0, race = -1;
            foreach (var fleet in AlienRegion.All)
            {
                if (fleet.SystemChance == 0 || story.Gone(fleet.Race)) continue;
                int chance;
                if (fleet.Race == FleetId.Slylandro)
                    chance = fleet.SystemChance * quests.Probes.Multiplier;
                else
                {
                    float radius = fleet.Radius(profile);
                    if (radius <= 0) continue;
                    if (fleet.Race == home)
                    {
                        race = home;
                        best = home is FleetId.Spathi or FleetId.Supox ? 2 : 70;
                        break;
                    }
                    float distance = Vector2.Distance(StarCatalog.Position(star),fleet.Center(profile));
                    if (distance >= radius) continue;
                    chance = 70 - (int)((int)distance * 60 / radius);
                }
                if (Random.Range(0,100) >= chance || best > 0 && Random.Range(0,chance + best) >= chance) continue;
                best = fleet.Race == FleetId.Slylandro ? 4 : chance;
                race = fleet.Race;
            }
            if (race < 0) return;
            int groups = Mathf.Clamp(Random.Range(1, best / 2 + 1), race == home ? 5 : 1, 32);
            for (int i = 0; i < groups; ++i) Add(race, AlienRegion.All[race].Ships());
        }
    }
}
