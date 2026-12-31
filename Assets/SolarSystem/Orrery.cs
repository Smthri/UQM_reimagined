using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UQM.SolarSystem
{
    // Display coordinates follow ValidateOrbit in solarsys.c (UQM +Y is down).
    // Keep the 2:1 ellipses, but spread out tight inner orbits for the 3D models.
    sealed class Orrery : IDisposable
    {
        public static readonly Color[] RingColors = {
            new Color32(74, 114, 238, 255), new Color32(40, 174, 195, 255),
            new Color32(64, 199, 111, 255), new Color32(238, 72, 65, 255),
            new Color32(255, 155, 56, 255)
        };

        public sealed class Orbit
        {
            readonly float phase, rate, radius;
            readonly Transform pivot, pathTransform;
            Transform model;
            readonly Renderer moonRing;
            readonly MaterialPropertyBlock fade;
            readonly float diameter, targetScale;
            public Vector2 Position => pivot.position;
            public Vector2 Velocity { get; private set; }
            public readonly Orbit[] moons;
            public readonly World data;
            // The rings reach twice the radius of the globe. Use the same
            // silhouette for the marker, mouse target and floating controls.
            public float Diameter => model.localScale.x * targetScale;
            public bool Visible => pivot.gameObject.activeSelf;

            public Orbit(Transform parent, World data, float radius, Material[] lines)
            {
                this.radius = radius;
                this.data = data;
                phase = Mathf.Atan2(-data.y, data.x);
                rate = Mathf.PI * 2 / data.periodSeconds;
                pathTransform = Quad(parent, data.name + " orbit", lines[data.ringClass], 6);
                pathTransform.localScale = new Vector3(2.08f * radius, 1.04f * radius, 1);
                pivot = new GameObject(data.name).transform;
                pivot.SetParent(parent, false);
                model = (data.IsStarbase ? FlagshipModel.CreateStarbase(pivot) :
                    CelestialArt.CreatePlanet(pivot, data.typeId, unchecked((int)data.seed), data.shielded, data.name)).transform;
                diameter = data is Planet ? data.size switch { 0 => 2.45f, 1 => 3.2f, _ => 4.6f }
                    : data.size switch { 0 => .54f, 1 => .7f, _ => 1.05f };
                targetScale = CelestialArt.HasRings(data.typeId, data.name) ? 2 : 1;
                model.localScale = Vector3.one * diameter;
                if (data is Planet planet)
                    moons = Array.ConvertAll(planet.moons, m => new Orbit(pivot, m,
                        diameter * .58f + .9f + (m.radius - 35) * .06f, lines));
                else
                {
                    moonRing = pathTransform.GetComponent<Renderer>();
                    fade = new MaterialPropertyBlock();
                }
            }

            internal void SetShield(bool shielded)
            {
                if (data.shielded == shielded) return;
                var scale = model.localScale;
                model.gameObject.SetActive(false);
                Object.Destroy(model.gameObject);
                data.shielded = shielded;
                model = CelestialArt.CreatePlanet(pivot,data.typeId,unchecked((int)data.seed),shielded,data.name).transform;
                model.localScale = scale;
            }

            public void Place(double time, float zoom, Vector2 ship)
            {
                float a = (float)((phase + rate * time) % (Math.PI * 2));
                float x = radius * Mathf.Cos(a), y = radius * Mathf.Sin(a);
                pivot.localPosition = new Vector3(x, y * .5f, moons == null ? -3 : 0);
                Velocity = new Vector2(-y, x * .5f) * rate;
                if (moons == null)
                {
                    model.localScale = Vector3.one * (zoom * diameter);
                    fade.SetFloat("_Visibility", zoom);
                    moonRing.SetPropertyBlock(fade);
                    return;
                }

                model.localScale = Vector3.one * (diameter * Mathf.Lerp(1, .63f, zoom));
                float proximity = Mathf.InverseLerp(9, 3, Vector2.Distance(ship, Position));
                float visibility = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.42f, .9f, zoom) * proximity);
                foreach (var m in moons)
                {
                    bool show = visibility > 0;
                    m.pivot.gameObject.SetActive(show);
                    m.pathTransform.gameObject.SetActive(show);
                    if (!show) continue;
                    m.Place(time, visibility, ship);
                }
            }

        }

        readonly Transform root;
        readonly Material[] lines;
        readonly Material sky;
        readonly Transform backdrop;
        public readonly Orbit[] planets;
        public readonly float extent, sunRadius;

        static Transform Quad(Transform parent, string name, Material material, float z)
        {
            var obj = GameObject.CreatePrimitive(PrimitiveType.Quad);
            obj.name = name;
            Object.Destroy(obj.GetComponent<Collider>());
            obj.GetComponent<Renderer>().sharedMaterial = material;
            var t = obj.transform;
            t.SetParent(parent, false);
            t.localPosition = Vector3.forward * z;
            return t;
        }

        public Orrery(Transform parent, StarSystem data)
        {
            root = new GameObject(data.name).transform;
            root.SetParent(parent, false);
            sky = new Material(Resources.Load<Shader>("DeepSpace"));
            backdrop = Quad(root, "Star field", sky, 200);
            var shader = Resources.Load<Shader>("Orbit");
            lines = Array.ConvertAll(RingColors, c => new Material(shader) { color = c });
            var sun = CelestialArt.CreateSun(root, data.starColor);
            sunRadius = data.starSize switch {
                "Giant" => 4, "Supergiant" => 5, _ => 3.25f
            };
            sun.transform.localScale = Vector3.one * (2 * sunRadius);
            planets = new Orbit[data.planets.Length];
            float r = 0;
            for (int i = 0; i < planets.Length; ++i)
            {
                var p = data.planets[i];
                // Scaling the whole system uniformly would zoom the camera out
                // by the same amount. Give the inner tracks more room instead.
                r = Mathf.Max(r + 6.75f, 2 + 19 * Mathf.Pow(p.radius / 512f, .56f));
                planets[i] = new Orbit(root, p, r, lines);
            }
            extent = Mathf.Max(r + 7, 30);
        }

        public void Place(double time, float zoom, Vector2 ship)
        {
            // Soften the system-scale tracks as the moon tracks come into view.
            foreach (var line in lines) line.SetFloat("_Visibility", Mathf.Lerp(.82f, .075f, zoom * zoom));
            foreach (var orbit in planets) orbit.Place(time, zoom, ship);
        }

        public void Background(Vector2 center)
        {
            backdrop.position = new Vector3(center.x, center.y, 200);
            sky.SetVector("_Travel", center * 5);
        }

        public void Dispose()
        {
            root.gameObject.SetActive(false);
            Object.Destroy(root.gameObject);
            Object.Destroy(sky);
            foreach (var line in lines) Object.Destroy(line);
        }
    }
}
