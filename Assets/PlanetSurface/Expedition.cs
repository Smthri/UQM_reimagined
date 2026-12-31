using System;
using System.Collections.Generic;
using UQM.SolarSystem;
using UnityEngine;

namespace UQM.PlanetSurface
{
    // The first thirteen cues follow content/base/lander/lander.snd.
    public enum Cue
    {
        Bite, Quake, Lightning, Lava, Hurt, Shoot, Hit, Can, Pickup, Full, Launch, Return, Destroyed,
        RobotBlast
    }

    [Flags]
    public enum LanderUpgrade
    {
        None = 0, Biological = 1, Earthquake = 2, Lightning = 4, Lava = 8,
        Speed = 16, Cargo = 32, Shot = 64
    }

    // A destroyed robot remains on the ground at the point of impact.
    // Its index identifies the original moving contact on a later visit.
    [Serializable]
    public sealed class BulldozerWreck
    {
        public int Index;
        public Vector2 Position;
        public float Yaw;
    }

    // Scan and surface views observe the same mutable positions and retrieval state.
    public sealed class Site
    {
        internal readonly SurfaceNode node;
        internal int rethink, wander;
        internal bool aware;
        // The original retrieval masks address nodes by scan channel and index,
        // including creatures that have moved since the first survey.
        public readonly int Kind, Index;
        public int Type => node.type;
        public int Amount => node.amount;
        public int Category => node.category;
        public string Name => node.name;
        public string Model => node.model;
        public string Report { get; internal set; }
        internal int ReportNumber;
        internal bool Repeatable => Kind == 1 && Model is "syreenvault" or "urquanwreck";
        internal bool Ruin => Kind == 1 && Model == "ruins";
        internal bool Landmark => Repeatable || Ruin;
        public int HP { get; internal set; }
        public int Retrieved { get; internal set; }
        public bool Collected { get; internal set; }
        public Vector2 Position { get; internal set; }
        public Vector2 Velocity { get; internal set; }
        internal Vector2 lastPosition, previousDisplay;
        public bool Moonbase => Kind == 1 && Model == "moonbase";
        public bool Bulldozer => Kind == 2 && Type == 24;
        public BulldozerWreck Wreck { get; internal set; }
        public bool Wrecked => Wreck != null;
        public const float BaseWidth = 12;
        public const float BaseHalfHeight = BaseWidth * .4f;

        internal Site(SurfaceNode source, int kind, int index)
        {
            node = source;
            Kind = kind;
            Index = index;
            Position = lastPosition = new Vector2(source.x, source.y);
            HP = source.hp;
            Report = source.report;
        }
    }

    [Serializable]
    public sealed class Bolt
    {
        public Vector2 Position, Velocity;
        [SerializeField] internal int steps = 12;
    }

    [Serializable]
    public sealed class Hazard
    {
        public Cue Kind;
        public Vector2 Position;
        public float Progress => (float)age / duration;
        public double AgeSeconds => age / (double)Expedition.Rate;
        [SerializeField] internal int age, duration;
        [SerializeField] internal float heading;
        [SerializeField] internal bool targeted;
    }

    // A world retains its sites between launches. Coordinates are original map pixels
    // (east, south). The C lander operates at 4x magnification and 35 updates/sec.
    public sealed partial class Expedition
    {
        public const int Width = 242, Height = 75, Hold = 50;
        internal const int Rate = 35;
        public const float Speed = 1.6f * Rate / 4;
        const float TurnRate = 900;
        public readonly Supplies Ship;
        public readonly List<Site> Sites = new();
        public readonly List<Bolt> Bolts = new();
        public readonly List<Hazard> Hazards = new();
        public event Action<Cue> Sound;
        public event Action<LanderUpgrade> ShieldHit;
        internal event Action<Site, Vector2, float> AnimalHit;
        public event Action<Site> Collected;
        internal event Action Completed;
        internal int Boarded { get; private set; }
        public Site Pickup { get; private set; }
        public Vector2 Position { get; private set; }
        public float Heading { get; private set; }
        public float Bank { get; private set; }
        public Vector2 Velocity { get; private set; }
        public Vector2 Throttle { get; private set; }
        public int Crew { get; private set; }
        public int Minerals { get; private set; }
        public int Bio { get; private set; }
        public bool Active { get; private set; }
        public bool Lost { get; private set; }
        public bool TakeoffRequested { get; private set; }
        public float MaxSpeed => Has(LanderUpgrade.Speed) ? Speed * 1.75f : Speed;
        public int MaxMinerals => Has(LanderUpgrade.Cargo) ? Hold * 2 : Hold;
        // Disabling developer mode mid-trip keeps collected ore, but frees
        // no extra space until the overloaded lander returns.
        public int MineralLimit => Mathf.Clamp(Ship.Capacity - Ship.Minerals, 0,
            Active ? Math.Max(Minerals, MaxMinerals) : MaxMinerals);
        public int FuelCost => Mathf.Min(300, (surface?.gravity ?? 0) * 2);
        public bool CanLaunch => !Active && surface != null && !world.shielded &&
            surface.atmosphere != 65535 && Ship.Fuel >= FuelCost && Ship.Crew > 0 && Ship.Landers > 0;

