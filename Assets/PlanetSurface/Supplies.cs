using System;
using System.Collections.Generic;
using static UQM.Title.GameLanguage;

namespace UQM.PlanetSurface
{
    // ElementWorth in globdata.c, in the same order as Supplies.ByCategory.
    // The scanner, cargo manifest and starbase sales share these prices.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class Minerals
    {
        internal static readonly IReadOnlyList<int> Prices = Array.AsReadOnly(new[] { 1, 2, 3, 4, 5, 6, 8, 25 });
        public static int Price(int category) => Prices[category];
        public static string Name(int category) => category switch {
            0 => Text("Common","Обычные"),
            1 => Text("Corrosive","Едкие вещества"),
            2 => Text("Base metals","Основные металлы"),
            3 => Text("Noble gases","Благородные газы"),
            4 => Text("Rare earths","Редкоземельные"),
            5 => Text("Precious","Драгоценные"),
            6 => Text("Radioactive","Радиоактивные"),
            7 => Text("Exotic","Экзотические"),
            _ => throw new ArgumentOutOfRangeException(nameof(category))
        };
    }

    // Spine equipment uses the IDs in sis.h. Zero denotes an unoccupied
    // socket. Each occupied drive or jet socket represents a pair.
    public enum Module
    {
        Empty = 0,
        CrewPod = 3, StorageBay = 4, FuelTank = 5, HighEfficiencyFuel = 6,
        Dynamo = 7, ShivaFurnace = 8, Gun = 9, Blaster = 10, Cannon = 11,
        TrackingSystem = 12, PointDefense = 13
    }

    [Serializable]
    public sealed class Escort
    {
        public int Type, Crew;
        // Earth hangar, 1..12. Older saves and ships received in dialogue
        // have no assigned bay until they first enter the shipyard.
        public int Bay;
        public bool Fwiffo;
        public Melee.ShipStats Stats => Melee.Fleet.Stats[Type];
        public bool IsValid => Type >= 0 && Type < Melee.Fleet.Stats.Length &&
            Crew >= 0 && Crew <= Stats.MaxCrew;
    }

    // The profile stores the installed hardware and actual stores. Always
    // derive limits and performance from the sockets, including after a load.
    [Serializable]
    public sealed class Supplies
    {
        const int Cruiser = 5; // Melee.Fleet roster order
        internal const int FuelReserve = 1000;
        public string ShipName = "Vindicator";
        public int Crew = 50, Landers = 1, Fuel = FuelReserve; // fuel in hundredths
        public int ResourceUnits, Minerals, Bio;
        public int[] ByCategory = new int[8];
        // Only earned technology belongs in the save and trader dialogue.
        public const LanderUpgrade AllUpgrades = LanderUpgrade.Biological | LanderUpgrade.Earthquake |
            LanderUpgrade.Lightning | LanderUpgrade.Lava | LanderUpgrade.Speed | LanderUpgrade.Cargo |
            LanderUpgrade.Shot;
        public LanderUpgrade Upgrades;
        public LanderUpgrade EffectiveUpgrades => Title.TitleSettings.DeveloperMode ? AllUpgrades : Upgrades;
        public Escort[] Fleet = { new Escort { Type = Cruiser, Crew = Melee.Fleet.Stats[Cruiser].Crew } };
        public bool[] DriveSlots = new bool[11], JetSlots = new bool[8];
        public Module[] ModuleSlots = new Module[16];

        // Fixed equipment follows the captain's assault quest. Standalone
        // Super Melee loadouts have only the player-changeable hardware.
        [field: NonSerialized] internal Campaign.AssaultQuest Assault { private get; set; }
        internal bool BombInstalled => Assault?.Refitted == true;
        internal const int BombSlots = 10;
        internal int FixedModuleCount => BombInstalled ? BombSlots : 0;

        // globdata.c starts the expedition at Sol with one Earthling Cruiser.
        public Supplies()
        {
            DriveSlots[5] = DriveSlots[6] = true;
            JetSlots[0] = JetSlots[6] = true;
            ModuleSlots[1] = Module.FuelTank;
            ModuleSlots[2] = Module.CrewPod;
            ModuleSlots[8] = Module.StorageBay;
            ModuleSlots[15] = Module.Gun;
        }

        int Count(Module kind)
        {
            int count = 0;
            foreach (var part in ModuleSlots) if (part == kind) ++count;
            return count;
        }

        static int Installed(bool[] slots)
        {
            int count = 0;
            foreach (bool installed in slots) if (installed) ++count;
            return count;
        }

        public int CrewCapacity => 50 * Count(Module.CrewPod);

        // planets/roster.c moves one enlisted crew member via the flagship.
        // The captain is separate, escorts keep their pilot, and the Syreen
        // can exceed their normal complement only by capturing crew in battle.
        internal bool CanTransferCrew(int escortIndex, int delta)
        {
            if (escortIndex < 0 || escortIndex >= Fleet.Length) return false;
            var escort = Fleet[escortIndex];
            return delta switch {
                1 => Crew > 0 && escort.Crew < escort.Stats.Crew,
                -1 => Crew < CrewCapacity && escort.Crew > 1,
                _ => false
            };
        }

