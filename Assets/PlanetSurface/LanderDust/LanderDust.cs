using System;
using System.Collections.Generic;
using UQM.SolarSystem;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using Random = Unity.Mathematics.Random;
using static UQM.PlanetSurface.DustProfiles;

namespace UQM.PlanetSurface
{
    // Remake-only ground effect. The lander stays at the camera's focus,
    // so track the ground passing underneath it as the pilot turns or brakes.
    internal sealed class LanderDust : IDisposable
    {
        struct Particle
        {
            public Vector2 origin, drift;
            public float age, life, radius, phase, power;
            public bool cloud;
        }

        // Reserve 64 pairs of puffs with two loose grains per puff, enough
        // for the longest trail at full speed with the upgraded drive.
        const int Capacity = 64 * 2 * 3;
        const float Turn = 2 * Mathf.PI;
        readonly Profile profile;
        readonly Color powder, flecks;
        readonly float lifetime, drag;
        readonly Mesh mesh;
        readonly Material material;
        readonly List<Particle> particles = new(Capacity);
        readonly List<Vector3> vertices = new(Capacity * 4);
        readonly List<Vector4> shapes = new(Capacity * 4);
        readonly List<Color> colors = new(Capacity * 4);
        readonly List<int> indices = new(Capacity * 6);
        Random random;
        Vector2? previous;
        float untilNext;

        internal LanderDust(Transform root, Vector2 center, World world, Profile profile, Shader shader)
        {
            this.profile = profile;
            powder = profile.powder.linear;
            flecks = profile.flecks.linear;
            lifetime = profile.lifetime * Mathf.Lerp(1.12f, .82f, world.surface.gravity / 170f);
            drag = world.surface.atmosphere / (world.surface.atmosphere + 200f);
            random = Random.CreateFromIndex(world.seed % uint.MaxValue);

            mesh = new Mesh { name = "Lander dust" };
            mesh.MarkDynamic();
            material = new Material(shader);
            var trail = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
            trail.transform.SetParent(root, false);
            // Between the lander shadow and the hazards, beneath every contact.
            trail.transform.position = new Vector3(center.x, center.y, 40);
            trail.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = trail.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.sharedMaterial = material;
        }

        public void Dispose()
        {
            Object.Destroy(mesh);
            Object.Destroy(material);
        }

        internal void Draw(Vector2 position, bool landed, bool reporting, float dt)
        {
            if (!landed)
            {
                if (!previous.HasValue) return;
                previous = null;
                untilNext = 0;
                particles.Clear();
                if (mesh.vertexCount != 0) mesh.Clear();
                return;
            }

            // Map Y points south. Use the short crossing at the longitude seam.
            Vector2 step = Expedition.Delta(previous ?? position, position);
            previous = position;
            if (particles.Count == 0 && step.sqrMagnitude == 0) return;
            step.y = -step.y;
            int live = 0;
            for (int i = 0; i < particles.Count; i++)
            {
                var p = particles[i];
                if (p.age + dt >= p.life) continue;
                p.age += dt;
                p.origin -= step;
                particles[live++] = p;
            }
            particles.RemoveRange(live, particles.Count - live);

            // Space emissions by actual travel, even while coasting, reversing
            // or pushing against a pole. Age each by its part of this frame.
            float distance = step.magnitude;
            if (!reporting && dt > 0 && distance > 0)
            {
                Vector2 forward = step / distance;
                Vector2 side = Vector2.Perpendicular(forward);
                float speed = distance / (dt * Expedition.Speed);
                float spacing = Mathf.Max(.35f, profile.spacing);
                while (untilNext < distance)
                {
                    float behind = distance - untilNext;
                    float age = dt * behind / distance;
                    Emit(-forward * behind, forward, side, speed, age);
                    Emit(-forward * behind, forward, -side, speed, age);
                    untilNext += spacing;
                }
                untilNext -= distance;
            }
            Paint();
        }