        readonly World world;
        readonly SurfaceData surface;
        readonly List<BulldozerWreck> wrecks;
        Unity.Mathematics.Random random;
        readonly int[] cargo = new int[8];
        int weaponWait, fullWait, ruinsVisited;
        bool firePressed;
        double phase;
        GameplayClock clock;
        float alpha = 1, previousHeading, previousBank;
        Vector2 previousPosition;

        readonly Campaign.QuestBook quests;
        readonly int star;

        public Expedition(World world, Supplies ship = null, List<BulldozerWreck> wrecks = null,
            Campaign.QuestBook quests = null, int star = -1)
        {
            this.star = star;
            this.quests = quests;
            this.world = world;
            surface = world.surface;
            this.wrecks = wrecks;
            Ship = ship ?? new Supplies();
            random = Unity.Mathematics.Random.CreateFromIndex(world.seed % uint.MaxValue);
            if (world.shielded || surface == null) return;
            AddSites(surface.minerals, 0);
            AddSites(surface.energy, 1);
            AddSites(surface.life, 2);
            if (wrecks == null) return;
            foreach (var wreck in wrecks)
            {
                var site = Sites.Find(s => s.Bulldozer && s.Index == wreck.Index);
                if (site == null) continue;
                site.Wreck = wreck;
                site.HP = 0;
                site.Position = site.lastPosition = Bound(wreck.Position);
            }
        }

        void AddSites(SurfaceNode[] nodes, int kind)
        {
            if (nodes == null) return;
            for (int i = 0; i < nodes.Length; ++i)
                Sites.Add(new Site(nodes[i], kind, i) { rethink = random.NextInt(20) });
        }

        internal void Restore(InventoryItem item, bool pastVisit = false)
        {
            var site = Sites.Find(s => s.Kind == item.Kind && s.Index == item.Index);
            if (site == null || site.Collected || pastVisit && site.Repeatable) return;
            site.Collected = true;
            site.Retrieved = item.Amount;
            site.ReportNumber = item.ReportNumber;
            if (site.Ruin) ruinsVisited = item.ReportNumber > 0 ? Math.Max(ruinsVisited,item.ReportNumber) : ruinsVisited + 1;
        }

        public bool Launch(Vector2 target)
        {
            if (!CanLaunch) return false;
            Ship.Fuel -= FuelCost;
            Crew = Boarded = Mathf.Min(12, Ship.Crew);
            Ship.Crew -= Crew;
            Minerals = Bio = weaponWait = fullWait = 0;
            Array.Clear(cargo, 0, cargo.Length);
            Pickup = null;
            Lost = TakeoffRequested = firePressed = false;
            phase = 0;
            clock = default;
            alpha = 1;
            // The zoom lands on the selected point without the original +/-16 pixel scatter.
            Position = Bound(target);
            foreach (var site in Sites) site.lastPosition = site.Position;
            Heading = Bank = 0;
            Velocity = Throttle = Vector2.zero;
            Active = true;
            Sound?.Invoke(Cue.Launch);
            return true;
        }

        public void Return()
        {
            if (!Active) return;
            Ship.Crew += Crew;
            Ship.Minerals += Minerals;
            Ship.Bio += Bio;
            for (int i = 0; i < cargo.Length; ++i) Ship.ByCategory[i] += cargo[i];
            Finish(Cue.Return);
        }

