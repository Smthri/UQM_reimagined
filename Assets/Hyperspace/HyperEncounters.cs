using System;
using System.Collections.Generic;
using UQM.Campaign;
using UnityEngine;
using Random = UnityEngine.Random;

namespace UQM.Hyperspace
{
    // Like UQM's encounter_q, groups keep their own chart position and the
    // sphere they launched from, including across a detour into a star system.
    [Serializable]
    public sealed class HyperEncounters
    {
        // hyper.h: half the 12-screen radar plus two screens on each side.
        const int ScanX = 8 * 63, ScanY = 8 * 50;
        const float Contact = 34, HailRange = 120;
        [Serializable]
        public sealed class Group
        {
            public int Race, Ships;
            public Vector2 Position, Origin;
            public float Radius, Heading;
            public double Reform;
            public AlienRegion Fleet => AlienRegion.All[Race];
            public bool Trader => Race == FleetId.Melnorme;
            internal bool ValidFlight => Race is >= FleetId.Arilou and < FleetId.EarthProbe && (Trader || Fleet.HyperChance > 0) &&
                Ships is >= 1 and <= 5 &&
                Position.x is >= 0 and <= 9999 && Position.y is >= 0 and <= 9999 &&
                Origin.x is >= 0 and <= 9999 && Origin.y is >= 0 and <= 9999 &&
                Radius is > 0 and <= AlienRegion.Infinite && float.IsFinite(Heading) && Reform is >= 0 and <= 10;

            // ProcessEncounter turns one facing per four 24 Hz ticks, or
            // two at half speed for sharp turns. Steer continuously here.
            internal void Track(Vector2 player, float seconds)
            {
                Vector2 gap = player - Position;
                float bearing = Mathf.Atan2(-gap.x,gap.y) * Mathf.Rad2Deg;
                bool sharp = Mathf.Abs(Mathf.DeltaAngle(Heading, bearing)) > 45;
                Heading = Mathf.MoveTowardsAngle(Heading, bearing, (sharp ? 270 : 135) * seconds);
                Vector2 forward = Quaternion.Euler(0,0,Heading) * Vector3.up;
                Position = Clamp(Position + forward * (Fleet.HyperSpeed * seconds * (sharp ? .5f : 1)));
            }

            internal bool Outside(Vector2 player) =>
                Mathf.Abs(player.x - Position.x) > ScanX || Mathf.Abs(player.y - Position.y) > ScanY ||
                (Position - Origin).sqrMagnitude >= (Radius + 100) * (Radius + 100);
        }

        public List<Group> Groups = new();
        [SerializeField] double grace;
        internal bool Valid => grace is >= 0 and <= 5 && Groups != null &&
            Groups.Count <= 64 && !Groups.Exists(g => g == null || !g.ValidFlight);
        public Group Trader => Groups.Find(g => g.Trader);

        static bool Present(PlayerProfile p, Group group, Vector2 at) =>
            !group.Outside(at) && !p.Story.Gone(group.Race) &&
            (group.Race != FleetId.Spathi || !p.Quests.Spathi.Shielded);

        internal bool Available(PlayerProfile p, Group group) => p.Transit.Active && group.Reform <= 0 &&
            Groups.Contains(group) && Present(p, group, p.Transit.Position);

        internal bool InRange(PlayerProfile p, Group group) => grace <= 1e-10 &&
            (p.Transit.Position - group.Position).sqrMagnitude <= HailRange * HailRange;

        internal bool TryHail(PlayerProfile p, Group group)
        {
            if (!Available(p, group) || !InRange(p, group)) return false;
            Detach(group);
            return true;
        }

        // Both a player hail and a close interception transfer this exact
        // group to EncounterFleet until the conversation or battle ends.
        Group Detach(Group group)
        {
            Groups.Remove(group);
            grace = 2;
            return group;
        }

        static Vector2 Clamp(Vector2 p) => new(Mathf.Clamp(p.x,0,9999),Mathf.Clamp(p.y,0,9999));

        static int Chance(PlayerProfile p, AlienRegion fleet)
        {
            if (fleet.Race == FleetId.Slylandro)
                return !p.Quests.Starbase.Available ? 100 : fleet.HyperChance * p.Quests.Probes.Multiplier;
            if (fleet.Race == FleetId.Melnorme)
                return p.Story["MELNORME_ANGER"] >= 3 ? 0 : p.Story["USED_BROADCASTER"] != 0 ? 100 :
                    p.Ship.Fuel == 0 ? 30 : 0;
            return fleet.HyperChance;
        }

