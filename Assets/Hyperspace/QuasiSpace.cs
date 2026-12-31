using UnityEngine;
using static UQM.Title.GameLanguage;

namespace UQM.Hyperspace
{
    // Destination IDs follow the 502 solar systems. Keep each vortex paired
    // with its HyperSpace endpoint, in plandata.c / hyper.h order (tenths).
    public static class QuasiSpace
    {
        public const int First = 502, Home = First + 15, Gate = Home + 1;
        public const int SpawnerCost = 1000; // planets/devices.c, 10 fuel units
        public static Vector2 Center => new(5000, 5000);
        static readonly (Vector2 entry, Vector2 exit)[] routes = {
            (new(4760, 4580), new(4091, 7748)),
            (new(5020, 4600), new(3184, 4906)),
            (new(4680, 4640), new(9211, 6104)),
            (new(5160, 4660), new(5673, 1207)),
            (new(5060, 4740), new(1910,  926)),
            (new(4580, 4920), new(8607,  151)),
            (new(4920, 4920), new(  50, 1647)),
            (new(4760, 4960), new(6117, 4131)),
            (new(4480, 5040), new(5658, 9712)),
            (new(4660, 5140), new(2302, 3988)),
            (new(5200, 5140), new( 112, 9409)),
            (new(5300, 5280), new(7752, 8906)),
            (new(5440, 5320), new( 368, 6332)),
            (new(4880, 5380), new(9735, 3153)),
            (new(5200, 5400), new(5850, 6213))
        };

        public static bool Contains(int id) => id is >= First and <= Gate;
        public static Vector2 Position(int id) => id switch {
            Gate => Center,
            Home => new(6134, 5900),
            _ => routes[id - First].entry
        };
        public static Vector2 Exit(int id) => id == Gate ? StarCatalog.Portal : routes[id - First].exit;

        // Stable numbering in the remake lets the player correlate a visible
        // portal with its destination in the chart, even after changing language.
        public static string Name(int id) => id switch {
            Home => Text("Falayalaralfali", "Фалаяларалфали"),
            Gate => Text("Natural portal", "Природный портал"),
            _ => Text("Portal ", "Портал ") + (id - First + 1).ToString("00")
        };
    }
}
