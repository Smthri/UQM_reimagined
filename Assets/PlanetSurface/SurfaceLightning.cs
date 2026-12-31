using System;
using System.Collections.Generic;
using UQM.AnimatedImages;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using Random = Unity.Mathematics.Random;

namespace UQM.PlanetSurface
{
    // Blender supplies the last bend and the discharge on the ground. The
    // variable-length channels beyond it share one dynamic mesh for the storm.
    sealed class SurfaceLightning : IDisposable
    {
        readonly SpritePool contacts;
        readonly ImageSequence impact;
        const float Scale = 4;
        readonly float joinDistance;
        readonly Material plasma;
        readonly Mesh mesh;
        readonly List<Vector3> vertices = new();
        readonly List<Vector4> lines = new();
        readonly List<int> indices = new();

        internal SurfaceLightning(SpriteTrack prefab, Transform parent)
        {
            contacts = new SpritePool(prefab, parent);
            impact = prefab.Sequence;
            // The Blender leader starts at 36% of the sprite height above its pivot.
            joinDistance = .36f * impact[0].bounds.size.y * Scale;
            plasma = new Material(Resources.Load<Shader>("SurfaceLightning"));
            mesh = new Mesh { name = "Lightning channels", indexFormat = IndexFormat.UInt32 };
            mesh.MarkDynamic();
            var arcs = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
            arcs.transform.SetParent(parent, false);
            arcs.GetComponent<MeshFilter>().sharedMesh = mesh;
            arcs.GetComponent<MeshRenderer>().sharedMaterial = plasma;
        }

        public void Dispose()
        {
            Object.Destroy(mesh);
            Object.Destroy(plasma);
        }

        internal void Strike(Hazard h, Vector3 contact, Camera camera)
        {
            // A new bolt is already one tick old. Fit both strokes and the
            // afterglow to its saved lifetime (11 to 20 lander ticks).
            float t = Mathf.Max(0, h.age-1) / (float)Mathf.Max(1, h.duration-1);
            var flash = contacts.Show(t*impact.Count/impact.FramesPerSecond, (1-t)*5);
            var rotation = Quaternion.Euler(0, 0, -h.heading);
            flash.SetPositionAndRotation(contact, rotation);
            flash.localScale = Vector3.one*Scale;

            // Keep a dim channel between the two return strokes. Stop drawing
            // it once only scattered ions remain in the contact animation.
            if (t >= .8125f) return;
            float pulse = t < .375f ? 1 - Mathf.Abs(t-.10f)*3.7f : .84f * Mathf.InverseLerp(.8125f,.375f,t);
            Vector2 extent = new(camera.orthographicSize*camera.aspect, camera.orthographicSize);
            Vector2 offset = contact - camera.transform.position;
            if (Mathf.Abs(offset.x) > extent.x+3 || Mathf.Abs(offset.y) > extent.y+3) return;
            float reach = extent.magnitude + offset.magnitude + 1;

            // The saved heading is clockwise from north. Recreate the same
            // jagged path after pause, save/load, or moving to another pool slot.
            // This generator is independent of expedition rolls.
            uint seed = (uint)(h.duration*360 + Mathf.RoundToInt(h.heading));
            var rng = Random.CreateFromIndex(seed);
            Vector2 axis = rotation*Vector3.up;
            Vector2 side = rotation*Vector3.right;
            float distance = joinDistance;
            Vector2 a = (Vector2)contact + axis*distance;
            float drift = 0;
            while (distance < reach)
            {
                float length = rng.NextFloat(3.4f,6.7f);
                distance += length;
                drift = drift*.46f + rng.NextFloat(-.55f,.55f)*length;
                Vector2 b = (Vector2)contact + axis*distance + side*drift;
                Vector2 joint = a;
                int steps = rng.NextInt(5,10);
                int fork = rng.NextInt(2,steps);
                for (int k = 1; k <= steps; ++k)
                {
                    Vector2 p = Vector2.Lerp(a,b,(float)k/steps);
                    if (k < steps)
                    {
                        p += side*rng.NextFloat(-.63f,.63f) + axis*rng.NextFloat(-.35f,.35f);
                        p += side*(.105f*Mathf.Sin(3*k+h.age*2+distance));
                    }
                    Link(joint, p, pulse*rng.NextFloat(.75f,1.2f), ref rng);
                    if (k == fork && rng.NextFloat() < .87f)
                        Fork(p, axis, side, pulse, ref rng);
                    joint = p;
                }
                a = b;
            }
        }

        void Fork(Vector2 start, Vector2 axis, Vector2 side, float pulse, ref Random rng)
        {
            float sign = rng.NextBool() ? 1 : -1;
            int count = rng.NextInt(6,13);
            Vector2 step = side*(sign*rng.NextFloat(.28f,.53f)) - axis*rng.NextFloat(.18f,.5f);
            for (int i = 0; i < count; ++i)
            {
                var end = start + step + axis*rng.NextFloat(-.47f,.47f) + side*rng.NextFloat(-.4f,.4f);
                float energy = pulse*.63f*(1-(float)i/count);
                Link(start, end, energy, ref rng);
                if (i == 2)
                {
                    Vector2 twig = start;
                    for (int j = 0; j < 4; ++j)
                    {
                        var next = twig - axis*rng.NextFloat(.32f,.71f) + side*rng.NextFloat(-.42f,.31f);
                        Segment(twig, next, energy*(.65f-.14f*j));
                        twig = next;
                    }
                }
                start = end;
            }
        }

        void Link(Vector2 a, Vector2 b, float power, ref Random rng)
        {
            // Split each long step again on a smaller scale. Consume the
            // same two rolls even when the step shortens during a flicker.
            var mid = Vector2.Lerp(a,b,rng.NextFloat(.29f,.71f)) +
                      Vector2.Perpendicular(b-a)*rng.NextFloat(-.27f,.27f);
            if ((b-a).sqrMagnitude < .22f) Segment(a,b,power);
            else
            {
                Segment(a,mid,power);
                Segment(mid,b,power*.91f);
            }
        }

        // A padded quad per link. The shader rounds its ends and draws the
        // white core, blue sheath and halo in the same pass.
        void Segment(Vector2 a, Vector2 b, float power)
        {
            var delta = b-a;
            float length = delta.magnitude;
            if (length < .001f) return;
            Vector2 x = delta/length;
            Vector2 y = Vector2.Perpendicular(x);
            int n = vertices.Count;
            void Corner(float u, float v)
            {
                var point = a + x*u + y*v;
                vertices.Add(new Vector3(point.x,point.y,-67));
                lines.Add(new Vector4(u,v,length,power));
            }
            float pad = .65f*power + .06f;
            Corner(-pad,-pad);
            Corner(length+pad,-pad);
            Corner(length+pad,pad);
            Corner(-pad,pad);
            indices.Add(n); indices.Add(n+1); indices.Add(n+2);
            indices.Add(n); indices.Add(n+2); indices.Add(n+3);
        }

        internal void EndFrame()
        {
            contacts.EndFrame();
            if (mesh.vertexCount != 0) mesh.Clear();
            if (vertices.Count == 0) return;
            mesh.SetVertices(vertices);
            mesh.SetUVs(0,lines);
            mesh.SetTriangles(indices,0);
            vertices.Clear();
            lines.Clear();
            indices.Clear();
        }
    }
}
