using UnityEngine;
using UnityEngine.UI;

namespace UQM.Title
{
    // Both Blender renders have straight runs between the corner assemblies
    // and the centre instruments. Extend only those runs when a panel grows.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class MenuFrame : MaskableGraphic
    {
        [SerializeField] Texture2D artwork;
        public override Texture mainTexture => artwork;

        const float Size = 480;
        static readonly float[] Cuts = { 0, 117.5f, 125, 145, 152.5f, 327.5f, 335, 355, 362.5f, Size };
        static readonly float[] Terminals = { 0, 55, 75, 405, 425, Size };

        public static MenuFrame Mount(RectTransform window, bool slim = false)
        {
            var frame = window.gameObject.AddComponent<MenuFrame>();
            frame.artwork = Resources.Load<Texture2D>(slim ? "Controls/Console/Trim" : "Controls/Console/Console");
            frame.raycastTarget = false;
            return frame;
        }

        static float Position(float[] cuts, int i, float extent, float scale)
        {
            // Preserve the four end fittings on a small switch or contact
            // prompt. Collapse the middle assembly to a zero-width seam.
            if (cuts == Terminals)
                return i switch {
                    0 or 1 => cuts[i] * scale,
                    2 or 3 => extent * .5f,
                    _ => extent - (Size - cuts[i]) * scale
                };

            // The five rigid pieces (two ends, two saddles and a centre)
            // share the extra length equally between the four straight runs.
            return cuts[i] * scale + (i / 2) * .25f * (extent - Size * scale);
        }

        static float Scale(float shortSide) =>
            shortSide < 220 ? Mathf.Min(.625f, shortSide / 130) : Mathf.Min(1, shortSide / Size);

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var r = GetPixelAdjustedRect();
            if (!artwork || r.width <= 0 || r.height <= 0) return;
            float shortSide = Mathf.Min(r.width, r.height);
            var cuts = shortSide < 220 ? Terminals : Cuts;
            float scale = Scale(shortSide);
            int stride = cuts.Length;
            for (int y = 0; y < stride; y++)
            {
                float py = r.yMin + Position(cuts, y, r.height, scale);
                for (int x = 0; x < stride; x++)
                {
                    float px = r.xMin + Position(cuts, x, r.width, scale);
                    int i = mesh.currentVertCount;
                    mesh.AddVert(new Vector3(px, py), color, new Vector2(cuts[x] / Size, cuts[y] / Size));
                    if (x == 0 || y == 0) continue;
                    mesh.AddTriangle(i - stride - 1, i - 1, i);
                    mesh.AddTriangle(i - stride - 1, i, i - stride);
                }
            }
        }
    }
}
