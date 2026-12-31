using System;
using System.Collections.Generic;
using UQM.AnimatedImages;
using UQM.SolarSystem;
using UnityEngine;
using Object = UnityEngine.Object;
using static UQM.PlanetSurface.Expedition;

namespace UQM.PlanetSurface
{
    // One surface unit is one UQM scan pixel. The chart is a separate UI
    // instrument, so the flight camera can track the actual rotating globe.
    public sealed class SurfaceView : IDisposable
    {
        public const float ChartScale = 4.2f, ChartY = -210, Rail = 360;
        public static readonly Color[] Beam = {
            new Color32(255, 156, 83, 255), new Color32(112, 222, 255, 255), new Color32(129, 246, 139, 255)
        };
        static readonly Vector2 GlobeCenter = new(62, -44);
        readonly Survey survey;
        readonly Expedition trip;
        readonly Transform root, globe, ground, sky, lander, shadow, blast;
        readonly Renderer globeRenderer;
        readonly MaterialPropertyBlock globePaint = new();
        readonly Quaternion orbitTilt;
        readonly Vector4 spin;
        float orbitPhase;
        LanderUpgrade fitted;
        readonly LanderExhaust exhaust;
        readonly LanderDust dust;
        readonly Material terrain, stars, effects, animalHit;
        public Vector3 LanderPosition => lander.position;
        internal LanderShield Shield { get; }
        public Material Radar { get; }
        readonly Camera camera;
        readonly List<SurfaceSiteView> objects = new();
        readonly List<Transform> bolts = new();
        readonly SpritePool flames, fissures;
        readonly SurfaceLightning lightning;
        float scale, reportOffset;

        Transform Quad(string name, Material mat)
        {
            var obj = GameObject.CreatePrimitive(PrimitiveType.Quad);
            obj.name = name;
            Object.Destroy(obj.GetComponent<Collider>());
            obj.transform.SetParent(root, false);
            obj.GetComponent<Renderer>().sharedMaterial = mat;
            return obj.transform;
        }

        public SurfaceView(Transform root, Camera camera, Survey survey, Material drive, SurfaceImages images,
            LanderShield shieldPrefab, DustProfiles dustProfiles)
        {
            this.root = root;
            this.camera = camera;
            this.survey = survey;
            trip = survey.Trip;
            var w = survey.World;
            stars = new Material(Resources.Load<Shader>("DeepSpace"));
            sky = Quad("Star field", stars);
            globe = CelestialArt.CreatePlanet(root, w.typeId, (int)w.seed, w.shielded, w.name).transform;
            globe.name = "Orbital globe";
            globe.position = new Vector3(GlobeCenter.x, GlobeCenter.y, 105);
            globe.localScale = Vector3.one * (w.name == "Saturn" ? 51 : 74);
            orbitTilt = globe.rotation;
            globeRenderer = globe.Find("Globe").GetComponentInChildren<Renderer>();
            globeRenderer.GetPropertyBlock(globePaint);
            spin = globePaint.GetVector("_Spin");
            orbitPhase = spin.y;

            terrain = new Material(Resources.Load<Shader>("SurfaceMap"));
            terrain.mainTexture = Resources.Load<Texture2D>("Celestial/Globes");
            terrain.SetFloat("_Seed", w.seed & 255);
            terrain.SetFloat("_Cell", w.name == "Earth" && w.typeId == 42 ? 59 : w.typeId);
            terrain.SetFloat("_Shield", w.shielded ? 1 : 0);
            terrain.SetFloat("_Scan", -1);
            terrain.SetFloat("_Scale", 1);
            Radar = new Material(terrain) { renderQueue = 3000 };
            Radar.SetInt("_ZTest",(int)UnityEngine.Rendering.CompareFunction.Always);
            Radar.SetInt("_ZWrite",0);
            terrain.SetFloat("_Scale", 3);
            terrain.SetFloat("_Expand", 1);
            ground = Quad("Surface terrain", terrain);
            ground.localScale = new Vector3(Width * 3, Height * 3, 1);

            lander = SurfaceModels.Lander(root).transform;
            Equip();
            exhaust = new LanderExhaust(lander, drive);
            dust = dustProfiles.Create(root, GlobeCenter, w);
            Shield = Object.Instantiate(shieldPrefab, lander, false);
            Shield.Hide();
            trip.Completed += Shield.Hide;
            effects = new Material(Resources.Load<Shader>("SurfaceEffects"));
            effects.mainTexture = Resources.Load<Texture2D>("Explosion");
            shadow = Quad("Lander shadow", effects);
            blast = Quad("Lander explosion", effects);
            var block = new MaterialPropertyBlock();
            block.SetFloat("_Blast", 1);
            blast.GetComponent<Renderer>().SetPropertyBlock(block);
            foreach (var site in trip.Sites) objects.Add(new SurfaceSiteView(root, site, images, trip));
            animalHit = new Material(Resources.Load<Shader>("AnimalHit"));
            trip.AnimalHit += Flinch;
            flames = new SpritePool(images.Hazard(Cue.Lava), root);
            fissures = new SpritePool(images.Hazard(Cue.Quake), root);
            lightning = new SurfaceLightning(images.Hazard(Cue.Lightning), root);
        }

