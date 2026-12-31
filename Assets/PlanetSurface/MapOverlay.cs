using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static UQM.PlanetSurface.Expedition;

namespace UQM.PlanetSurface
{
    // Shared pixel symbols for the orbital chart and lander radar.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class MapOverlay : MaskableGraphic, IPointerEnterHandler, IPointerMoveHandler, IPointerExitHandler
    {
        public Survey Survey { get; set; }
        public bool Radar;
        static readonly Color Ink = new Color32(3, 9, 22, 255);
        static readonly Color[] Ore = {
            new Color32(110,198,255,255), new Color32(255,67,67,255), new Color32(216,216,232,255),
            new Color32(97,115,255,255), new Color32(72,255,87,255), new Color32(255,219,50,255),
            new Color32(255,132,34,255), new Color32(237,71,255,255)
        };
        public static Color MineralColor(int category) => Ore[category];
        static float Radius(Site site) => site.Amount < 10 ? 8 : site.Amount < 20 ? 10 : 12;
        Vector2? cursor;

        Vector2 Point(Vector2 p)
        {
            var r = rectTransform.rect;
            return new Vector2((p.x/Width-.5f)*r.width,(.5f-p.y/Height)*r.height);
        }

        public void OnPointerEnter(PointerEventData e) => OnPointerMove(e);
        public void OnPointerMove(PointerEventData e)
        {
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform,e.position,
                e.enterEventCamera,out var local)) cursor = local;
        }
        public void OnPointerExit(PointerEventData e) => cursor = null;
        internal void InspectTarget() => cursor = Point(Survey.Target);

        // Check visibility as the sweep advances, even under a stationary pointer.
        internal Site HoveredMineral(out Vector2 center)
        {
            center = default;
            if (!cursor.HasValue) return null;
            Site nearest = null;
            float best = float.PositiveInfinity;
            foreach (var site in Survey.Trip.Sites)
            {
                if (site.Kind != 0 || !Survey.Visible(site)) continue;
                Vector2 p = Point(site.Position);
                float distance = (p - cursor.Value).sqrMagnitude;
                float radius = Radius(site) + 2;
                if (distance > radius * radius || distance > best) continue;
                nearest = site;
                center = p;
                best = distance;
            }
            return nearest;
        }

        static readonly Vector2[] Rim = UnitCircle();

        static Vector2[] UnitCircle()
        {
            var points = new Vector2[16];
            for (int i = 0; i < points.Length; ++i)
            {
                float angle = i * (2 * Mathf.PI / points.Length);
                points[i] = new Vector2(Mathf.Cos(angle),-Mathf.Sin(angle));
            }
            return points;
        }

        static void Disc(VertexHelper mesh, Vector2 center, float radius, Color tint)
        {
            int start = mesh.currentVertCount;
            foreach (var p in Rim)
                mesh.AddVert(center + p * radius, tint, Vector2.zero);
            for (int i = 2; i < Rim.Length; i++)
                mesh.AddTriangle(start,start+i-1,start+i);
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (Survey == null) return;
            void Box(Vector2 center, float w, float h, Color c)
            {
                int start = mesh.currentVertCount;
                float l = center.x-w*.5f, b = center.y-h*.5f;
                mesh.AddVert(new Vector3(l,b), c, Vector2.zero);
                mesh.AddVert(new Vector3(l,b+h), c, Vector2.zero);
                mesh.AddVert(new Vector3(l+w,b+h), c, Vector2.zero);
                mesh.AddVert(new Vector3(l+w,b), c, Vector2.zero);
                mesh.AddTriangle(start,start+1,start+2);
                mesh.AddTriangle(start,start+2,start+3);
            }
            foreach (var site in Survey.Trip.Sites)
            {
                if (!Survey.Visible(site)) continue;
                Vector2 p = Point(site.Position);
                Color c = SurfaceView.Beam[site.Kind];
                if (site.Kind == 0)
                {
                    float radius = Radar ? 3 : Radius(site);
                    Disc(mesh,p,radius,Ink);
                    Disc(mesh,p,radius-(Radar ? 1 : 2),c);
                    if (!Radar)
                    {
                        Disc(mesh,p,radius-4,MineralColor(site.Category));
                        Box(p+new Vector2(-1,1),2,2,Color.white);
                    }
                }
                else if (Radar)
                {
                    Box(p,6,6,Ink);
                    Box(p,4,4,c);
                }
                else if (site.Kind == 1)
                {
                    Box(p,11,27,Ink);
                    Box(p,27,11,Ink);
                    Box(p,7,23,c);
                    Box(p,23,7,c);
                    Box(p,7,7,Color.white);
                }
                else
                {
                    Box(p,11,17,Ink);
                    Box(p,17,11,Ink);
                    Box(p,7,13,c);
                    Box(p,13,7,c);
                    Box(p,5,5,Ink);
                }
            }
            if (!Radar && (!Survey.Trip.CanLaunch || Survey.Scanning)) return;
            Vector2 at = Point(Radar ? Survey.Trip.Position : Survey.Target);
            for (int i = 0; i < 4; ++i)
            {
                Vector2 dir = i switch { 0 => Vector2.right, 1 => Vector2.left, 2 => Vector2.up, _ => Vector2.down };
                Vector2 p = at + dir * (Radar ? 6 : 18);
                float len = Radar ? 6 : 12;
                Box(p,i < 2 ? len+3 : 6,i < 2 ? 6 : len+3, Ink);
                Box(p,i < 2 ? len : 3,i < 2 ? 3 : len, Color.white);
            }
            Box(at,4,4,Color.white);
        }
    }
}
