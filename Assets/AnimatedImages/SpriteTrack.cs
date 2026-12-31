using UnityEngine;
using UnityEngine.UI;

namespace UQM.AnimatedImages
{
    // Both targets reference the original sprites. No per-frame material, mesh
    // or texture copies. Select exactly one output on the prefab.
    public sealed class SpriteTrack : ImageTrack
    {
        [Tooltip("Drop a .flipbook or a hand-authored Image Sequence here.")]
        [SerializeField] ImageSequence sequence;
        [SerializeField] SpriteRenderer world;
        [SerializeField] Image canvas;

        double elapsed;
        public int Frame { get; private set; } = -1;
        public ImageSequence Sequence => sequence;

        void OnEnable() => Play(sequence);

        public void Play(ImageSequence clip)
        {
            sequence = clip;
            elapsed = 0;
            Show(sequence ? sequence.FrameAt(0) : -1);
        }

        public override void Advance(float seconds) => Seek(elapsed + seconds);

        // An absolute clock also lets a pooled effect follow a saved simulation.
        public void Seek(double seconds)
        {
            elapsed = double.IsFinite(seconds) ? System.Math.Max(0, seconds) : 0;
            int next = sequence ? sequence.FrameAt(elapsed) : -1;
            if (next != Frame) Show(next);
        }

        void Show(int next)
        {
            Frame = next;
            Sprite sprite = next < 0 ? null : sequence[next];
            if (world) world.sprite = sprite;
            if (canvas)
            {
                canvas.sprite = sprite;
                // An enabled uGUI Image without a sprite draws a white box.
                canvas.enabled = sprite;
            }
        }
    }
}
