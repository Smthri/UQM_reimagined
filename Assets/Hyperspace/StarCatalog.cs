using System;
using UnityEngine;
using UQM.SolarSystem;

namespace UQM.Hyperspace
{
    // Share the same system assets across flight and the chart. IDs are the
    // zero-based indices of the HyperSpace entries in plandata.c.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class StarCatalog
    {
        static StarHeader[] stars;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => stars = null;

        public static StarHeader[] All => stars ??= Load();
        public static StarHeader Sol => All[82];
        public static StarHeader Find(int id) => id >= 0 && id < All.Length ? All[id] : null;

        static StarHeader[] Load()
        {
            var result = StarHeader.Catalog();
            Array.Sort(result, (a, b) => a.id.CompareTo(b.id));
            for (int i = 0; i < result.Length; ++i)
                if (result[i].id != i)
                    throw new InvalidOperationException($"Expected star system {i}, found {result[i].id}");
            return result;
        }

        // One coordinate step is 0.1 on the chart and consumes 0.01 fuel.
        public static Vector2 Position(StarHeader star) => new(star.x, star.y);

        // hyper.h and gameev.c schedule the natural gate separately from
        // the 502 systems. The first opening is a month after New Game.
        public static Vector2Int Portal => new(438, 6372);
        // pstarmap.c always uses star string 132, even after meeting the Arilou.
        internal static string PortalName => Title.GameLanguage.Text("UNKNOWN", "НЕИЗВЕСТНО");
        public static bool PortalOpen(DateTime date) =>
            date >= new DateTime(2155, 3, 17) && date.Day >= 17 && date.Day < 20;
    }
}
