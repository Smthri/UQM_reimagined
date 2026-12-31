using UnityEngine;

namespace UQM.Melee
{
    public static class Models
    {
        // Texture order matches the planet master's six material slots.
        public const int PlanetVariants = 6;

        // Geometry is already in combat pixels. Keep the local +Y bow and
        // the original hotspot at the root, including the Orz turret pivot.
        public static GameObject Create(string key, Transform parent, int variant = 0)
        {
            var model = Object.Instantiate(Resources.Load<GameObject>("Models/" + key), parent, false);
            bool body = key is "asteroid" or "planet";
            var paint = Resources.Load<Material>(body ? "Models/Surface" : "Models/Fleet");
            foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>())
            {
                renderer.sharedMaterial = paint;
                if (body)
                {
                    var block = new MaterialPropertyBlock();
                    block.SetFloat("_Cell", key == "planet" ? variant % PlanetVariants : PlanetVariants);
                    renderer.SetPropertyBlock(block);
                }
            }
            return model;
        }
    }
}
