using UnityEngine;

namespace UQM.PlanetSurface
{
    // The lander and its independently fitted equipment remain real 3D meshes.
    public static class SurfaceModels
    {
        public static GameObject Lander(Transform parent)
        {
            var craft = Create(parent, "Lander");
            Create(craft.transform, "Thrust").SetActive(false);
            return craft;
        }

        // Modules share the hull's origin. Only instantiate installed parts
        // so refitting never interrupts banking, aiming or the drive effects.
        internal static void Equip(Transform hull, LanderUpgrade fitted)
        {
            foreach (LanderUpgrade part in System.Enum.GetValues(typeof(LanderUpgrade)))
            {
                if (part == LanderUpgrade.None) continue;
                string name = "Upgrade" + part;
                var obj = hull.Find(name);
                bool enabled = (fitted & part) != 0;
                if (obj) obj.gameObject.SetActive(enabled);
                else if (enabled) Create(hull, name);
            }
        }

        public static GameObject Shot(Transform parent) => Create(parent, "Shot");

        static GameObject Create(Transform parent, string name)
        {
            var models = Resources.Load<GameObject>("Surface/Lander").transform;
            var obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            obj.AddComponent<MeshFilter>().sharedMesh = models.Find(name).GetComponent<MeshFilter>().sharedMesh;
            var renderer = obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = Resources.Load<Material>("Celestial/Fortress");
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return obj;
        }
    }
}
