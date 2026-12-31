using System;
using System.Collections.Generic;
using UQM.SolarSystem;
using UQM.Campaign;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UQM.Hyperspace
{
    // Keep only the local patch of the chart in 3D. The map and the
    // travelling view share all coordinates, including the temporary gate.
    sealed class HyperView : IDisposable
    {
        readonly Transform root, background, portal;
        readonly bool quasi;
        readonly Material clouds, vortex;
        Material starPortal;
        readonly FleetContactView fleetContact;
        readonly PlanetHalo target, trader;
        readonly Dictionary<HyperEncounters.Group,FleetContactView> contacts = new();
        readonly List<HyperEncounters.Group> stale = new();
        readonly Dictionary<int, Transform> bodies = new();
        public IEnumerable<int> Visible => bodies.Keys;

        public HyperView(Transform root, FleetContactView fleetContact, bool quasi)
        {
            this.root = root;
            this.fleetContact = fleetContact;
            this.quasi = quasi;
            clouds = new Material(Resources.Load<Shader>("HyperClouds"));
            vortex = new Material(Resources.Load<Shader>(quasi ? "QuasiEddy" : "QuasiPortal"));
            if (quasi)
            {
                clouds.EnableKeyword("QUASISPACE");
                portal = Eddy(QuasiSpace.Gate);
            }
            else
            {
                trader = new PlanetHalo(root, trader:true);
                portal = Plane("QuasiSpace portal", vortex);
                portal.position = (Vector2)StarCatalog.Portal;
            }
            background = Plane(quasi ? "QuasiSpace" : "HyperSpace", clouds);
            portal.gameObject.SetActive(false);
            target = new PlanetHalo(root);
        }

        Transform Plane(string name, Material material)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = name;
            Object.Destroy(quad.GetComponent<Collider>());
            quad.transform.SetParent(root, false);
            quad.GetComponent<Renderer>().sharedMaterial = material;
            return quad.transform;
        }

        // Diameter of the visible body, excluding its glow.
        public static float Size(int id) => id switch {
            HyperFlight.Gate => 32,
            QuasiSpace.Gate => 46,
            QuasiSpace.Home => 108,
            _ when QuasiSpace.Contains(id) => 34,
            _ => StarCatalog.Find(id).starSize switch { "Giant" => 22, "Supergiant" => 28, _ => 15 }
        };

        Transform CreateBody(int id)
        {
            if (quasi) return Eddy(id);
            var star = StarCatalog.Find(id);
            var sun = CelestialArt.CreateSun(root, star.starColor).transform;
            sun.name = star.name;
            sun.position = StarCatalog.Position(star);
            sun.localScale = Vector3.one * Size(id);
            return sun;
        }

        Transform Eddy(int id)
        {
            var eddy = Plane(QuasiSpace.Name(id), vortex);
            eddy.position = HyperFlight.Target(id);
            eddy.localScale = Vector3.one * (1.5f * Size(id));
            var paint = new MaterialPropertyBlock();
            paint.SetFloat("_Kind", id == QuasiSpace.Home ? 2 : id == QuasiSpace.Gate ? 1 : 0);
            paint.SetFloat("_Phase", (id - QuasiSpace.First) * 2.4f);
            eddy.GetComponent<Renderer>().SetPropertyBlock(paint);

            // nav/quasispace-005 shows a blue-violet planet and a grey moon
            // in a pocket of TrueSpace. Reuse the rotating Blender globes.
            if (id == QuasiSpace.Home)
            {
                const int hydrocarbon = 44, selenic = 27;
                var world = CelestialArt.CreatePlanet(eddy, hydrocarbon, 6134).transform;
                world.localScale = Vector3.one * .29f;
                var moon = CelestialArt.CreatePlanet(eddy, selenic, 5900).transform;
                moon.localScale = Vector3.one * .085f;
                moon.localPosition = new Vector3(.09f, .194f, 0);
            }
            return eddy;
        }

        public int Pick(Vector2 point)
        {
            float best = float.PositiveInfinity;
            int hit = HyperFlight.Manual;
            foreach (int id in Visible)
            {
                float distance = Vector2.Distance(HyperFlight.Target(id), point);
                if (distance > Size(id) * .55f + 4 || distance >= best) continue;
                hit = id;
                best = distance;
            }
            return hit;
        }

        // The departing scene is frozen during the crossing. A spawner
        // opens its own vortex right under the ship, even near the gate.
        public Transform Crossing(int id, bool spawned, Vector2 ship)
        {
            target.Show(default, 0, 0);
            clouds.SetVector("_Course", Vector4.zero);
            if (!quasi && id != HyperFlight.Gate)
            {
                // Open a passage between the flagship and the chart star.
                // The globe stays at its normal scale behind the opening.
                var star = StarCatalog.Find(id);
                starPortal = new Material(Resources.Load<Shader>("StarPortal"));
                starPortal.SetColor("_Tint", StarChart.SpectralColor(star));
                var entry = Plane(star.name + " passage", starPortal);
                entry.position = new Vector3(star.x, star.y, -20);
                entry.localScale = Vector3.zero;
                return entry;
            }
            if (spawned || !bodies.TryGetValue(id, out var opening))
            {
                if (id == HyperFlight.Gate)
                {
                    opening = Plane("Portal spawner", vortex);
                    opening.position = spawned ? ship : HyperFlight.Target(id);
                    opening.localScale = Vector3.zero;
                }
                else opening = CreateBody(id);
            }
            // Only the portal we're entering needs the finer close-up texture.
            var renderer = opening.GetComponent<Renderer>();
            var paint = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(paint);
            paint.SetFloat("_Entry", 1);
            renderer.SetPropertyBlock(paint);
            return opening;
        }

        public HyperEncounters.Group PickFleet(Vector2 point, Camera camera, Vector2 screen)
        {
            HyperEncounters.Group hit = null;
            float best = 21 * 21;
            foreach (var pair in contacts)
            {
                if (!pair.Value.gameObject.activeSelf) continue;
                var group = pair.Key;
                if (group.Trader && trader.ContainsRing(camera, screen)) return group;
                float distance = (point - group.Position).sqrMagnitude;
                if (distance >= best) continue;
                best = distance;
                hit = group;
            }
            return hit;
        }

        public void Fleets(PlayerProfile profile)
        {
            if (quasi) return;
            var groups = profile.Encounters.Groups;
            var merchant = profile.Encounters.Trader;
            if (merchant != null && merchant.Reform <= 0) trader.Show(merchant.Position,fleetContact.HyperDiameter,.8f);
            else trader.Show(default, 0, 0);
            stale.Clear();
            foreach (var g in contacts.Keys)
                if (!groups.Contains(g)) stale.Add(g);
            foreach (var g in stale)
            {
                contacts[g].Retire();
                contacts.Remove(g);
            }

            foreach (var group in groups)
            {
                if (!contacts.TryGetValue(group, out var body))
                {
                    body = fleetContact.Spawn(root,group.Fleet,hyperspace:true,
                        known:group.Trader || group.Fleet.Known(profile));
                    contacts.Add(group,body);
                }
                body.PlaceInHyperSpace(group.Position,group.Heading,group.Reform <= 0);
            }
        }

        public void Place(Vector2 center, float half, float aspect, int course, bool open, float dt)
        {
            float width = half * aspect;
            background.position = new Vector3(center.x, center.y, 180);
            background.localScale = new Vector3(2 * width + 4, 2 * half + 4, 1);
            clouds.SetVector("_Origin", center);
            bool auto = course != HyperFlight.Manual;
            Vector2 delta = auto ? HyperFlight.Target(course) - center : default;
            clouds.SetVector("_Course", new Vector4(delta.normalized.x, delta.normalized.y, delta.magnitude, 0));
            // Keep the full homeworld glow on screen at the viewport edges.
            float margin = quasi ? .75f * Size(QuasiSpace.Home) : 60;
            bool Local(Vector2 p) => Mathf.Abs(center.x - p.x) < width + margin && Mathf.Abs(center.y - p.y) < half + margin;

            int first = quasi ? QuasiSpace.First : 0;
            int last = quasi ? QuasiSpace.Home : StarCatalog.All.Length - 1;
            for (int id = first; id <= last; ++id)
            {
                Vector2 p = HyperFlight.Target(id);
                if (!Local(p))
                {
                    if (bodies.Remove(id, out var old)) Object.Destroy(old.gameObject);
                    continue;
                }
                if (!bodies.ContainsKey(id)) bodies.Add(id, CreateBody(id));
            }

            int gate = quasi ? QuasiSpace.Gate : HyperFlight.Gate;
            if (open && Local(portal.position))
            {
                bodies[gate] = portal;
                if (!portal.gameObject.activeSelf)
                {
                    portal.localScale = Vector3.zero;
                    portal.gameObject.SetActive(true);
                }
                float diameter = quasi ? Size(gate) * 1.5f : 54;
                float scale = Mathf.MoveTowards(portal.localScale.x, diameter, dt > 0 ? dt * 144 : diameter);
                portal.localScale = Vector3.one * scale;
            }
            else if (bodies.Remove(gate)) portal.gameObject.SetActive(false);

            target.Show(center + delta, auto ? Size(course) * 1.65f : 0, auto ? 1 : 0);
        }

        public void Dispose()
        {
            target.Dispose();
            trader?.Dispose();
            Object.Destroy(clouds);
            Object.Destroy(vortex);
            Object.Destroy(starPortal);
        }
    }
}