        void Finish(Cue cue)
        {
            Active = TakeoffRequested = false;
            alpha = 1;
            Velocity = Throttle = Vector2.zero;
            Bolts.Clear();
            Hazards.Clear();
            Completed?.Invoke();
            // Reading the report consumes contact for this sortie only.
            foreach (var site in Sites)
                if (site.Repeatable) site.Collected = false;
            Sound?.Invoke(cue);
        }

        bool Has(LanderUpgrade upgrade) => (Ship.EffectiveUpgrades & upgrade) != 0;

        void Hurt(LanderUpgrade shield, int count = 1)
        {
            // UQM DeltaLanderCrew rolls independently for each damaging hit.
            // Scripted encounters have no matching environmental shield.
            if (Has(shield) && random.NextInt(100) < 95)
            {
                ShieldHit?.Invoke(shield);
                return;
            }
            Crew = Mathf.Max(0, Crew - count);
            Sound?.Invoke(Cue.Hurt);
            if (Crew > 0) return;
            Lost = true;
            --Ship.Landers;
            Minerals = Bio = 0;
            Finish(Cue.Destroyed);
        }

        public static Vector2 Delta(Vector2 from, Vector2 to)
        {
            var d = to - from;
            if (d.x > Width / 2) d.x -= Width;
            else if (d.x < -Width / 2) d.x += Width;
            return d;
        }

        internal static Vector2 Bound(Vector2 p) => new(Mathf.Repeat(p.x, Width), Mathf.Clamp(p.y, 0, Height - .25f));
        static Vector2 Forward(float degrees)
        {
            float angle = degrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(angle), -Mathf.Cos(angle));
        }

        // Interpolate both the fixed-step drive and the original 35 Hz animal
        // poses, always taking the short path across the longitude seam.
        static Vector2 Blend(Vector2 a, Vector2 b, float t) =>
            t >= 1 ? b : Bound(a + Delta(a,b) * t);
        public Vector2 DisplayLander => Blend(previousPosition,Position,alpha);
        internal float DisplayHeading => Mathf.LerpAngle(previousHeading,Heading,alpha);
        internal float DisplayBank => Mathf.Lerp(previousBank,Bank,alpha);

        Vector2 AnimalPosition(Site site) => Blend(site.lastPosition,site.Position,(float)phase);

        public Vector2 DisplayPosition(Site site)
        {
            if (site.Kind != 2 || site.HP <= 0) return site.Position;
            return Blend(site.previousDisplay,AnimalPosition(site),alpha);
        }

        // Throttle is local to the hull (+X starboard, +Y forward). The chart
        // uses +Y south and headings clockwise from north.
        // Limit the turn rate so the hull rolls through even a sudden change of aim.
        void Fly(float dt, float aim)
        {
            float turn = Mathf.Clamp(Mathf.DeltaAngle(Heading, aim), -TurnRate * dt, TurnRate * dt);
            Heading = Mathf.Repeat(Heading + turn, 360);
            Vector2 forward = Forward(Heading);
            Vector2 right = new(-forward.y, forward.x);
            float steering = Mathf.Clamp(turn / (TurnRate * dt) + Throttle.x, -1, 1);
            Bank = Mathf.Lerp(Bank, -steering * Melee.Ship.MaxBank, 1 - Mathf.Exp(-15 * dt));

            // Same top speed in every direction. Only the component along the
            // nose benefits from the stronger main engine.
            float boost = Mathf.Max(0, Throttle.y);
            float speed = MaxSpeed;
            float acceleration = Throttle == Vector2.zero ? speed / .14f : speed / .24f * (1 + .2f * boost);
            Vector2 desired = (forward * Throttle.y + right * Throttle.x) * speed;
            float ramp = Mathf.Min(dt, (desired - Velocity).magnitude / acceleration);
            var next = Vector2.MoveTowards(Velocity, desired, acceleration * dt);
            // Integrate the acceleration ramp and any remaining time at cruise.
            Vector2 position = Position + next * dt + (Velocity - next) * (.5f * ramp);
            Position = Bound(position);
            if (position.y != Position.y) next.y = 0;
            Velocity = next;
        }