        void Emit(Vector2 point, Vector2 forward, Vector2 side, float speed, float age)
        {
            float power = Mathf.Sqrt(Mathf.Clamp01(speed));
            float kick = Mathf.Lerp(.5f, 1.18f, speed / 1.75f);
            Vector2 origin = point - forward * random.NextFloat(.83f, 1.35f) + side * random.NextFloat(.52f, 1.07f);
            for (int i = 0; i < 3; i++)
            {
                bool cloud = i == 0;
                float life = lifetime * (cloud ? random.NextFloat(.78f, 1.14f) : random.NextFloat(.44f, .87f));
                if (age >= life) continue;
                float spread = profile.spread * (cloud ? random.NextFloat(.36f, 1.2f) : random.NextFloat(.65f, 2.2f));
                float back = cloud ? random.NextFloat(.4f, 1.8f) : random.NextFloat(-.65f, 2.9f);
                particles.Add(new Particle {
                    origin = origin, drift = (side * spread - forward * back) * (kick * (1 - .32f * drag)),
                    age = age, life = life, power = power, cloud = cloud, phase = random.NextFloat(),
                    radius = cloud ? profile.radius * random.NextFloat(.73f, 1.22f) : random.NextFloat(.10f, .21f)
                });
            }
        }

        void Paint()
        {
            if (mesh.vertexCount != 0) mesh.Clear();
            if (particles.Count == 0) return;
            foreach (var p in particles)
            {
                float t = p.age / p.life;
                float arc = 4 * t * (1 - t);
                Vector2 point = p.origin + p.drift * (t + .2f * drag * arc);
                float roll = profile.curl * arc * Mathf.Sin((p.phase + t) * Turn);
                if (p.cloud)
                {
                    point += Vector2.Perpendicular(p.drift) * (.23f * roll);
                    float radius = p.radius * (.25f + t * (2 - t)) * (.65f + .35f * p.power);
                    var color = powder;
                    color.a *= p.power * (1 - t) * (1 - t * .45f);
                    Quad(point, radius, radius, 0, color, -1 - p.phase, t);
                }
                else GrainAt(p, point, t, arc, roll);
            }
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, shapes);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices, 0);
            vertices.Clear();
            shapes.Clear();
            colors.Clear();
            indices.Clear();
        }

        void GrainAt(Particle p, Vector2 point, float t, float arc, float roll)
        {
            var color = flecks;
            float angle = p.phase * Turn + t * (p.phase - .5f) * 12;
            float size = p.radius;
            float aspect = 1;
            float lift = arc * (.18f + .35f * p.phase);
            switch (profile.grain)
            {
                case Grain.Grit:
                    color = Color.Lerp(powder, flecks, p.phase);
                    break;
                case Grain.Metal:
                    aspect = .32f + .6f * Mathf.Abs(Mathf.Cos(angle));
                    break;
                case Grain.Prism:
                    color *= Color.HSVToRGB(Mathf.Repeat(p.phase + .55f * t, 1), .76f, 1).linear;
                    goto case Grain.Crystal;
                case Grain.Crystal:
                    size *= 1 + .5f * Mathf.Sin(angle + 11 * t);
                    break;
                case Grain.Ember:
                    color = Color.Lerp(flecks * 2, powder, t * t);
                    lift *= 1.8f;
                    aspect = .46f;
                    angle = Mathf.Atan2(p.drift.y, p.drift.x);
                    break;
                case Grain.Spray:
                    lift *= 1.6f;
                    if (t > .72f) size *= 1 + 6 * (t - .72f);
                    break;
                case Grain.Spore:
                    point += Vector2.Perpendicular(p.drift) * (.26f * roll);
                    lift = t * .7f;
                    break;
                case Grain.Filings:
                    point += Vector2.Perpendicular(p.drift) * (.4f * arc);
                    angle = Mathf.Atan2(p.drift.y, p.drift.x) + 1.2f - 2.4f * t;
                    aspect = .28f;
                    size *= 1.8f;
                    break;
            }
            color.a = p.power * flecks.a * (1 - t * t);
            point += new Vector2(-.5f, 1) * lift;
            Quad(point, size, size * aspect, angle, color, (int)profile.grain, t);
        }

        // One dynamic mesh for both the billows and all the loose grains.
        void Quad(Vector2 point, float width, float height, float angle, Color color, float shape, float age)
        {
            Vector2 axis = new(Mathf.Cos(angle), Mathf.Sin(angle));
            Vector2 x = axis * width, y = Vector2.Perpendicular(axis) * height;
            int n = vertices.Count;
            void Corner(float u, float v)
            {
                vertices.Add(point + x * u + y * v);
                shapes.Add(new Vector4(u, v, shape, age));
                colors.Add(color);
            }
            Corner(-1, -1);
            Corner(1, -1);
            Corner(1, 1);
            Corner(-1, 1);
            indices.Add(n); indices.Add(n+1); indices.Add(n+2);
            indices.Add(n); indices.Add(n+2); indices.Add(n+3);
        }
    }
}
