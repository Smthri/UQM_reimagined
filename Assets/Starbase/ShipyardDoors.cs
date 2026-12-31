using UnityEngine;
using UnityEngine.UI;

namespace UQM.Starbase
{
    // The PC hangar has twelve split doors. Draw the folded steel and warning
    // stripes as a single mesh per bay, clipped as the doors slide apart.
    [RequireComponent(typeof(CanvasRenderer))]
    sealed class ShipyardDoors : MaskableGraphic
    {
        public bool Open;
        float aperture;

        void Update()
        {
            float next = Mathf.MoveTowards(aperture, Open ? 1 : 0, GameplayTime.Delta * 24/18);
            if (next == aperture) return;
            aperture = next;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var bounds = rectTransform.rect;
            float width = bounds.width/2;
            int offset = Mathf.RoundToInt(width * aperture);
            for (int side = -1; side <= 1; side += 2)
            {
                void Block(float x, float y, float w, float h, Color32 color)
                {
                    x += offset;
                    if (x >= width) return;
                    float left = side * x, right = side * Mathf.Min(width, x+w);
                    if (left > right) (left, right) = (right, left);
                    int i = vh.currentVertCount;
                    vh.AddVert(new Vector3(left,y), color, Vector2.zero);
                    vh.AddVert(new Vector3(left,y+h), color, Vector2.zero);
                    vh.AddVert(new Vector3(right,y+h), color, Vector2.zero);
                    vh.AddVert(new Vector3(right,y), color, Vector2.zero);
                    vh.AddTriangle(i,i+1,i+2);
                    vh.AddTriangle(i,i+2,i+3);
                }

                Block(1, -48, width, 96, new Color32(9,21,38,255));
                Block(16, -48, width, 96, new Color32(30,58,83,255));
                Block(18, -48, 2, 96, new Color32(52,94,128,255));
                Block(22, -48, width, 96, new Color32(18,43,69,255));
                for (int y=-48; y<48; y+=24)
                {
                    Block(22,y,width,2,new Color32(12,31,54,255));
                    for (int i=0; i<6; ++i)
                        Block(2+i*2,y+12-i*2,2,10,new Color32(208,146,48,255));
                }
            }
        }
    }
}