        public void Advance(double dt, float aim, Vector2 move, bool fire)
        {
            if (!Active || TakeoffRequested) return;
            firePressed |= fire;
            int ticks = clock.Advance(dt);
            if (ticks == 0 && alpha == 1) return;
            while (ticks-- > 0)
            {
                previousPosition = Position;
                previousHeading = Heading;
                previousBank = Bank;
                foreach (var site in Sites)
                    if (site.Kind == 2) site.previousDisplay = AnimalPosition(site);
                if (!Tick(GameplayTime.Step, aim, move, fire)) return;
            }
            alpha = clock.Alpha;
        }

        // The drive follows the global tick. Discrete rolls and cooldowns use
        // elapsed time in UQM's 35 Hz units, including multiple events per tick.
        public bool Tick(double dt, float aim, Vector2 move, bool fire)
        {
            if (!Active || TakeoffRequested) return false;
            alpha = 1;
            Throttle = Vector2.ClampMagnitude(move, 1);
            firePressed |= fire;
            double steps = dt * Rate;
            while (steps > 0 && Active && !TakeoffRequested)
            {
                double part = Math.Min(1 - phase, steps);
                Fly((float)(part / Rate), aim);
                steps -= part;
                phase += part;
                if (phase < 1 - 1e-10) break;
                phase = 0;
                // Keep a short click queued while the nose swings to the pointer.
                bool aligned = Mathf.Abs(Mathf.DeltaAngle(Heading, aim)) < 1;
                bool shoot = (fire || firePressed) && aligned;
                firePressed = !aligned && weaponWait == 0 && (fire || firePressed);
                if (!Step(shoot)) return false;
            }
            return Active && !TakeoffRequested;
        }

        bool Step(bool fire)
        {
            if (weaponWait > 0) --weaponWait;
            else if (fire)
            {
                // Strafing must not deflect a shot away from the pointer.
                Bolts.Add(new Bolt { Position = Position, Velocity = Forward(Heading) * (1.5f * Rate) });
                weaponWait = Has(LanderUpgrade.Shot) ? 7 : 15;
                Sound?.Invoke(Cue.Shoot);
            }
            if (fullWait > 0) --fullWait;
            MoveBolts();
            foreach (var site in Sites)
            {
                if (site.Collected || site.Wrecked) continue;
                if (site.Kind == 2 && site.HP > 0) MoveAnimal(site);
                Vector2 distance = Delta(Position, site.Position);
                if (site.Moonbase)
                {
                    // The station's footprint is 1 by 0.8. Allow contact at its
                    // perimeter, including a lander's radius around the walls.
                    distance.x = Mathf.Max(0, Mathf.Abs(distance.x) - Site.BaseWidth * .5f);
                    distance.y = Mathf.Max(0, Mathf.Abs(distance.y) - Site.BaseHalfHeight);
                }
                float radius = site.Moonbase ? 1.4f : site.Kind == 1 ? 3.5f : site.Kind == 2 ? 2.5f : 2;
                if (distance.sqrMagnitude > radius * radius) continue;
                Contact(site);
                // A report interrupts play immediately, even if multiple sites overlap.
                if (!Active || TakeoffRequested || (site.Collected && !string.IsNullOrWhiteSpace(site.Report)))
                    return false;
            }
            Disasters();
            return Active;
        }

        void MoveBolts()
        {
            const float hitRadius = 1.5f;
            for (int i = Bolts.Count - 1; i >= 0; --i)
            {
                var bolt = Bolts[i];
                var path = bolt.Velocity / Rate;
                foreach (var site in Sites)
                {
                    // UQM ignores zero-value contacts. Allow the lunar machines
                    // to be destroyed without turning them into bio samples.
                    if (site.Collected || site.Kind != 2 || site.HP == 0 ||
                        (site.Amount == 0 && !site.Bulldozer)) continue;
                    Vector2 d = Delta(bolt.Position, site.Position);
                    float t = Mathf.Clamp01(Vector2.Dot(d, path) / path.sqrMagnitude);
                    if ((d - path * t).sqrMagnitude > hitRadius * hitRadius) continue;
                    site.aware = true;
                    site.wander = 0;
                    Vector2 direction = path.normalized;
                    if (--site.HP == 0) site.Velocity = Vector2.zero;
                    else if ((site.node.attributes & 48) != 0) site.Velocity += direction * (.25f * Rate);
                    // Signed distance from the shot line in radii. Use the
                    // swept path so a grazing hit lights the correct edge.
                    if (!site.Bulldozer)
                        AnimalHit?.Invoke(site, direction, Vector2.Dot(d, Vector2.Perpendicular(direction)) / hitRadius);
                    if (site.Bulldozer && site.HP == 0)
                    {
                        site.Wreck = new BulldozerWreck { Index = site.Index, Position = site.Position };
                        wrecks?.Add(site.Wreck);
                        Sound?.Invoke(Cue.RobotBlast);
                    }
                    else Sound?.Invoke(site.HP == 0 ? Cue.Can : Cue.Hit);
                    bolt.steps = 0;
                    break;
                }
                var next = bolt.Position + path;
                if (--bolt.steps <= 0 || next.y < 0 || next.y >= Height) Bolts.RemoveAt(i);
                else bolt.Position = Bound(next);
            }
        }

