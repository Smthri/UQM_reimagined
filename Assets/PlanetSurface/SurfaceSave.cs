using System;
using System.Collections.Generic;
using UQM.Hyperspace;
using UQM.SolarSystem;
using UnityEngine;
using Mode = UQM.PlanetSurface.PlanetSurfaceScene.Mode;

namespace UQM.PlanetSurface
{
    // Only manual saves include a live survey. The ship has already paid
    // for launch and its deployed crew and cargo must be returned only once.
    [Serializable]
    internal sealed class SurfaceSave
    {
        [Serializable]
        internal struct Creature
        {
            public Vector2 Position, Previous, Velocity;
            public int HP, Rethink, Wander;
            public bool Aware;
        }

        public bool Present, ScanMenu, Takeoff, Lost, FirePressed;
        public ReportPanel.Bookmark Report;
        public int Record, Channel, Last, Crew, Boarded, Minerals, Bio, WeaponWait, FullWait;
        public Mode SceneMode;
        public float Flight, Explosion, Heading, Bank;
        public double Swept, Phase;
        public GameplayClock Clock;
        public uint RandomState;
        public Vector2 Position, Velocity, Throttle;
        public List<Creature> Life = new();
        public List<InventoryItem> Pending;
        public List<Hazard> Hazards;
        public List<Bolt> Bolts;

        internal static World ResolveWorld(WorldRecord record, int star)
        {
            var header = StarCatalog.Find(star);
            if (header == null || record.StarId != star) return null;
            var system = StarSystem.Read(header.asset);
            if ((uint)record.PlanetIndex >= system.planets.Length) return null;
            var planet = system.planets[record.PlanetIndex];
            return record.MoonIndex == -1 ? planet :
                (uint)record.MoonIndex < planet.moons.Length ? planet.moons[record.MoonIndex] : null;
        }

        internal bool Active => SceneMode is Mode.Descending or Mode.Exploring;
        internal static bool OnMap(Vector2 p) => p.x is >= 0 and < Expedition.Width &&
            p.y is >= 0 and < Expedition.Height;

        internal bool Valid => SceneMode >= Mode.Orbit && SceneMode <= Mode.Destroyed &&
            Flight is >= 0 and <= 1 && Explosion is >= -1 and <= 1 &&
            Channel >= -1 && Channel <= Last && Last is >= 0 and <= 2 && Swept is >= 0 and < 1.75 &&
            (Channel < 0 || SceneMode == Mode.Orbit) && float.IsFinite(Report.Delay) &&
            (Report.Page == 0 || Report.Page > 0 && SceneMode is Mode.Exploring or Mode.Orbit) &&
            Crew >= 0 && Crew <= Boarded && Boarded <= 12 && (!Active || Crew > 0 && !Lost) &&
            Minerals is >= 0 and <= Expedition.Hold * 2 && Bio is >= 0 and <= Expedition.Hold &&
            OnMap(Position) && Velocity.sqrMagnitude < 625 && Throttle.sqrMagnitude <= 1.001f &&
            float.IsFinite(Heading) && float.IsFinite(Bank) && Clock.Remainder is >= 0 and < 1 &&
            RandomState != 0 && Phase is >= 0 and < 1 && WeaponWait is >= 0 and <= 15 &&
            FullWait is >= 0 and <= 35 && Life != null && Pending != null &&
            (Active || Pending.Count == 0) &&
            Hazards != null && !Hazards.Exists(h => h == null || h.Kind < Cue.Quake || h.Kind > Cue.Lava ||
                !OnMap(h.Position) || !float.IsFinite(h.heading) || h.age < 0 || h.age >= h.duration) &&
            Bolts != null && !Bolts.Exists(b => b == null || !OnMap(b.Position) ||
                b.steps is < 1 or > 12 || !float.IsFinite(b.Velocity.sqrMagnitude));
    }

