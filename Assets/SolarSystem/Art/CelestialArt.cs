using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UQM.SolarSystem
{
    /// <summary>One Blender globe, 59 UQM surface types and a separate map for Earth.</summary>
    public static class CelestialArt
    {
        const string Folder = "Celestial/";
        const int Water = 42, OrangeGas = 54, Earth = 59, Photosphere = 60, Rings = 61;
        static readonly string[] StarNames = { "Blue", "Green", "Orange", "Red", "White", "Yellow" };
        static readonly Vector4[] StarLight = {
            new(.07f, .41f, 1), new(.14f, 1, .32f), new(1, .26f, .035f),
            new(1, .062f, .028f), new(.8f, .92f, 1), new(1, .66f, .057f)
        };

        internal static bool HasRings(int worldType, string name) => worldType == OrangeGas && name == "Saturn";

        public static GameObject CreateSun(Transform parent, string starColor)
        {
            int index = Array.FindIndex(StarNames,
                value => string.Equals(value, starColor, StringComparison.OrdinalIgnoreCase));
            if (index < 0) throw new ArgumentException("Unknown star color " + starColor);
            var sun = Root(parent, "Sun");
            var properties = Paint(Photosphere, .007f, 0);
            properties.SetVector("_Tint", StarLight[index]);
            Model(sun.transform, "Globe", "Globe", properties);
            Aura(sun.transform, properties, 4.8f);
            return sun;
        }

        internal static Transform CreateDrone(Transform parent) =>
            Model(parent, "Ur-Quan Drone", "Fortress", null).transform;

        internal static GameObject SaMatra => Resources.Load<GameObject>(Folder + "Sa-Matra");

        public static GameObject CreatePlanet(Transform parent, int worldType, int seed,
                                              bool shielded = false, string bodyName = null, Vector3 sunDirection = default)
        {
            if (worldType == 254)
            {
                var fortress = Object.Instantiate(SaMatra, parent, false);
                fortress.name = "Sa-Matra";
                return fortress;
            }

            bool earth = worldType == Water && bodyName == "Earth";
            bool saturn = HasRings(worldType, bodyName);
            var planet = Root(parent, "Surface");
            // The globe and its equatorial rings share an axis, independent of orbital phase.
            float tilt = saturn ? -21 : earth ? 23.5f : (seed & 31) - 15;
            planet.transform.localRotation = Quaternion.Euler(saturn ? -24 : -9, 0, tilt);
            float spin = .011f + .006f * ((seed >> 12) & 3);
            if (bodyName == "Venus" || bodyName == "Uranus") spin = -spin;
            var properties = Paint(earth ? Earth : worldType, spin, (seed & 255) / 256f, sunDirection);
            if (shielded)
            {
                properties.SetFloat("_Shield", 1);
                properties.SetVector("_Tint", new Vector4(1, .018f, .025f));
            }
            Model(planet.transform, "Globe", "Globe", properties);
            if (saturn)
                Model(planet.transform, "Saturn Rings", "Globe", Paint(Rings, 0, 0, sunDirection));
            if (shielded) Aura(planet.transform, properties, 1.7f);
            return planet;
        }

        static MaterialPropertyBlock Paint(int tile, float rate, float phase, Vector3 sunDirection = default)
        {
            var block = new MaterialPropertyBlock();
            block.SetFloat("_Cell", tile);
            block.SetVector("_Spin", new Vector4(rate, phase));
            if (sunDirection != default) block.SetVector("_SunDirection", sunDirection);
            return block;
        }

        static void Aura(Transform parent, MaterialPropertyBlock paint, float scale)
        {
            paint.SetFloat("_Span", scale);
            var glow = Model(parent, "Aura", "Glow", paint);
            glow.transform.rotation = Quaternion.identity;
            glow.transform.localScale = Vector3.one * scale;
        }

        static GameObject Root(Transform parent, string name)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            return root;
        }

        static GameObject Model(Transform parent, string mesh, string material, MaterialPropertyBlock paint)
        {
            var obj = Object.Instantiate(Resources.Load<GameObject>(Folder + mesh), parent, false);
            obj.name = mesh;
            var renderer = obj.GetComponentInChildren<MeshRenderer>();
            renderer.sharedMaterial = Resources.Load<Material>(Folder + material);
            if (paint != null) renderer.SetPropertyBlock(paint);
            return obj;
        }
    }
}
