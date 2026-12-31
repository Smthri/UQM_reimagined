using UnityEngine;

namespace UQM.SolarSystem
{
    // Reuse the title scene's pulsing drive material. Its U=1 edge is the
    // nozzle, so each quad grows away from a fixed point on the rolling hull.
    sealed class FlagshipExhaust
    {
        readonly Transform main, retro;
        float power;

        public FlagshipExhaust(Transform hull, Material material)
        {
            Transform Group(string name, float y)
            {
                var root = new GameObject(name).transform;
                root.SetParent(hull, false);
                root.localPosition = new Vector3(0, y, 0);
                return root;
            }

            void Jet(Transform group, float x, float angle, float length, float width, float offset = 0)
            {
                var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad.name = "Exhaust";
                Object.Destroy(quad.GetComponent<Collider>());
                quad.GetComponent<MeshRenderer>().sharedMaterial = material;
                var t = quad.transform;
                t.SetParent(group, false);
                t.localRotation = Quaternion.Euler(0, 0, angle);
                t.localScale = new Vector3(length, width, 1);
                t.localPosition = new Vector3(x, offset, 0) - t.localRotation * Vector3.right * (length / 2);
            }

            main = Group("Main drive", -.498f);
            Jet(main, 0, 90, .34f, .14f);
            retro = Group("Retro jets", .155f);
            foreach (int side in new[] { -1, 1 })
            {
                Jet(main, side * .039f, 90, .24f, .098f, .008f);
                Jet(retro, side * .24f, -90, .2f, .09f);
            }
        }

        public void SetThrust(float requested, float dt)
        {
            power = dt > 0 ? Mathf.MoveTowards(power, requested, 9 * dt) : 0;
            main.gameObject.SetActive(power > .01f);
            retro.gameObject.SetActive(power < -.01f);
            if (Mathf.Abs(power) > .01f)
                (power > 0 ? main : retro).localScale = new Vector3(1, Mathf.Abs(power), 1);
        }
    }
}
