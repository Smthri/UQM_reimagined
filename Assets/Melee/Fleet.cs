using System;
using UQM.PlanetSurface;

namespace UQM.Melee
{
    // UQM 0.7.0, src/uqm/ships/*/*.c. Keep the native units here. One display
    // pixel = four world units. Wait counters run at 24 Hz in the original.
    public readonly struct ShipStats
    {
        public readonly string Key, Name, Primary, Secondary;
        public readonly int Cost, Crew, MaxCrew, Energy, InitialEnergy, Mass;
        public readonly int MaxThrust, ThrustIncrement, TurnWait, ThrustWait;
        public readonly int Regen, EnergyWait;
        readonly PlanetSurface.Supplies loadout;
        public ShipWeapons Weapons => ShipWeapons.For(Key);
        public int PrimaryCost => loadout?.WeaponCost ?? Weapons.primary.cost;
        public int SecondaryCost => Secondary == "" ? 0 : Weapons.secondary.cost * (loadout?.Defense ?? 1);

        public ShipStats(string key, string name, string primary, string secondary,
            int cost, int crew, int energy, int mass,
            int maxThrust, int thrustIncrement, int turnWait, int thrustWait,
            int regen, int energyWait, PlanetSurface.Supplies loadout = null,
            int? maxCrew = null, int? initialEnergy = null)
        {
            Key = key;
            Name = name;
            Primary = primary;
            Secondary = secondary;
            Cost = cost;
            Crew = crew;
            MaxCrew = maxCrew ?? crew;
            Energy = energy;
            InitialEnergy = initialEnergy ?? energy;
            Mass = mass;
            MaxThrust = maxThrust;
            ThrustIncrement = thrustIncrement;
            TurnWait = turnWait;
            ThrustWait = thrustWait;
            Regen = regen;
            EnergyWait = energyWait;
            this.loadout = loadout;
        }
    }

    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class Fleet
    {
        // MainMenu and Melee share these during the session. -1 rolls a random ship on launch.
        public static int Player = 5, Opponent = 15;
        public static bool Selecting;
        internal const string FlagshipName = "Precursor Flagship";
        static Supplies playerFlagship, opponentFlagship;

        // These two builds belong only to the picker and its rematches.
        // Switching hulls keeps the previous fit for that side.
        internal static Supplies Loadout(bool cpu)
        {
            if ((cpu ? Opponent : Player) != (int)Hull.Flagship) return null;
            ref var ship = ref (cpu ? ref opponentFlagship : ref playerFlagship);
            return ship ??= new Supplies {
                ShipName = FlagshipName, Fleet = Array.Empty<Escort>(), Upgrades = Supplies.AllUpgrades
            };
        }

        internal static void Restore(Ship player, Ship enemy)
        {
            Player = (int)player.hull;
            Opponent = (int)enemy.hull;
            if (player.hull == Hull.Flagship) playerFlagship = player.loadout;
            if (enemy.hull == Hull.Flagship) opponentFlagship = enemy.loadout;
        }

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSession()
        {
            Player=5;
            Opponent=15;
            Selecting=false;
            playerFlagship=opponentFlagship=null;
        }

        // starbase.c sends a seven-crew Avenger. It shares the hull and
        // flamethrower with the regular ship, but has no secondary weapon.
        static ShipStats Avenger(bool damaged) => new("avenger", "Ilwrath Avenger", "Flamethrower",
            damaged ? "" : "Cloak", 10, damaged ? 7 : 22, 16, 7, 25, 5, 2, 0,
            4, 4, maxCrew: 22);
        static readonly ShipStats StarbaseAvenger = Avenger(true);

        // Original melee order in supermelee/meleeship.h and the Blender roster in melee/fleet.py.
        public static readonly ShipStats[] Stats =
        {
            new ShipStats("guardian", "Androsynth Guardian", "Acid bubbles", "Blazer",
                15, 20, 24, 6,   24, 3, 4, 0,   1, 8),
            new ShipStats("skiff", "Arilou Skiff", "Auto laser", "Teleport",
                16, 6, 20, 1,   40, 40, 0, 0,   1, 6),
            new ShipStats("broodhome", "Chenjesu Broodhome", "Crystal shard", "Deploy DOGI",
                28, 36, 30, 10,   27, 3, 6, 4,   1, 4),
            new ShipStats("avatar", "Chmmr Avatar", "Heavy laser", "Tractor beam",
                30, 42, 42, 10,   35, 7, 3, 5,   1, 1),
            new ShipStats("mauler", "Druuge Mauler", "Recoil cannon", "Burn crew",
                17, 14, 32, 5,   20, 2, 4, 1,   1, 50),
            new ShipStats("cruiser", "Earthling Cruiser", "Homing nuke", "Point defense",
                11, 18, 18, 6,   24, 3, 1, 4,   1, 8),
            Avenger(false),
            new ShipStats("marauder", "Kohr-Ah Marauder", "Spinning blade", "F.R.I.E.D.",
                30, 42, 42, 10,   30, 6, 4, 6,   1, 4),
            new ShipStats("trader", "Melnorme Trader", "Charged shot", "Confusion beam",
                18, 20, 42, 7,   36, 6, 4, 4,   1, 4),
            new ShipStats("xform", "Mmrnmhrm X-Form", "Lasers / homing", "Transform",
                19, 20, 10, 3,   20, 5, 2, 1,   2, 6),
            new ShipStats("podship", "Mycon Podship", "Plasmoid", "Regrow crew",
                21, 20, 40, 7,   27, 9, 6, 6,   1, 4),
            new ShipStats("nemesis", "Orz Nemesis", "Howitzer", "Launch marines",
                23, 16, 20, 4,   35, 5, 1, 0,   1, 6),
            new ShipStats("fury", "Pkunk Fury", "Three-way cannon", "Insult",
                20, 8, 12, 1,   64, 16, 0, 0,   0, 0),
            new ShipStats("scout", "Shofixti Scout", "Energy dart", "Glory device",
                5, 6, 4, 1,   35, 5, 1, 0,   1, 9),
            new ShipStats("probe", "Slylandro Probe", "Lightning", "Absorb asteroid",
                17, 12, 20, 1,   60, 60, 0, 0,   0, 10),
            new ShipStats("eluder", "Spathi Eluder", "Forward cannon", "B.U.T.T.",
                18, 30, 10, 5,   48, 12, 1, 1,   1, 10),
            new ShipStats("blade", "Supox Blade", "Glob gun", "Strafe",
                16, 12, 16, 4,   40, 8, 1, 0,   1, 4),
            new ShipStats("penetrator", "Syreen Penetrator", "Stiletto", "Syreen call",
                13, 12, 16, 2,   36, 9, 1, 1,   1, 6, maxCrew: 42),
            new ShipStats("torch", "Thraddash Torch", "Blaster", "Afterburner",
                10, 8, 24, 7,   28, 7, 1, 0,   1, 6),
            new ShipStats("drone", "Umgah Drone", "Antimatter cone", "Reverse jump",
                7, 10, 30, 1,   18, 6, 4, 3,   30, 150),
            new ShipStats("dreadnought", "Ur-Quan Dreadnought", "Fusion blast", "Launch fighters",
                30, 42, 42, 10,   30, 6, 4, 6,   1, 4),
            new ShipStats("jugger", "Utwig Jugger", "Six-shot cannon", "Absorb shield",
                22, 20, 20, 8,   36, 6, 1, 6,   0, 255, initialEnergy: 10),
            new ShipStats("intruder", "VUX Intruder", "Gigawatt laser", "Limpet mines",
                12, 20, 40, 6,   21, 7, 6, 4,   1, 8),
            new ShipStats("terminator", "Yehat Terminator", "Twin autocannons", "Force shield",
                23, 20, 10, 3,   30, 6, 2, 2,   2, 6),
            new ShipStats("stinger", "Zoq-Fot-Pik Stinger", "Antimatter spray", "Tongue",
                6, 10, 10, 5,   40, 10, 1, 0,   1, 4),
        };

        internal static int BaseIndex(Hull hull) => (int)(hull == Hull.DamagedAvenger ? Hull.Avenger : hull);

        internal static ShipStats StatsFor(Hull hull) => hull switch {
            Hull.DamagedAvenger => StarbaseAvenger,
            Hull.SaMatra => Fortress.Stats,
            _ => Stats[(int)hull]
        };

        // races.h RACE_SHIP_COST. The Trader and Probe have campaign values
        // different from 100 times their Super Melee point values.
        internal static int CostRU(Hull hull) => hull switch {
            Hull.Trader => 3600, Hull.Probe => 4400,
            Hull.SaMatra or Hull.Flagship => 0,
            _ => StatsFor(hull).Cost * 100
        };

        public static readonly string[] Keys = Array.ConvertAll(Stats, s => s.Key);
        public static readonly string[] Names = Array.ConvertAll(Stats, s => s.Name);
        public static readonly string[] Primary = Array.ConvertAll(Stats, s => s.Primary);
        public static readonly string[] Secondary = Array.ConvertAll(Stats, s => s.Secondary);

        public static readonly ShipStats YWing = new ShipStats(
            "ywing", "Mmrnmhrm Y-Wing", "Homing missiles", "Transform",
            19, 20, 10, 3,   50, 10, 14, 0,   1, 6);
    }
}
