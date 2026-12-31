using System;
using UnityEngine;

namespace UQM.Title
{
    // The first image occupies the top of the atlas. Each frame independently
    // replaces a few squares with opaque tiles from below it.
    public sealed class IntroLoop : ScriptableObject
    {
        [Serializable]
        sealed class Frame { public int[] tiles = Array.Empty<int>(); }

        [SerializeField] Texture2D atlas;
        [SerializeField] int height, tileSize;
        [SerializeField] float framesPerSecond;
        [SerializeField] Frame[] frames;

        public Texture2D Atlas => atlas;
        public int Height => height;
        public int Count => frames.Length;
        public float FramesPerSecond => framesPerSecond;
        internal int TileSize => tileSize;
        internal ReadOnlySpan<int> Tiles(int frame) => frames[frame].tiles;

#if UNITY_EDITOR
        public bool Initialize(Texture2D sheet, string json)
        {
            JsonUtility.FromJsonOverwrite(json, this);
            atlas = sheet;
            if (!atlas || height <= 0 || height >= atlas.height || tileSize <= 0 ||
                atlas.width % tileSize != 0 || atlas.height % tileSize != 0 || height % tileSize != 0 ||
                !float.IsFinite(framesPerSecond) || framesPerSecond <= 0 ||
                frames == null || frames.Length < 2) return false;

            int columns = atlas.width / tileSize;
            int firstPatch = columns * (height / tileSize);
            int limit = columns * (atlas.height / tileSize);
            foreach (var frame in frames)
            {
                var pairs = frame?.tiles;
                if (pairs == null || pairs.Length % 2 != 0) return false;
                int previous = -1;
                for (int i = 0; i < pairs.Length; i += 2)
                {
                    int dest = pairs[i], src = pairs[i + 1];
                    if (dest <= previous || dest >= firstPatch || src < firstPatch || src >= limit)
                        return false;
                    previous = dest;
                }
            }
            return frames[0].tiles.Length == 0;
        }
#endif
    }
}