        public static bool CanCall(PlayerProfile p) => p.Story["MELNORME_ANGER"] < 3 &&
            (p.Ship.Fuel == 0 || p.Story.HasCaster);

        public void Call(PlayerProfile p)
        {
            if (!CanCall(p) || Trader != null) return;
            var fleet = AlienRegion.All[FleetId.Melnorme];
            Vector2 at = p.Transit.Position;
            // A direct call puts the responder in view even at the chart edge.
            Vector2 side = new(at.x > 5000 ? -.8f : .8f, at.y > 5000 ? -.6f : .6f);
            Spawn(fleet, at + side * 206, fleet.Center(p), AlienRegion.Infinite, at);
        }

        void Spawn(AlienRegion fleet, Vector2 position, Vector2 origin, float radius, Vector2 player)
        {
            Vector2 gap = player - position;
            Groups.Add(new Group {
                Race = fleet.Race, Ships = fleet.Ships(), Origin = origin, Radius = radius,
                Position = position, Heading = Mathf.Atan2(-gap.x,gap.y) * Mathf.Rad2Deg
            });
        }

        // gameev.c checks once per passing day in HyperSpace. Every finite
        // sphere rolls independently, including overlapping Ur-Quan fleets.
        public void Daily(PlayerProfile p)
        {
            Vector2 player = p.Transit.Position;
            foreach (var fleet in AlienRegion.All)
            {
                int chance = Chance(p,fleet);
                if (chance == 0 || Groups.Count >= 63) continue;
                float radius = fleet.Radius(p);
                Vector2 origin = fleet.Center(p);
                if ((player - origin).sqrMagnitude >= radius * radius ||
                    radius == AlienRegion.Infinite && Groups.Exists(g => g.Race == fleet.Race) ||
                    Random.Range(0,100) >= chance) continue;
                if (fleet.Race == FleetId.Melnorme)
                {
                    Call(p);
                    continue;
                }
                // Uniform within the local scan rectangle, clipped to the
                // sphere. Bound retries when a dying fleet is almost gone.
                for (int n = 0; n < 64; ++n)
                {
                    var at = Clamp(player + new Vector2(Random.Range(-ScanX, ScanX), Random.Range(-ScanY, ScanY)));
                    if ((at-origin).sqrMagnitude > radius * radius || (at-player).sqrMagnitude < 75 * 75) continue;
                    Spawn(fleet, at, origin, radius, player);
                    break;
                }
            }
        }

        // The scene supplies one simulation step at a time. Longer advances
        // (e.g. pursuit checks) follow the same collision sampling interval.
        public Group Advance(PlayerProfile p, Vector2 from, double dt)
        {
            int steps = Math.Max(1, (int)Math.Ceiling(dt * GameplayTime.Hz - 1e-10));
            double step = dt / steps;
            for (int i = 1; i <= steps; i++)
            {
                Vector2 at = Vector2.Lerp(from, p.Transit.Position, (float)i / steps);
                grace = Math.Max(0, grace - step);
                p.AdvanceFleetGrace(step);
                for (int j = Groups.Count - 1; j >= 0; --j)
                {
                    var g = Groups[j];
                    if (!Present(p, g, at))
                    {
                        Groups.RemoveAt(j);
                        continue;
                    }
                    double moving = step - g.Reform;
                    g.Reform = moving < -1e-10 ? -moving : 0;
                    if (g.Reform > 0 || p.FleetGraceActive) continue;
                    float range = g.Trader ? 56 : Contact;
                    if (moving > 0 && (g.Position-at).sqrMagnitude > range * range) g.Track(at,(float)moving);
                    if (grace > 1e-10 || (g.Position-at).sqrMagnitude > range * range) continue;
                    return Detach(g);
                }
            }
            return null;
        }

        internal void Battle(Group g, int survivors)
        {
            g.Ships = survivors;
            if (survivors == 0)
            {
                Groups.Remove(g);
                // Victory only prevents incoming contact. The captain can hail.
                grace = 0;
                return;
            }
            // Keep a hostile group in the pre-deployment checkpoint. Delay
            // pursuit on re-entry or withdrawal (hyper.c transition_state).
            g.Reform = 100.0 * 2 / 24;
            if (!Groups.Contains(g)) Groups.Add(g);
        }
    }
}
