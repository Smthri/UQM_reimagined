using System;
using UnityEngine;

namespace UQM.AnimatedImages
{
    // Shared definition only. Each instance keeps its own clock and current frame.
    [CreateAssetMenu(menuName = "UQM/Image sequence", fileName = "Image sequence")]
    public sealed class ImageSequence : ScriptableObject
    {
        [SerializeField] Sprite[] frames = Array.Empty<Sprite>();
        [SerializeField, Min(.01f)] float framesPerSecond = 7;
        [SerializeField] bool loop = true;

        public int Count => frames.Length;
        public float FramesPerSecond => framesPerSecond;
        public bool Loop => loop;
        public Sprite this[int index] => frames[index];

        public int FrameAt(double seconds)
        {
            if (Count == 0) return -1;
            if (seconds <= 0 || Count == 1) return 0;
            // Allow for float rounding when advancing by exactly one frame.
            double index = Math.Floor(seconds * framesPerSecond + 1e-6);
            return loop ? (int)(index % Count) : (int)Math.Min(index, Count - 1);
        }

#if UNITY_EDITOR
        public void Initialize(Sprite[] sprites, float fps, bool repeat)
        {
            frames = sprites;
            framesPerSecond = fps;
            loop = repeat;
        }
#endif
    }
}