        // CreatureData and lifeform.h use four two-bit fields. A movement decision
        // occurs every fourth animation frame, each of which lasts five updates.
        static readonly float[] AnimalSpeed = { 0, .5f, 1, 1.8f };
        static readonly int[] Danger = { 0, 6, 13, 26 };
        void MoveAnimal(Site site)
        {
            int bits = site.node.attributes;
            float speed = AnimalSpeed[(bits >> 4) & 3] * Rate / 4;
            if (speed == 0) return;
            if (--site.rethink <= 0)
            {
                site.rethink = 20;
                Vector2 d = Delta(site.Position, Position);
                if (d.sqrMagnitude >= Width * Width / 16f) site.aware = false;
                else if (!site.aware && random.NextInt(100) < 5 * (((bits >> 2) & 3) + 1))
                {
                    site.aware = true;
                    site.wander = 0;
                }
                bool pole = site.Position.y <= 0 || site.Position.y >= Height - .25f;
                if (pole) site.wander = 0;
                if (site.wander > 0) --site.wander;
                else if (!site.aware || (bits & 3) == 2)
                {
                    site.Velocity = Forward(random.NextInt(360)) * speed;
                    site.wander = random.NextInt(10, 74);
                }
                else
                {
                    bool flee = (bits & 3) == 1;
                    if (flee && pole) d.y = -d.y;
                    site.Velocity = d.normalized * (flee ? -speed : speed);
                }
            }
            site.lastPosition = site.Position;
            site.Position = Bound(site.Position + site.Velocity / Rate);
        }

        void Contact(Site site)
        {
            if (site.Kind == 2 && site.HP > 0)
            {
                if (random.NextInt(128) < Danger[(site.node.attributes >> 6) & 3])
                {
                    Sound?.Invoke(Cue.Bite);
                    Hurt(LanderUpgrade.Biological);
                }
                return;
            }
            if (site.Kind != 1)
            {
                int space = site.Kind == 0 ? MineralLimit - Minerals : Hold - Bio;
                if (space <= 0)
                {
                    if (fullWait == 0) Sound?.Invoke(Cue.Full);
                    fullWait = Rate;
                    return;
                }
                // As in pickupMineralNode / pickupBioNode, partial pickup consumes the node.
                site.Retrieved = Mathf.Min(site.Amount, space);
                if (site.Kind == 0)
                {
                    cargo[site.Category] += site.Retrieved;
                    Minerals += site.Retrieved;
                }
                else Bio += site.Retrieved;
            }
            // Ruin reports advance in visitation order irrespective of which ruin is reached first.
            var encounter = site.node;
            if (site.Ruin)
            {
                // genpku, gendru and gensup skip the artifact report when
                // it was already given by a living race, even after trading it.
                if (ruinsVisited == 0 && quests != null && surface.energy[0].takeoff &&
                    quests.CheckRuinAlreadyLooted(star))
                    ruinsVisited = 1;
                if (ruinsVisited >= surface.energy.Length || string.IsNullOrEmpty(surface.energy[ruinsVisited].report))
                {
                    site.Collected = true;
                    return;
                }
                encounter = surface.energy[ruinsVisited++];
                site.ReportNumber = ruinsVisited;
            }
            if (encounter.casualties > 0) Hurt(LanderUpgrade.None, encounter.casualties);
            if (!Active) return;
            TakeoffRequested = encounter.takeoff;
            site.Report = encounter.report;
            if (quests != null && site.Kind == 1)
            {
                // genvault, genwreck and genspa use alternate reports.
                switch (site.Model)
                {
                    case "syreenvault":
                        site.ReportNumber = quests.Vault.ReportNumber;
                        site.Report = DiscoveryText.Report("SYRVAULT " + site.ReportNumber);
                        TakeoffRequested = site.ReportNumber == 2;
                        break;
                    case "urquanwreck":
                        site.ReportNumber = quests.Portal.WarpPodRecovered ? 2 : 1;
                        site.Report = DiscoveryText.Report("URQWRECK " + site.ReportNumber);
                        TakeoffRequested = site.ReportNumber == 1;
                        break;
                    case "umgahcaster":
                        site.Report = DiscoveryText.Report(quests.Spathi.Shielded ? "UMGTRANS 1" : "UMGTRANS 2");
                        TakeoffRequested = true;
                        break;
                }
            }
            site.Collected = true;
            Pickup = site;
            Sound?.Invoke(Cue.Pickup);
            Collected?.Invoke(site);
        }

