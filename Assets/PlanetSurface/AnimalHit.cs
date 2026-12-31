using UnityEngine;

namespace UQM.PlanetSurface
{
    // The original white flash and six damage colors last seven lander ticks.
    // Run the recoil on the current pose, without restarting its animation.
    sealed class AnimalHit
    {
        const float Flash = 7f / Expedition.Rate;
        const float Settle = 4f / Expedition.Rate;
        readonly Material material;
        readonly MaterialPropertyBlock pulse = new();
        SpriteRenderer sprite;
        Material original;
        Vector2 direction;
        int lastFrame;
        float elapsed;

        internal AnimalHit(Material material) => this.material = material;

        internal float SampleScale
        {
            get
            {
                if (elapsed >= Flash + Settle) return 1;
                float t = Mathf.Clamp01((elapsed - Flash) / Settle);
                return 1 - .55f * (1 - t) * (1 - t) * Mathf.Cos(t * Mathf.PI * 1.6f);
            }
        }

        internal void Play(Vector2 direction, float offset)
        {
            this.direction = direction;
            // Map the entry point onto the visible part of the sprite.
            float along = -Mathf.Sqrt(Mathf.Max(0, 1 - offset * offset));
            pulse.SetVector("_Entry", new Vector2(along, offset) * .31f);
            lastFrame = Time.frameCount;
            elapsed = 0;
        }

        internal bool Advance()
        {
            if (elapsed >= Flash + Settle) return false;
            if (lastFrame != Time.frameCount)
            {
                lastFrame = Time.frameCount;
                elapsed += GameplayTime.Delta;
            }
            if (elapsed < Flash) return true;
            if (sprite) Restore();
            return false;
        }

        internal void Stop()
        {
            elapsed = Flash + Settle;
            if (sprite) Restore();
        }

        void Restore()
        {
            sprite.SetPropertyBlock(null);
            sprite.sharedMaterial = original;
            sprite = null;
        }

        internal void Draw(Transform view, bool stunned)
        {
            if (!sprite)
            {
                sprite = view.GetComponent<SpriteRenderer>();
                original = sprite.sharedMaterial;
                sprite.sharedMaterial = material;
                var frame = sprite.sprite;
                pulse.SetVector("_Tile", new Vector2(frame.rect.width / frame.texture.width,
                    frame.rect.height / frame.texture.height));
            }
            // A moving animal can turn during the flash. Keep the impulse
            // aligned with the incoming bolt in world space.
            Vector3 local = view.InverseTransformDirection(direction);
            pulse.SetVector("_Hit", new Vector4(local.x, local.y, elapsed / Flash, stunned ? 1 : 0));
            sprite.SetPropertyBlock(pulse);
        }
    }
}
