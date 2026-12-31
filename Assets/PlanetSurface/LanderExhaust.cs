using UnityEngine;

namespace UQM.PlanetSurface
{
    // The Drive shader's U=1 edge stays on the nozzle as each jet grows.
    // All positions are in the lander's local, one-unit-long model space.
    sealed class LanderExhaust
    {
        readonly Transform main, retro, port, starboard, core;
        Vector2 power;

        public LanderExhaust(Transform hull, Material drive)
        {
            Transform Group(string name, float x, float y, float z)
            {
                var t = new GameObject(name).transform;
                t.SetParent(hull, false);
                t.localPosition = new Vector3(x, y, z);
                t.gameObject.SetActive(false);
                return t;
            }

            void Jet(Transform group, float x, float y, float angle, float length, float width)
            {
                var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad.name = "Exhaust";
                Object.Destroy(quad.GetComponent<Collider>());
                quad.GetComponent<MeshRenderer>().sharedMaterial = drive;
                var t = quad.transform;
                t.SetParent(group, false);
                t.localRotation = Quaternion.Euler(0, 0, angle);
                t.localScale = new Vector3(length, width, 1);
                t.localPosition = new Vector3(x, y) - t.localRotation * Vector3.right * (length / 2);
            }

            core = hull.Find("Thrust");
            main = Group("Main drive", 0, -.48f, -.23f);
            retro = Group("Retro jets", 0, .06f, -.14f);
            port = Group("Port jets", -.43f, 0, -.13f);
            starboard = Group("Starboard jets", .43f, 0, -.13f);
            Jet(main, 0, 0, 90, .78f, .36f);
            foreach (int side in new[] { -1, 1 })
            {
                Jet(main, side * .38f, .02f, 90, .38f, .17f);
                Jet(retro, side * .38f, 0, -90, .44f, .18f);
                float y = -.16f + side * .1f;
                Jet(port, 0, y, 0, .39f, .16f);
                Jet(starboard, 0, y, 180, .39f, .16f);
            }
        }

        public void SetThrust(Vector2 throttle, float dt)
        {
            power = Vector2.MoveTowards(power, throttle, 10 * dt);
            main.gameObject.SetActive(power.y > .01f);
            retro.gameObject.SetActive(power.y < -.01f);
            port.gameObject.SetActive(power.x > .01f);
            starboard.gameObject.SetActive(power.x < -.01f);
            if (Mathf.Abs(power.y) > .01f)
                (power.y > 0 ? main : retro).localScale = new Vector3(1, Mathf.Abs(power.y), 1);
            if (Mathf.Abs(power.x) > .01f)
                (power.x > 0 ? port : starboard).localScale = new Vector3(Mathf.Abs(power.x), 1, 1);

            // Keep the solid plume anchored to the engine bell as its length pulses.
            core.gameObject.SetActive(main.gameObject.activeSelf);
            if (!core.gameObject.activeSelf) return;
            float length = power.y * (.85f + .12f * Mathf.Sin(Time.time * 24));
            core.localScale = new Vector3(.5f + .5f * power.y, length, 1);
            core.localPosition = new Vector3(0, -.478f * (1 - length), 0);
        }
    }
}