        // Per-update probabilities out of 256 from planets/lander.c PlanetSide.
        static readonly int[] Quake = { 0, 0, 3, 6, 12, 24, 48, 96 };
        static readonly int[] Storm = { 0, 0, 3, 6, 9, 18, 36, 72 };
        static int Heat(int c) => c < 100 ? 0 : c < 150 ? 3 : c < 250 ? 6 :
            c < 350 ? 12 : c < 550 ? 36 : c < 800 ? 72 : 144;

        void Spawn(Cue kind)
        {
            bool bolt = kind == Cue.Lightning;
            // UQM places ground hazards in the central 3/4 of a 242x107 viewport.
            float extent = bolt ? .25f : .1875f;
            Vector2 offset = new Vector2(random.NextInt(242) - 121, random.NextInt(107) - 53) * extent;
            Hazards.Add(new Hazard {
                Kind = kind, Position = Bound(Position + offset), heading = random.NextInt(360),
                duration = bolt ? random.NextInt(11, 21) : kind == Cue.Quake ? 45 : 12,
                targeted = bolt && random.NextInt(4) == 0
            });
            if (kind != Cue.Quake) Sound?.Invoke(kind);
        }

        void Disasters()
        {
            if (random.NextInt(256) < Quake[Mathf.Clamp(surface.tectonics, 0, 7)]) Spawn(Cue.Quake);
            if (random.NextInt(256) < Heat(surface.temperature)) Spawn(Cue.Lava);
            if (random.NextInt(256) < Storm[Mathf.Clamp(surface.weather, 0, 7)]) Spawn(Cue.Lightning);
            bool struck = false;
            for (int i = Hazards.Count - 1; i >= 0; --i)
            {
                Hazard h = Hazards[i];
                if (++h.age >= h.duration)
                {
                    Hazards.RemoveAt(i);
                    continue;
                }
                if (h.Kind == Cue.Lightning)
                {
                    if (h.targeted)
                    {
                        h.Position = Position;
                        struck |= random.NextInt(10) == 0;
                    }
                    continue;
                }
                if (h.Kind == Cue.Lava && h.age == 5 && random.NextInt(10) != 0)
                {
                    Hazards.Add(new Hazard {
                        Kind = Cue.Lava, Position = Bound(h.Position + Forward(h.heading)),
                        heading = h.heading + 22.5f * random.NextInt(-1, 2), duration = h.duration
                    });
                }
                if (h.Kind == Cue.Quake && h.age == 39) Sound?.Invoke(Cue.Quake);
                float radius = h.Kind == Cue.Lava ? 1.75f : Mathf.Max(0, (h.Progress - .3f) * 5f);
                if (Delta(Position, h.Position).sqrMagnitude < radius * radius && random.NextInt(4) == 0)
                {
                    Hurt(h.Kind == Cue.Quake ? LanderUpgrade.Earthquake : LanderUpgrade.Lava);
                    if (Lost) return;
                }
            }
            if (struck) Hurt(LanderUpgrade.Lightning);
        }
    }
}
