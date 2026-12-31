using UQM.PlanetSurface;
using UnityEngine;

namespace UQM.SolarSystem
{
    public static class FlagshipModel
    {
        internal static Transform Templates => Resources.Load<GameObject>("SolarShips/Starter").transform;
        static Transform Refit => Resources.Load<GameObject>("SolarShips/Chmmr/Refit").transform;
        static Material RefitHull => Resources.Load<Material>("SolarShips/Chmmr/RefitHull");

        // The refit FBX is centred on the charge. Keep the two field
        // collars in their authored positions for the outfit close-up.
        internal static Transform CreateBomb(Transform parent)
        {
            var refit = Refit;
            var finish = RefitHull;
            var core = Instantiate(refit, parent, "module4", finish);
            Instantiate(refit, core, "module3", finish);
            Instantiate(refit, core, "module5", finish);
            return core;
        }

        // The store and the fitted ship must use the same meshes and atlas.
        internal static Transform CreatePart(Transform parent, int id) =>
            Instantiate(Templates, parent, $"Part{id}", Resources.Load<Material>("SolarShips/StarterHull"));

        static Transform Instantiate(Transform templates, Transform parent, string name, Material material)
        {
            var part = Object.Instantiate(templates.Find(name), parent, false);
            part.GetComponent<MeshRenderer>().sharedMaterial = material;
            return part;
        }

        // In flight the visible strips are only a few pixels long. Refresh
        // once per external unit consumed, including the last drop in a tank.
        internal static int GaugeUnits(int fuel) => Mathf.Max(0, (fuel - Supplies.FuelReserve + 99) / 100);

        // The two Blender masters have five and ten lamps per end plate.
        // One lamp represents ten fuel units (1,000 hundredths). Keep the
        // fractional row for single-unit purchases and the roof indicators.
        internal static void ShowFuel(Transform part, Supplies ship, int slot)
        {
            var gauge = new MaterialPropertyBlock();
            gauge.SetVector("_FuelGauge", new Vector4(ship.FuelInTank(slot) / 1000f,
                Supplies.TankCapacity(ship.ModuleSlots[slot]) / 1000f, 0, 0));
            part.GetComponent<MeshRenderer>().SetPropertyBlock(gauge);
        }

        internal static void RefreshFuel(Transform model, Supplies ship)
        {
            for (int i = ship.FixedModuleCount; i < ship.ModuleSlots.Length; ++i)
                if (Supplies.TankCapacity(ship.ModuleSlots[i]) > 0)
                    ShowFuel(model.Find($"module{i}"), ship, i);
        }

        // The flight view and the status display use the same saved layout.
        // The FBX stores each external part once, with a left/right nozzle
        // pair per drive or steering slot. The hull is one unit long, bow +Y.
        public static GameObject Create(Transform parent, Supplies ship)
        {
            var templates = Templates;
            var material = Resources.Load<Material>("SolarShips/StarterHull");
            var model = Instantiate(templates, parent, "Hull", material).gameObject;
            model.name = "Precursor Flagship";

            void Mount(string socket, Transform part)
            {
                part.name = socket;
                part.localPosition = templates.Find(socket).localPosition;
            }
            void Equip(string socket, int id) =>
                Mount(socket, Instantiate(templates, model.transform, $"Part{id}", material));

            for (int i = 0; i < ship.DriveSlots.Length; ++i)
                if (ship.DriveSlots[i]) Equip($"drive{i}", 1);
            for (int i = 0; i < ship.JetSlots.Length; ++i)
                if (ship.JetSlots[i]) Equip($"jet{i}", 2);
            int first = ship.FixedModuleCount;
            if (first > 0)
            {
                // The Chmmr master names each section for its socket. Reuse
                // the same mesh for each repeated collar and crystal bank.
                var refit = Refit;
                var finish = RefitHull;
                for (int i = 0; i < first; ++i)
                {
                    string socket = $"module{i}";
                    Mount(socket, Instantiate(refit, model.transform, socket, finish));
                }
            }
            for (int i = first; i < ship.ModuleSlots.Length; ++i)
                if (ship.ModuleSlots[i] != Module.Empty) Equip($"module{i}", (int)ship.ModuleSlots[i]);
            RefreshFuel(model.transform, ship);
            return model;
        }

        public static GameObject CreateStarbase(Transform parent)
        {
            // Preserve the profile and one-unit diameter of the prefab variant
            // while its orbital parent changes apparent size with camera zoom.
            var root = new GameObject("Starbase");
            root.transform.SetParent(parent, false);
            Object.Instantiate(Resources.Load<GameObject>("SolarShips/Station"), root.transform, false);
            return root;
        }
    }
}
