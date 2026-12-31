using UnityEngine;

namespace UQM.PlanetSurface
{
    // One reusable pulse per hull. UQM draws the shield mask for five lander ticks.
    [DisallowMultipleComponent]
    public sealed class LanderShield : MonoBehaviour
    {
        [SerializeField] MeshRenderer shell;
        [SerializeField, Min(.01f)] float duration = 5f / Expedition.Rate;

        MaterialPropertyBlock pulse;
        float elapsed;
        int hitFrame;

        internal void Flash()
        {
            gameObject.SetActive(true);
            hitFrame = Time.frameCount;
            elapsed = 0;
            Draw();
        }

        internal void Hide() => gameObject.SetActive(false);

        void Update()
        {
            // Never charge the frame that produced the hit against the new pulse.
            if (Time.frameCount == hitFrame || PauseMenu.Blocked) return;
            elapsed += GameplayTime.Delta;
            if (elapsed >= duration) Hide();
            else Draw();
        }

        void Draw()
        {
            pulse ??= new MaterialPropertyBlock();
            pulse.SetFloat("_Progress", elapsed / duration);
            shell.SetPropertyBlock(pulse);
        }
    }
}
