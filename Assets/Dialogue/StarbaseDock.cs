using UQM.PlanetSurface;
using UQM.SolarSystem;
using UnityEngine;
using UnityEngine.UI;

namespace UQM.Dialogue
{
    // The observation pane occupies the top right of the 486 x 214 receiver.
    // The gantries are on the far side of the ship, modeled in the Blender
    // background. Only the fitted hull needs a camera, once per conversation.
    sealed class StarbaseDock : RawImage
    {
        const int Left = 226, Width = 260, Height = 174;
        Supplies ship;
        RenderTexture hull;
        Welds welds;

        public static StarbaseDock Create(RectTransform parent, Supplies ship, Material receiver)
        {
            var dock = new GameObject("Docked flagship", typeof(RectTransform)).AddComponent<StarbaseDock>();
            dock.rectTransform.SetParent(parent, false);
            dock.rectTransform.anchorMin = new Vector2(Left/486f, 1 - Height/214f);
            dock.rectTransform.anchorMax = Vector2.one;
            dock.rectTransform.sizeDelta = Vector2.zero;
            dock.raycastTarget = false;
            dock.ship = ship;
            dock.material = receiver;
            dock.color = new Color(.85f,.89f,.96f);
            dock.texture = dock.hull = new RenderTexture(Width*2, Height*2, 24, RenderTextureFormat.ARGB32) {
                name = "Flagship in dry dock", wrapMode = TextureWrapMode.Clamp
            };
            var sparks = dock.welds = new GameObject("Welding sparks", typeof(RectTransform)).AddComponent<Welds>();
            sparks.rectTransform.SetParent(dock.rectTransform, false);
            sparks.rectTransform.anchorMin = Vector2.zero;
            sparks.rectTransform.anchorMax = Vector2.one;
            sparks.rectTransform.sizeDelta = Vector2.zero;
            sparks.raycastTarget = false;
            // The forward tool lands on socket 14 or the fitted module above it.
            sparks.foreJoint = ship.ModuleSlots[14] == Module.Empty ? 74 : 66;
            dock.Tick(0);
            return dock;
        }

        public void Tick(float dt)
        {
            if (!hull.IsCreated())
                FlagshipStatus.Render(hull, stage => {
                    var model = FlagshipModel.Create(stage.transform, ship).transform;
                    // commander-095.png shows a horizontal broadside, bow left
                    // with the drive sled below. Leave a little of the deck visible.
                    model.localScale *= 222;
                    model.localPosition = new Vector3(7, 1, 0);
                    model.localRotation = Quaternion.AngleAxis(90, Vector3.forward)
                        * Quaternion.AngleAxis(-81, Vector3.up);
                }, Height, transparent:true);
            welds.Advance(dt);
        }

        protected override void OnDestroy()
        {
            if (hull) Destroy(hull);
            base.OnDestroy();
        }

        [RequireComponent(typeof(CanvasRenderer))]
        sealed class Welds : MaskableGraphic
        {
            public int foreJoint;
            float seconds;

            public void Advance(float dt)
            {
                seconds += dt;
                SetVerticesDirty();
            }

            protected override void OnPopulateMesh(VertexHelper vh)
            {
                vh.Clear();
                var rect = rectTransform.rect;
                float sx = rect.width / Width, sy = rect.height / Height;
                void Box(float cx, float cy, float width, float height, Color shade)
                {
                    float x = rect.xMin + (cx - Left + .5f)*sx;
                    float y = rect.yMax - (cy + .5f)*sy;
                    float w = width*sx*.5f, h = height*sy*.5f;
                    int k = vh.currentVertCount;
                    vh.AddVert(new Vector3(x-w,y-h),shade,Vector2.zero);
                    vh.AddVert(new Vector3(x-w,y+h),shade,Vector2.zero);
                    vh.AddVert(new Vector3(x+w,y+h),shade,Vector2.zero);
                    vh.AddVert(new Vector3(x+w,y-h),shade,Vector2.zero);
                    vh.AddTriangle(k,k+1,k+2);
                    vh.AddTriangle(k,k+2,k+3);
                }
                void Pixel(Vector2 p, float radius, Color shade) =>
                    Box(Mathf.Round(p.x), Mathf.Round(p.y), radius*2, radius*2, shade);

                // Extend the two gantries to the hull only when docked.
                Vector2 Tool(int x, int mount, int joint)
                {
                    float center = (mount + joint)*.5f, length = Mathf.Abs(mount - joint);
                    Box(x,center,5,length+1,new Color32(9,15,34,255));
                    Box(x,center,3,length+1,new Color32(66,100,135,255));
                    Box(x-1,center,1,length+1,new Color32(120,153,173,255));
                    Box(x,joint,5,3,new Color32(192,113,39,255));
                    Box(x,joint,3,1,new Color32(255,188,85,255));
                    return new Vector2(x,joint);
                }

                // Short, staggered bursts. Hot fragments coast away in
                // straight lines and cool from white to orange before fading.
                void Weld(Vector2 joint, int direction, float clock, float period)
                {
                    float elapsed = Mathf.Repeat(clock, period);
                    if (elapsed >= 1.15f) return;
                    if (elapsed < .32f)
                    {
                        Pixel(joint, 3.5f, new Color(.2f,.64f,1,.28f));
                        Pixel(joint, 1.5f, new Color(.62f,.91f,1,.95f));
                        Pixel(joint, .5f, Color.white);
                    }
                    int cycle = Mathf.FloorToInt(clock/period);
                    for (int i = 0; i < 18; i++)
                    {
                        float age = elapsed - .017f*i;
                        float seed = i*1.618f + cycle*2.718f;
                        float t = age / (.52f + .30f*Mathf.Repeat(seed,1));
                        if (age < 0 || t >= 1) continue;
                        float angle = (Mathf.Repeat(seed*2.1f,1)-.5f)*2.6f;
                        var axis = new Vector2(Mathf.Sin(angle), direction * Mathf.Cos(angle));
                        float distance = t * (21 + 23*Mathf.Repeat(seed*4.3f,1));
                        var fire = Color.Lerp(new Color(1,1,.84f), new Color(1,.42f,.07f),t);
                        fire.a = 1 - t*t;
                        Pixel(joint + axis*distance, .5f, fire);
                        fire.a *= .65f;
                        Pixel(joint + axis*(distance-1.2f), .5f, fire);
                        fire.a *= .48f;
                        Pixel(joint + axis*(distance-2.4f), .5f, fire);
                    }
                }
                Weld(Tool(313,52,foreJoint), -1, seconds+.12f, 2.9f);
                Weld(Tool(400,121,115), 1, seconds+1.8f, 3.7f);
            }
        }
    }
}