        internal bool TryTransferCrew(int escortIndex, int delta)
        {
            if (!CanTransferCrew(escortIndex,delta)) return false;
            Fleet[escortIndex].Crew += delta;
            Crew -= delta;
            return true;
        }

        public int Capacity => 500 * Count(Module.StorageBay);
        public int MineralValue
        {
            get
            {
                int value = 0;
                for (int i = 0; i < ByCategory.Length; ++i)
                    value += ByCategory[i] * PlanetSurface.Minerals.Price(i);
                return value;
            }
        }
        public static int TankCapacity(Module part) => part switch {
            Module.FuelTank => 5000, Module.HighEfficiencyFuel => 10000, _ => 0
        };

        public int FuelCapacity
        {
            get
            {
                int capacity = FuelReserve;
                foreach (var part in ModuleSlots) capacity += TankCapacity(part);
                return capacity;
            }
        }

        // sis.c GetFuelTankForFuelUnit fills the internal reserve first,
        // then the tanks from bow to stern. Moving a tank redistributes fuel.
        public int FuelInTank(int slot)
        {
            int remaining = Fuel - FuelReserve;
            for (int i = ModuleSlots.Length - 1; i > slot; --i)
                remaining -= TankCapacity(ModuleSlots[i]);
            return Math.Clamp(remaining, 0, TankCapacity(ModuleSlots[slot]));
        }

        // solarsys.c uses the same increment for every firing and each
        // extra pair's speed allowance. sis.c displays that cap directly.
        public const int ThrustImpulse = 8;
        public int DrivePairs => Installed(DriveSlots);
        public int SteeringPairs => Installed(JetSlots);
        public int TurnWait => 17 - 2 * SteeringPairs;
        public int MaxVelocity => (5 + DrivePairs) * ThrustImpulse;
        public float DegreesPerSecond => 22.5f * 30 / (1 + TurnWait);

        // DrawFlagshipStats in sis.c reports these values before the battle
        // thrust is rounded up. Combat energy is regeneration per ten seconds.
        public int TurningRate => 18 - TurnWait;
        public int EnergyRegeneration => 1 + Count(Module.ShivaFurnace);
        public int EnergyWait => Math.Max(4, 10 - 2 * Count(Module.Dynamo));
        public float CombatEnergy => 240f * EnergyRegeneration / (1 + EnergyWait);

        // ships/sis_ship/sis_ship.c charges once per installed gun, including
        // the mounts that launch two shots.
        public int Trackers => Math.Min(3, Count(Module.TrackingSystem));
        public int Defense => Math.Min(8, Count(Module.PointDefense));
        public bool HasGuns => Count(Module.Gun) + Count(Module.Blaster) + Count(Module.Cannon) > 0;
        public int WeaponCost
        {
            get
            {
                var guns = Melee.ShipWeapons.For("flagship");
                return guns.primary.volleyCost + guns.primary.trackerCost * Trackers +
                    guns.Gun(Module.Gun).cost * Count(Module.Gun) +
                    guns.Gun(Module.Blaster).cost * Count(Module.Blaster) +
                    guns.Gun(Module.Cannon).cost * Count(Module.Cannon);
            }
        }
        public int ThrustWait => 6 - DrivePairs / 2;
        public int BattleThrust => (MaxVelocity / 16 + 1) * 4;
        public int HyperSpaceThrust => BattleThrust - 4;
        public Melee.ShipStats BattleStats => new("flagship", ShipName, "Guns", "Point defense",
            16, Crew + 1, 42, 10, BattleThrust, 4, TurnWait, ThrustWait, EnergyRegeneration, EnergyWait,
            this, maxCrew: CrewCapacity + 1); // include the captain

        public bool IsValid
        {
            get
            {
                if (string.IsNullOrWhiteSpace(ShipName) || DriveSlots?.Length != 11 ||
                    JetSlots?.Length != 8 || ModuleSlots?.Length != 16 || ByCategory?.Length != 8 ||
                    Fleet == null || Fleet.Length > 12 || Array.Exists(Fleet, e => e == null || !e.IsValid))
                    return false;
                for (int i = 0; i < ModuleSlots.Length; ++i)
                {
                    var part = ModuleSlots[i];
                    if (part == Module.Empty) continue;
                    if (part < Module.CrewPod || part > Module.PointDefense) return false;
                    if (part >= Module.Gun && part <= Module.Cannon && i > 0 && i < 13) return false;
                }
                int capacity = Capacity;
                foreach (int amount in ByCategory) if (amount < 0 || amount > capacity) return false;
                return Crew >= 0 && Crew <= CrewCapacity && Fuel >= 0 && Fuel <= FuelCapacity &&
                    Landers >= 0 && Landers <= 10 && ResourceUnits >= 0 && Bio >= 0 &&
                    Minerals >= 0 && Minerals <= capacity;
            }
        }
    }
}
