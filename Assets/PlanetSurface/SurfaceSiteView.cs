using UQM.AnimatedImages;
using UnityEngine;

namespace UQM.PlanetSurface
{
    // One contact follows a site across sorties. A collected item, a sample
    // and an inert landmark have different lifetimes and presentation.
    sealed class SurfaceSiteView
    {
        readonly Transform parent;
        readonly Site site;
        readonly SurfaceImages images;
        readonly SpriteTrack contact;
        readonly float mineralOffset;
        SpriteTrack current, instance;
        Transform view;
        AnimalHit hit;

        public SurfaceSiteView(Transform parent, Site site, SurfaceImages images, Expedition trip)
        {
            this.parent = parent;
            this.site = site;
            this.images = images;
            contact = images.Contact(site);
            // Some coordinates hold a pair of deposits. Keep both silhouettes
            // visible inside the shared pickup radius without moving either site.
            if (site.Kind == 0)
                foreach (var other in trip.Sites)
                    if (other.Kind == 0 && other != site && other.Position == site.Position)
                        mineralOffset += site.Index < other.Index ? -1f : 1f;
        }

        public void Hit(Vector2 direction, float offset, Material material)
        {
            hit ??= new AnimalHit(material);
            hit.Play(direction, offset);
        }

        public void Draw(Vector3 position, float fade, bool readingReport, Material effects)
        {
            // Even a point-blank pickup gets a flinch. Only the image waits
            // for the flash to finish, never the sample or its collection.
            bool flinching = hit?.Advance() == true;
            bool depleted = site.Collected && !readingReport;
            if (fade <= 0 || (depleted && !site.Moonbase && !site.Landmark && !flinching))
            {
                hit?.Stop();
                if (view && view.gameObject.activeSelf) view.gameObject.SetActive(false);
                return;
            }

            bool sample = site.Kind == 2 && !site.Bulldozer && site.HP == 0 && !flinching;
            var next = site.Wrecked ? images.Wreck : sample ? images.Sample :
                site.Moonbase && depleted ? images.ExploredBase : contact;
            if (current != next || !view.gameObject.activeSelf)
            {
                if (current != next) Replace(next, effects);
                if (!view.gameObject.activeSelf) view.gameObject.SetActive(true);
                if (site.Kind == 0)
                {
                    // Adjacent deposits often share a mineral. Start seven poses
                    // apart on the 16-frame loop without consuming gameplay RNG.
                    var clip = instance.Sequence;
                    instance.Seek((site.Index * 7 % clip.Count) / (double)clip.FramesPerSecond);
                }
            }
            position.x += mineralOffset;
            view.position = position;
            if (site.Velocity.sqrMagnitude > .001f && !sample && !site.Wrecked)
            {
                float yaw = Mathf.Atan2(-site.Velocity.x, -site.Velocity.y) * Mathf.Rad2Deg;
                view.rotation = Quaternion.RotateTowards(view.rotation, Quaternion.Euler(0,0,yaw), 360 * Time.deltaTime);
            }
            float size = site.Kind switch
            {
                0 => 1.65f + Mathf.Sqrt(site.Amount) * .31f,
                1 => site.Moonbase ? Site.BaseWidth : 4,
                _ => sample ? 2 : site.Bulldozer ? 3.5f : 3
            };
            if (flinching) hit.Draw(view, site.HP == 0);
            if (sample && hit != null) size *= hit.SampleScale;
            view.localScale = Vector3.one * (size * fade);
        }

        void Replace(SpriteTrack next, Material effects)
        {
            // Only a live crawler becoming a wreck produces an explosion.
            // Loading a wreck uses the heading recorded at that impact.
            bool impact = view && site.Wrecked;
            if (impact) site.Wreck.Yaw = view.eulerAngles.z;
            if (view)
            {
                view.gameObject.SetActive(false);
                Object.Destroy(view.gameObject);
            }
            current = next;
            instance = Object.Instantiate(next, parent, false);
            view = instance.transform;
            view.name = next.name;
            if (site.Wrecked) view.rotation = Quaternion.Euler(0, 0, site.Wreck.Yaw);
            if (impact) RobotExplosion.Play(view, effects);
        }
    }
}
