using System.Collections.Generic;
using UnityEngine;

namespace UQM.AnimatedImages
{
    // For effects whose age belongs to the simulation. A different effect may
    // occupy a slot next frame, so always sample the caller's absolute time.
    public sealed class SpritePool
    {
        readonly Transform parent;
        readonly SpriteTrack prefab;
        readonly List<(SpriteTrack track, SpriteRenderer renderer, Color tint)> instances = new();
        int used;

        public SpritePool(SpriteTrack prefab, Transform parent)
        {
            this.prefab = prefab;
            this.parent = parent;
        }

        public Transform Show(double seconds, float opacity = 1)
        {
            if (used == instances.Count)
            {
                var instance = Object.Instantiate(prefab, parent, false);
                instance.GetComponent<AnimatedImage>().Automatic = false;
                var sprite = instance.GetComponent<SpriteRenderer>();
                instances.Add((instance, sprite, sprite ? sprite.color : Color.white));
            }
            var (track, renderer, tint) = instances[used++];
            if (!track.gameObject.activeSelf) track.gameObject.SetActive(true);
            track.Seek(seconds);
            if (renderer)
            {
                // Always start from the prefab tint, even when the previous
                // occupant was halfway through a fade on its last frame.
                tint.a *= Mathf.Clamp01(opacity);
                renderer.color = tint;
            }
            return track.transform;
        }

        public void EndFrame()
        {
            for (int i = used; i < instances.Count && instances[i].track.gameObject.activeSelf; i++)
                instances[i].track.gameObject.SetActive(false);
            used = 0;
        }
    }
}
