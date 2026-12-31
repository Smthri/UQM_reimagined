using UnityEngine;
using UnityEngine.UI;

namespace UQM.Title
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class IntroIllustration : MaskableGraphic
    {
        [SerializeField] IntroLoop loop;

        public IntroLoop Loop => loop;
        public int Frame { get; private set; }
        public override Texture mainTexture => loop ? loop.Atlas : Texture2D.whiteTexture;

        internal void Show(int frame)
        {
            if (Frame == frame) return;
            Frame = frame;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (!loop) return;
            var rect = rectTransform.rect;
            int width = loop.Atlas.width;
            int size = loop.TileSize;
            int columns = width / size;
            float sx = rect.width / width, sy = rect.height / loop.Height;
            float u = 1f / width, v = 1f / loop.Atlas.height;
            Color32 tint = color;

            // Both indices count from the top left. Unity UVs start at the bottom.
            void Draw(int dest, int src, int w, int h)
            {
                int x = dest % columns * size, y = dest / columns * size;
                int a = src % columns * size, b = src / columns * size;
                float left = rect.xMin + x * sx, right = rect.xMin + (x + w) * sx;
                float top = rect.yMax - y * sy, bottom = rect.yMax - (y + h) * sy;
                float l = a * u, r = (a + w) * u, t = 1 - b * v, low = 1 - (b + h) * v;
                int k = mesh.currentVertCount;
                mesh.AddVert(new Vector3(left, bottom), tint, new Vector2(l, low));
                mesh.AddVert(new Vector3(left, top), tint, new Vector2(l, t));
                mesh.AddVert(new Vector3(right, top), tint, new Vector2(r, t));
                mesh.AddVert(new Vector3(right, bottom), tint, new Vector2(r, low));
                mesh.AddTriangle(k, k + 1, k + 2);
                mesh.AddTriangle(k, k + 2, k + 3);
            }

            Draw(0, 0, width, loop.Height);
            var tiles = loop.Tiles(Frame);
            for (int i = 0; i < tiles.Length; i += 2)
                Draw(tiles[i], tiles[i + 1], size, size);
        }
    }
}
