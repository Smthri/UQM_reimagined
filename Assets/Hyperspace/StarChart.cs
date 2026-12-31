using System.Collections.Generic;
using UQM.SolarSystem;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UQM.Hyperspace
{
    // One bounded mesh and one hit test for the entire map, including the
    // temporary portal. North and increasing Y point up on both charts.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class StarChart : MaskableGraphic, IPointerClickHandler, IPointerMoveHandler,
        IPointerExitHandler, IBeginDragHandler, IDragHandler, IScrollHandler
    {
        internal const int MaxLevel = 6;
        const float Extent = 10000, Width = 656;
        static readonly int[] Step = { 1000,500,250,100,50,25,20 };
        static readonly Color HyperGrid = new Color32(154,117,150,52);
        static readonly Color QuasiGrid = new Color32(118,219,176,56);
        static readonly Color Gold = new Color32(255,189,85,255);
        internal static readonly Color Green = new Color32(104,255,154,255);
        StarMap map;
        Vector2 center, overview = Vector2.one * (Extent * .5f);
        int overviewLevel;
        Vector2 fromCenter, destination;
        Vector2? pointer;
        float fromLevel, visibleLevel, duration, progress = 1;
        int hover = -1;
        public bool Settled => progress >= 1;
        internal int Level { get; private set; }
        internal int GridLevel => Mathf.FloorToInt(visibleLevel);
        internal float Magnification { get; private set; } = 1;
        internal float Scale => Width / Extent * Magnification;
        internal Vector2 Project(Vector2 point) => (point-center)*Scale;

        internal void Initialize(StarMap owner)
        {
            map = owner;
            // QuasiSpace occupies only a small cluster in the middle of the
            // universe. Fit all portals, the homeworld and the ship at once.
            if (map.Quasi)
            {
                Vector2 min = map.Origin, max = map.Origin;
                for (int id = QuasiSpace.First; id <= map.LastQuasi; ++id)
                {
                    Vector2 point = HyperFlight.Target(id);
                    min = Vector2.Min(min,point);
                    max = Vector2.Max(max,point);
                }
                overviewLevel = FitLevel(Mathf.Max(max.x-min.x,max.y-min.y));
                overview = Limit((min+max)*.5f,overviewLevel);
            }
            center = overview;
            visibleLevel = overviewLevel;
            Magnification = Mathf.Pow(2,visibleLevel);
            Overview();
        }

        internal void Overview() => View(overview,overviewLevel);

        static Vector2 Limit(Vector2 point, float level)
        {
            float edge = Extent * .5f / Mathf.Pow(2,level);
            return new Vector2(Mathf.Clamp(point.x,edge,Extent-edge),Mathf.Clamp(point.y,edge,Extent-edge));
        }

        internal void View(Vector2 location, int level)
        {
            Level = Mathf.Clamp(level,0,MaxLevel);
            fromCenter = center;
            fromLevel = visibleLevel;
            destination = Limit(location,Level);
            duration = .18f + .05f * Mathf.Abs(Level-fromLevel);
            progress = fromLevel == Level && center == destination ? 1 : 0;
            Refresh();
        }

        void Update()
        {
            if (PauseMenu.Blocked || Settled) return;
            progress = Mathf.Min(1,progress + GameplayTime.Delta/duration);
            float t = Mathf.SmoothStep(0,1,progress);
            visibleLevel = Settled ? Level : Mathf.Lerp(fromLevel,Level,t);
            Magnification = Mathf.Pow(2,visibleLevel);
            // Interpolate position by the fraction of the visible field
            // traversed, so the star under the wheel stays put throughout.
            if (Mathf.Abs(fromLevel-Level) > .001f)
                t = Mathf.InverseLerp(Mathf.Pow(2,-fromLevel),Mathf.Pow(2,-Level),1/Magnification);
            center = Settled ? destination : Limit(Vector2.Lerp(fromCenter,destination,t),visibleLevel);
            Refresh();
        }

        internal void Refresh()
        {
            map.Axes();
            Highlight();
            SetVerticesDirty();
        }

        internal IEnumerable<int> Ticks(int axis)
        {
            int step = Step[GridLevel];
            float radius = rectTransform.rect.width / (2 * Scale);
            int start = Mathf.Max(0,Mathf.CeilToInt((center[axis]-radius)/step)*step);
            for (int value = start; value <= center[axis]+radius && value <= Extent; value += step)
                yield return value;
        }

        internal void Zoom(int delta) => View(Level == 0 && !map.Preview ? map.Origin : destination,Level+delta);

        static int FitLevel(float span)
        {
            int level = 0;
            while (level < MaxLevel && (1 << (level+1))*span <= .8f * Extent) ++level;
            return level;
        }

        internal void Focus(int id)
        {
            var target = id == -1 ? map.Origin : HyperFlight.Target(id);
            if (map.Preview)
            {
                View(target,Mathf.Max(2,Level));
                return;
            }
            float span = Vector2.Distance(target,map.Origin);
            View((map.Origin+target)*.5f,span <= 5 ? 2 : FitLevel(span));
        }

        Vector2 Local(PointerEventData e)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform,e.position,e.enterEventCamera,out var point);
            return point;
        }

        int Pick(Vector2 local)
        {
            int nearest = -1;
            float best = 13 * 13;
            void Check(int id, Vector2 pos)
            {
                float distance = (local-Project(pos)).sqrMagnitude;
                if (distance >= best) return;
                nearest = id;
                best = distance;
            }
            if (map.Quasi)
            {
                int label = map.PickPortalLabel(local);
                if (label != HyperFlight.Manual) return label;
                for (int id = QuasiSpace.First; id <= map.LastQuasi; ++id)
                    Check(id,HyperFlight.Target(id));
            }
            else
            {
                foreach (var star in StarCatalog.All) Check(star.id,StarCatalog.Position(star));
                if (map.Portal) Check(HyperFlight.Gate,StarCatalog.Portal);
            }
            return nearest;
        }

        void Highlight()
        {
            int id = pointer.HasValue ? Pick(pointer.Value) : -1;
            if (hover != id) SetVerticesDirty();
            hover = id;
            Vector2 position = center + pointer.GetValueOrDefault()/Scale;
            bool valid = pointer.HasValue && position.x >= 0 && position.y >= 0 &&
                position.x <= 9999 && position.y <= 9999;
            map.Point(hover,valid ? position : null);
        }

        public void OnPointerMove(PointerEventData e)
        {
            if (PauseMenu.Blocked || e.dragging) return;
            pointer = Local(e);
            Highlight();
        }

        public void OnPointerExit(PointerEventData e)
        {
            if (PauseMenu.Blocked) return;
            pointer = null;
            Highlight();
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (PauseMenu.Blocked || e.button != PointerEventData.InputButton.Left) return;
            int id = Pick(Local(e));
            if (id != -1) map.Select(id,false);
        }

        public void OnBeginDrag(PointerEventData e) => e.eligibleForClick = false;

        public void OnDrag(PointerEventData e)
        {
            if (PauseMenu.Blocked || visibleLevel == 0) return;
            pointer = null;
            var shift = e.delta/(canvas.scaleFactor*Scale);
            center = Limit(center-shift,visibleLevel);
            fromCenter -= shift;
            destination = Limit(destination-shift,Level);
            Refresh();
        }

        public void OnScroll(PointerEventData e)
        {
            if (PauseMenu.Blocked || e.scrollDelta.y == 0) return;
            int level = Mathf.Clamp(Level + (e.scrollDelta.y > 0 ? 1 : -1),0,MaxLevel);
            if (level == Level) return;
            // Keep the coordinate under the pointer fixed when zooming.
            Vector2 p = Local(e);
            pointer = p;
            View(center + p/Scale - p*(Extent/Width/(1 << level)),level);
        }

        internal static Color SpectralColor(StarHeader star) => star.starColor switch {
            "Blue" => new Color32(96,161,255,255),
            "Green" => new Color32(66,236,123,255),
            "Red" => new Color32(255,86,80,255),
            "Orange" => new Color32(255,152,57,255),
            "Yellow" => new Color32(255,231,86,255),
            _ => new Color32(233,241,255,255)
        };

        // Three concentric strips keep a bright round core and a soft falloff
        // without instantiating a separate UI object or material per system.
        static void Star(VertexHelper mesh, Vector2 point, float radius, Color tint)
        {
            const int slices = 16;
            int center = mesh.currentVertCount;
            mesh.AddVert(point,Color.Lerp(tint,Color.white,.8f),Vector2.zero);
            for (int i = 0; i < slices; ++i)
            {
                float angle = 2*Mathf.PI*i/slices;
                var direction = new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                mesh.AddVert(point+direction*(radius-.5f),tint,Vector2.zero);
                mesh.AddVert(point+direction*(radius+.5f),new Color(tint.r,tint.g,tint.b,.09f),Vector2.zero);
                mesh.AddVert(point+direction*radius*2.1f,new Color(tint.r,tint.g,tint.b,0),Vector2.zero);
                int a = center + 1 + 3*i;
                int b = center + 1 + 3*((i+1)%slices);
                mesh.AddTriangle(center,a,b);
                mesh.AddTriangle(a,a+1,b);
                mesh.AddTriangle(a+1,b+1,b);
                mesh.AddTriangle(a+1,a+2,b+1);
                mesh.AddTriangle(a+2,b+2,b+1);
            }
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (!map) return;
            void Line(Vector2 a, Vector2 b, float thickness, Color32 tint)
            {
                var side = Vector2.Perpendicular(b-a).normalized * (.5f*thickness);
                int start = mesh.currentVertCount;
                mesh.AddVert(a+side,tint,Vector2.zero);
                mesh.AddVert(b+side,tint,Vector2.zero);
                mesh.AddVert(b-side,tint,Vector2.zero);
                mesh.AddVert(a-side,tint,Vector2.zero);
                mesh.AddTriangle(start,start+1,start+2);
                mesh.AddTriangle(start,start+2,start+3);
            }

            void Ring(Vector2 point, float radius, Color tint, Color fill = default)
            {
                float limit = rectTransform.rect.width * .5f + radius + 2;
                if (Mathf.Abs(point.x) > limit || Mathf.Abs(point.y) > limit) return;
                int n = Mathf.Clamp(Mathf.CeilToInt(5*Mathf.Sqrt(radius)),24,256);
                int start = mesh.currentVertCount;
                if (fill.a > 0) mesh.AddVert(point,fill,Vector2.zero);
                var last = point + Vector2.right * radius;
                for (int i = 1; i <= n; ++i)
                {
                    float angle = 2f*Mathf.PI*i/n;
                    var p = point + new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*radius;
                    if (fill.a > 0)
                    {
                        int k = mesh.currentVertCount;
                        mesh.AddVert(last,fill,Vector2.zero);
                        mesh.AddVert(p,fill,Vector2.zero);
                        mesh.AddTriangle(start,k,k+1);
                    }
                    Line(last,p,1.8f,tint);
                    last = p;
                }
            }

            // Grid positions are the same rounded tenths used by the axis labels.
            Vector2 min = Project(Vector2.zero), max = Project(Vector2.one*Extent);
            var grid = map.Quasi ? QuasiGrid : HyperGrid;
            foreach (int x in Ticks(0))
            {
                float at = (x-center.x)*Scale;
                Line(new Vector2(at,min.y),new Vector2(at,max.y),1.3f,grid);
            }
            foreach (int y in Ticks(1))
            {
                float at = (y-center.y)*Scale;
                Line(new Vector2(min.x,at),new Vector2(max.x,at),1.3f,grid);
            }
            foreach (var region in map.Regions)
            {
                var tint = region.color;
                Ring(Project(region.center),region.radius*Scale,new Color(tint.r,tint.g,tint.b,.76f),
                    new Color(tint.r,tint.g,tint.b,.045f));
            }
            var ship = Project(map.Origin);
            if (!map.Quasi && !map.Preview && map.Fuel > 0)
                Ring(ship,map.Fuel*Scale,new Color32(80,208,255,240),new Color32(31,130,172,18));
            var target = map.Selected == -1 ? ship : Project(HyperFlight.Target(map.Selected));
            if (!map.Preview && target != ship) Line(ship,target,2,Gold);

            if (map.Quasi)
            {
                for (int id = QuasiSpace.First; id <= map.LastQuasi; ++id)
                {
                    var point = Project(HyperFlight.Target(id));
                    if (!rectTransform.rect.Contains(point)) continue;
                    var tint = id == QuasiSpace.Gate ? StarMap.Cyan : Green;
                    if (id == QuasiSpace.Home)
                        Star(mesh,point,GridLevel < 2 ? 5 : 9,tint);
                    else
                    {
                        Ring(point,GridLevel < 2 ? 3 : 7,tint);
                        if (GridLevel >= 2) Ring(point,3,tint);
                    }
                }
            }
            else
            {
                foreach (var star in StarCatalog.All)
                {
                    var p = Project(StarCatalog.Position(star));
                    if (!rectTransform.rect.Contains(p)) continue;
                    float radius = star.starSize switch { "Giant" => 4.3f, "Supergiant" => 5.9f, _ => 2.8f };
                    Star(mesh,p,radius+.25f*visibleLevel,SpectralColor(star));
                }
                if (map.Portal)
                {
                    var gate = Project(StarCatalog.Portal);
                    Ring(gate,8,Green);
                    Ring(gate,4,Green);
                }
            }
            if (map.Selected != -1) Ring(target,12,Gold);
            if (hover != -1 && hover != map.Selected) Ring(Project(HyperFlight.Target(hover)),10,Color.white);
            if (map.Preview) return;
            // Leave the star itself visible through the flagship's reticle.
            for (int i = 0; i < 4; ++i)
            {
                var axis = i switch { 0 => Vector2.right, 1 => Vector2.up, 2 => Vector2.left, _ => Vector2.down };
                Line(ship+axis*6,ship+axis*19,3,StarMap.Cyan);
            }
        }
    }
}
