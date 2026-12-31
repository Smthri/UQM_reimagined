using System;
using System.Collections.Generic;
using UnityEngine;

namespace UQM.Melee
{
    // ShipWeaponsEditor shows the fields used by each weapon and converts
    // original 24 Hz battle units to seconds alongside the editable counters.
    [Serializable]
    public sealed class Weapon
    {
        [Min(0)] public int cost;
        [Min(1)] public int interval;
        [Min(0)] public int damage;
        [Min(1)] public int hitPoints;
        [Min(1)] public int lifetime;
        [Min(0)] public float speed;
        [Min(.01f)] public float radius, launchRadius;
        [Min(.01f)] public float muzzle;
        [Min(0)] public float lateral;
        [Min(.01f)] public float range;
        [Range(0,180)] public float spread;

        [Min(0)] public float turnRate, acceleration, maxSpeed, impulse, drift, trackingAngle;
        [Min(1)] public int period, duration, count;
        [Min(0)] public int drain;
        [Min(0)] public float aiRange, aiSpeed;

        // The two homing defenses have independent animated prefabs.
        public SaMatraProjectile prefab;

        // Parameters specific to lightning, charging and the fitted flagship.
        [Min(1)] public int minLength, maxLength;
        [Min(0)] public float radiusPerDamage;
        [Min(0)] public int volleyCost, trackerCost;
        [Min(0)] public float sideMuzzle;
    }

    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class ShipWeapons : ScriptableObject
    {
        [SerializeField] string key;
        public string Key => key;
        public Weapon primary, secondary;
        public Weapon[] extras;
        public Weapon auxiliary => extras[0];

        // Keep Unity API calls out of Fleet's static initialization. The
        // campaign also reads the roster while deserializing saved ships.
        static Dictionary<string, ShipWeapons> byKey;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCache() => byKey = null;

        public static ShipWeapons For(string key)
        {
            if (byKey == null)
            {
                var weapons = new Dictionary<string, ShipWeapons>();
                foreach (var asset in Resources.LoadAll<ShipWeapons>("Weapons"))
                    if (!weapons.TryAdd(asset.key,asset))
                        throw new InvalidOperationException($"Duplicate weapon set for {asset.key} in Resources/Weapons.");
                byKey = weapons;
            }
            if (!byKey.TryGetValue(key,out var result) || !result)
                throw new InvalidOperationException($"Missing weapon set for {key} in Resources/Weapons.");
            return result;
        }

        // The three flagship gun grades in the same order as sis.h.
        public Weapon Gun(PlanetSurface.Module module) => module switch {
            PlanetSurface.Module.Gun => primary,
            PlanetSurface.Module.Blaster => extras[0],
            PlanetSurface.Module.Cannon => extras[1],
            _ => null
        };

        void OnValidate()
        {
            if (primary == null) return;
            if (key == "probe")
            {
                // The last battle tick is recovery, so a discharge needs at least two.
                primary.interval = Math.Max(2,primary.interval);
                primary.maxLength = Math.Max(primary.minLength,primary.maxLength);
            }
            if (key == "trader")
            {
                // Doubling the payload and durability must fit in an Int32.
                primary.count = Math.Clamp(primary.count,1,30);
                int limit = int.MaxValue >> primary.count;
                primary.damage = Math.Min(primary.damage,limit);
                primary.hitPoints = Math.Min(primary.hitPoints,limit);
            }
        }
    }
}