    public sealed partial class Expedition
    {
        internal void Capture(SurfaceSave state)
        {
            state.Clock = clock;
            state.Phase = phase;
            state.RandomState = random.state;
            state.WeaponWait = weaponWait;
            state.FullWait = fullWait;
            state.FirePressed = firePressed;
            state.Crew = Crew;
            state.Boarded = Boarded;
            state.Minerals = Minerals;
            state.Bio = Bio;
            state.Takeoff = TakeoffRequested;
            state.Lost = Lost;
            state.Position = Position;
            state.Velocity = Velocity;
            state.Throttle = Throttle;
            state.Heading = Heading;
            state.Bank = Bank;
            state.Hazards = Hazards;
            state.Bolts = Bolts;
            foreach (var site in Sites)
                if (site.Kind == 2)
                    state.Life.Add(new SurfaceSave.Creature {
                        Position = site.Position, Previous = site.lastPosition, Velocity = site.Velocity,
                        HP = site.HP, Rethink = site.rethink, Wander = site.wander, Aware = site.aware
                    });
        }

        internal bool Restore(SurfaceSave state)
        {
            // Valid already checks the largest hold. A manual save may have
            // used developer upgrades that are now off. Still require space
            // aboard the flagship and verify the individual pickups below.
            if (state.Active && (Ship.Crew + state.Boarded > Ship.CrewCapacity ||
                Ship.Landers <= 0 || world.shielded || state.Minerals > Ship.Capacity - Ship.Minerals)) return false;
            int index = 0;
            foreach (var site in Sites)
            {
                if (site.Kind != 2) continue;
                if (index >= state.Life.Count) return false;
                var animal = state.Life[index++];
                if (!SurfaceSave.OnMap(animal.Position) || !SurfaceSave.OnMap(animal.Previous) ||
                    !float.IsFinite(animal.Velocity.sqrMagnitude) || animal.HP < 0 || animal.HP > site.node.hp)
                    return false;
                site.Position = animal.Position;
                site.lastPosition = animal.Previous;
                site.Velocity = animal.Velocity;
                site.HP = animal.HP;
                site.rethink = animal.Rethink;
                site.wander = animal.Wander;
                site.aware = animal.Aware;
            }
            if (index != state.Life.Count) return false;
            // Rebuild the hold from the pending entries, preserving report
            // ordering and depletion without replaying any pickup events.
            foreach (var item in state.Pending)
            {
                if (item == null || item.Amount < 0 || item.ReportNumber is < 0 or > 32) return false;
                var site = Sites.Find(s => s.Kind == item.Kind && s.Index == item.Index);
                if (site == null || site.Collected || site.Name != item.Name ||
                    item.Amount > (site.Kind == 1 ? 1 : site.Amount)) return false;
                Restore(item);
                site.Report = item.Report;
                Pickup = site;
                if (site.Kind == 0)
                {
                    cargo[site.Category] += item.Amount;
                    Minerals += item.Amount;
                }
                else if (site.Kind == 2) Bio += item.Amount;
            }
            if (state.Active && (Minerals != state.Minerals || Bio != state.Bio) ||
                state.Report.Page > 0 && state.Active && string.IsNullOrWhiteSpace(Pickup?.Report)) return false;
            clock = state.Clock;
            phase = state.Phase;
            random.state = state.RandomState;
            weaponWait = state.WeaponWait;
            fullWait = state.FullWait;
            firePressed = state.FirePressed;
            Crew = state.Crew;
            Boarded = state.Boarded;
            Minerals = state.Minerals;
            Bio = state.Bio;
            TakeoffRequested = state.Takeoff;
            Lost = state.Lost;
            Position = state.Position;
            Velocity = state.Velocity;
            Throttle = state.Throttle;
            Heading = state.Heading;
            Bank = state.Bank;
            Hazards.AddRange(state.Hazards);
            Bolts.AddRange(state.Bolts);
            Active = state.Active;
            return true;
        }
    }
}