        void Equip()
        {
            if (fitted == trip.Ship.EffectiveUpgrades) return;
            fitted = trip.Ship.EffectiveUpgrades;
            SurfaceModels.Equip(lander,fitted);
        }

        void Approach(float flight)
        {
            // The Blender globe faces the camera at U=.75. Stop its spin and
            // turn the chosen longitude and latitude under the approaching craft.
            // Returning uses the lander's current location, even across the seam.
            float align = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.03f,.62f,flight));
            if (flight == 0) orbitPhase = Mathf.Repeat(orbitPhase + spin.x * Time.deltaTime,1);
            float phase = spin.y + trip.DisplayLander.x / Width - .75f;
            float turn = Mathf.DeltaAngle(orbitPhase * 360,phase * 360) / 360;
            globePaint.SetVector("_Spin",new Vector4(0,orbitPhase + turn * align));
            globeRenderer.SetPropertyBlock(globePaint);
            float latitude = 90 - trip.DisplayLander.y * 180 / Height;
            globe.rotation = Quaternion.Slerp(orbitTilt,Quaternion.Euler(-latitude,0,0),align);

            // As the limb leaves the view, resolve the matching atlas tile
            // into local relief. Rebase the surface beneath the camera so the
            // crew can circle the world continuously.
            float detail = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.65f,.91f,flight));
            globe.gameObject.SetActive(detail < 1);
            ground.gameObject.SetActive(detail > 0);
            ground.position = new Vector3(GlobeCenter.x + Width * .5f - trip.DisplayLander.x,
                GlobeCenter.y - Height * .5f + trip.DisplayLander.y,60);
            terrain.SetFloat("_Opacity",detail);
            Radar.SetFloat("_Scan",survey.Scanning ? survey.Progress : -1);
            if (survey.Scanning) Radar.SetColor("_Beam",Beam[survey.Channel]);
        }

        // Reference pixels per world unit. The offset keeps the tracked point in
        // the middle of the unobstructed view even on ultrawide displays.
        public void Draw(float flight, bool moving, float explosion, bool ascending, bool reporting)
        {
            float canvasScale = Mathf.Min(Screen.width / 1440f, Screen.height / 810f);
            float zoom = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.06f, .96f, flight));
            scale = ChartScale * Mathf.Pow(27 / ChartScale, zoom);
            Equip();
            Approach(flight);
            var start = GlobeCenter - Vector2.up * (198 / ChartScale);
            var focus = Vector2.Lerp(start,GlobeCenter,Mathf.SmoothStep(0,1,flight * 1.8f));
            // Frame the ship and the discovery together above the terminal,
            // regardless of which side of the installation the ship reached.
            float lift = 0;
            if (reporting && trip.Pickup != null)
            {
                float dy = -Delta(trip.Position,trip.Pickup.Position).y * scale;
                float halfHeight = (trip.Pickup.Moonbase ? Site.BaseHalfHeight : 2) * scale;
                float top = Mathf.Max(47, dy + halfHeight);
                float bottom = Mathf.Min(-47, dy - halfHeight);
                lift = 190 - (top + bottom) * .5f;
            }
            reportOffset = Mathf.MoveTowards(reportOffset, lift, 620 * Time.deltaTime);
            focus.y -= reportOffset / scale;
            camera.orthographicSize = Screen.height / (2 * canvasScale * scale);
            camera.transform.position = new Vector3(focus.x + Rail / (2 * scale), focus.y, -300);
            sky.position = new Vector3(focus.x, focus.y, 200);
            stars.SetVector("_Travel", (focus-start)*2);

            bool flying = flight > 0 && !trip.Lost;
            dust?.Draw(trip.DisplayLander, trip.Active && flight >= 1, reporting, GameplayTime.Delta);
            lander.gameObject.SetActive(flying);
            shadow.gameObject.SetActive(flying && flight > .79f);
            blast.gameObject.SetActive(explosion >= 0 && explosion < 1);
            if (blast.gameObject.activeSelf)
            {
                blast.position = new Vector3(GlobeCenter.x, GlobeCenter.y, -55);
                blast.localScale = Vector3.one * 10;
                effects.SetFloat("_Frame", Mathf.Floor(explosion*9));
            }
            if (flying)
            {
                // Arc away from the limb, then track the landing site. The same
                // path in reverse departs from the current surface position.
                float t = Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.86f,flight));
                var departure = new Vector2(-33,-23);
                var pos = GlobeCenter + departure * (1-t);
                pos.y += 10 * Mathf.Sin(t*Mathf.PI);
                float yaw = Mathf.Atan2(-departure.x,-departure.y + 10*Mathf.PI*Mathf.Cos(t*Mathf.PI))*Mathf.Rad2Deg;
                if (ascending) yaw += 180;
                var bearing = Quaternion.Euler(0,0,-Mathf.LerpAngle(yaw,trip.DisplayHeading,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.68f,1,flight))));
                var roll = Quaternion.AngleAxis(trip.DisplayBank * zoom, Vector3.up);
                lander.SetPositionAndRotation(new Vector3(pos.x,pos.y,-55), bearing * roll);
                float size = Mathf.Lerp(62,93,t) * Mathf.Min(1,flight*6);
                lander.localScale = Vector3.one * (size/scale);
                exhaust.SetThrust(flight < .96f ? Vector2.up : moving ? trip.Throttle : Vector2.zero, Time.deltaTime);
                shadow.position = new Vector3(GlobeCenter.x + .35f, GlobeCenter.y - .5f, 43);
                shadow.localScale = new Vector3(3.8f,3.2f,1) * Mathf.InverseLerp(.79f,1,flight);
            }
            DrawObjects(Mathf.SmoothStep(0,1,Mathf.InverseLerp(.78f,.97f,flight)), reporting);
        }

        Vector3 NearLander(Vector2 point, float z)
        {
            var delta = Delta(trip.DisplayLander, point);
            return new Vector3(GlobeCenter.x + delta.x, GlobeCenter.y - delta.y, z);
        }

        // Orthographic projection in the centered HUD's reference pixels.
        internal Vector2 TerrainPoint(Vector2 point) =>
            (Vector2)(NearLander(point, 0) - camera.transform.position) * scale;

        void Flinch(Site site, Vector2 direction, float offset) =>
            objects[trip.Sites.IndexOf(site)].Hit(new Vector2(direction.x, -direction.y), offset, animalHit);

        void DrawObjects(float fade, bool reporting)
        {
            for (int i = 0; i < objects.Count; i++)
            {
                var site = trip.Sites[i];
                objects[i].Draw(NearLander(trip.DisplayPosition(site), site.Kind == 2 ? 12 : 24),
                    fade, reporting && site == trip.Pickup, effects);
            }
            for (int i = 0; i < trip.Bolts.Count; i++)
            {
                if (i == bolts.Count) bolts.Add(SurfaceModels.Shot(root).transform);
                var bolt = trip.Bolts[i];
                bolts[i].gameObject.SetActive(true);
                bolts[i].position = NearLander(bolt.Position,-25);
                bolts[i].localScale = Vector3.one * 2.5f;
                bolts[i].up = new Vector3(bolt.Velocity.x,-bolt.Velocity.y,0);
            }
            for (int i = trip.Bolts.Count; i < bolts.Count; ++i) bolts[i].gameObject.SetActive(false);
            DrawHazards();
        }

        void DrawHazards()
        {
            foreach (var h in trip.Hazards)
            {
                if (h.Kind == Cue.Lightning)
                {
                    // A direct hit tracks the displayed hull between simulation ticks.
                    lightning.Strike(h, NearLander(h.targeted ? trip.DisplayLander : h.Position, -68), camera);
                }
                else if (h.Kind == Cue.Quake)
                {
                    // Each new split is already animated in the mesh. Scaling
                    // the sprite here would drag the existing cracks over the map.
                    var fault = fissures.Show(h.AgeSeconds, (1-h.Progress)*7);
                    fault.SetPositionAndRotation(NearLander(h.Position, 35), Quaternion.Euler(0, 0, -h.heading));
                    fault.localScale = new Vector3((int)h.heading % 2 == 0 ? 6 : -6, 6, 1);
                }
                else
                {
                    // Neighbouring vents can have the same age and heading.
                    // Offset the loop by location so each plume flickers independently.
                    float variation = Mathf.Sin(h.Position.x*13.7f + h.Position.y*5.3f);
                    float sway = Mathf.Sin(h.heading*Mathf.Deg2Rad);
                    float size = 1.8f + 2.4f*Mathf.Sin(h.Progress*Mathf.PI);
                    float height = size*(1+.18f*variation);
                    float width = size*(.89f-.11f*variation);
                    var tilt = Quaternion.Euler(0, 0, 10*sway+4*variation);
                    var flame = flames.Show(h.AgeSeconds + (1+variation)*.16, (1-h.Progress)*4);
                    flame.SetPositionAndRotation(NearLander(h.Position, 32) + tilt*Vector3.up*(height*.23f), tilt);
                    flame.localScale = new Vector3(sway < 0 ? -width : width, height, 1);
                }
            }
            flames.EndFrame();
            fissures.EndFrame();
            lightning.EndFrame();
        }

        public void Dispose()
        {
            trip.Completed -= Shield.Hide;
            trip.AnimalHit -= Flinch;
            dust?.Dispose();
            lightning.Dispose();
            Object.Destroy(stars);
            Object.Destroy(terrain);
            Object.Destroy(Radar);
            Object.Destroy(effects);
            Object.Destroy(animalHit);
        }
    }
}
