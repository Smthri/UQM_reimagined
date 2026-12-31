using System.Collections.Generic;
using UnityEngine;
using static UQM.Melee.Round;

namespace UQM.Melee
{
    // Render the nearest wrapped image relative to the midpoint of the fighters.
    // A single dynamic mesh batches light, traces, shockwaves and targeting marks.
    sealed partial class SpaceView
    {
        // Original tactrans.c uses 36 battle frames, removing the hull on frame 15.
        public const float BlastDuration=36f/24;
        public const float FocusDuration=.9f;
        const float WreckDuration=15f/24;
        readonly Camera cam;
        readonly Arena arena;
        readonly Transform parent, planet;
        readonly Dictionary<Body,Transform> models = new Dictionary<Body,Transform>();
        readonly Dictionary<Shot,SaMatraProjectile> guards = new();
        readonly List<Shot> craft = new List<Shot>();
        readonly List<Vector3> vertices = new List<Vector3>(), uv = new List<Vector3>();
        readonly List<Color> colors = new List<Color>();
        readonly List<int> indices = new List<int>();
        readonly List<(Cue cue, float start)> effects = new List<(Cue, float)>();
        readonly Mesh mesh;
        readonly Material sky, light;
        SolarSystem.SaMatraShields shields;
        Vector2 center, travel;
        float elapsed, alpha, outro, duelSize;
        static readonly Color Blue=new Color(.08f,.63f,1), Gold=new Color(1,.29f,.04f), Mint=new Color(.09f,1,.34f);

        public SpaceView(Arena a, Camera camera, Transform root)
        {
            arena=a;
            cam=camera;
            parent=root;
            sky=new Material(Resources.Load<Shader>("DeepSpace"));
            light=new Material(Resources.Load<Shader>("Light"));
            light.SetTexture("_Explosion",Resources.Load<Texture2D>("Explosion"));
            if (a.player.hull==Hull.Fury || a.enemy.hull==Hull.Fury)
                light.SetTexture("_Phoenix",Resources.Load<Texture2D>("Phoenix/Phoenix"));
            var field = GameObject.CreatePrimitive(PrimitiveType.Quad);
            field.name="Star field";
            Object.Destroy(field.GetComponent<Collider>());
            field.transform.SetParent(parent,false);
            field.transform.position=Vector3.forward*200;
            field.GetComponent<MeshRenderer>().sharedMaterial=sky;
            var fx=new GameObject("Weapons and engine light",typeof(MeshFilter),typeof(MeshRenderer));
            fx.transform.SetParent(parent,false);
            mesh = new Mesh {name="Traces",indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
            mesh.MarkDynamic();
            fx.GetComponent<MeshFilter>().sharedMesh=mesh;
            fx.GetComponent<MeshRenderer>().sharedMaterial=light;
            foreach (var rock in a.rocks)
                models[rock]=Models.Create("asteroid",root).transform;
            if (a.Orbit is { } location)
            {
                var world = location.world;
                planet = SolarSystem.CelestialArt.CreatePlanet(root,world.typeId,unchecked((int)world.seed),
                    location.shielded,world.name,new Vector3(5,-3,-5)).transform;
                planet.localScale = Vector3.one * (2 * Arena.GlobeRadius);
            }
            else if (a.planet) planet=Models.Create("planet",root,a.palette).transform;
        }

        public void Dispose()
        {
            Object.Destroy(sky);
            Object.Destroy(light);
            Object.Destroy(mesh);
        }

        public void Effect(Cue cue)
        {
            // A sustained weapon has one live beam per emitter, even if a render
            // frame spans several firing ticks. The ZapSats still fire independently.
            if (cue.source!=null && cue.kind!=Signal.Blast)
                for (int i=effects.Count-1; i>=0; i--)
                    if (effects[i].cue.source==cue.source && effects[i].cue.kind==cue.kind)
                        effects.RemoveAt(i);
            effects.Add((cue,-1));
        }
        public Vector2 ScreenPosition(Ship s) => cam.WorldToScreenPoint(Point(s.At(alpha)));
        Vector2 Point(Vector2 p) => arena.Wrap(p-center);

        void Quad(Vector2 p, Vector2 x, Vector2 y, Color c, float mode, float depth=-36)
        {
            int n=vertices.Count;
            void Vertex(int i,int j)
            {
                Vector2 v = p+i*x+j*y;
                vertices.Add(new Vector3(v.x,v.y,depth));
                uv.Add(new Vector3(i,j,mode));
                colors.Add(c);
            }
            Vertex(-1,-1); Vertex(1,-1); Vertex(1,1); Vertex(-1,1);
            indices.Add(n); indices.Add(n+1); indices.Add(n+2);
            indices.Add(n); indices.Add(n+2); indices.Add(n+3);
        }

        void Glow(Vector2 p, float r, Color c, float mode=-1) => Quad(p,Vector2.right*r,Vector2.up*r,c,mode);
        void Line(Vector2 a, Vector2 b, float width, Color c) =>
            Quad((a+b)*.5f,(b-a)*.5f,Arena.Right((b-a).normalized)*width*.5f,c,0);

        void Place(Transform t,Body b)
        {
            t.SetPositionAndRotation(Point(b.At(alpha)),Quaternion.Euler(0,0,Mathf.LerpAngle(b.oldAngle,b.angle,alpha)));
        }

        void FighterView(Ship s,Color color)
        {
            if (!models.TryGetValue(s,out var t) || t.name!=s.Key)
            {
                if (t) Object.Destroy(t.gameObject);
                if (s.hull == Hull.Flagship)
                {
                    t = SolarSystem.FlagshipModel.Create(parent,s.loadout).transform;
                    t.localScale *= 47;
                }
                else if (s.hull == Hull.SaMatra)
                {
                    t = SolarSystem.CelestialArt.CreatePlanet(parent,254,0).transform;
                    t.localScale *= Fortress.Diameter;
                    shields = t.GetComponentInChildren<SolarSystem.SaMatraShields>();
                }
                else t = Models.Create(s.Key,parent).transform;
                models[s] = t;
                t.name=s.Key;
            }
            bool hidden = s.crew==0 ? outro>=WreckDuration : (s.cloaked || s.phase>0) && outro<BlastDuration;
            if (s.hull==Hull.Fury && s.rebirthTime>0)
            {
                Phoenix(s);
                // The arena clock stops if the opponent dies during the return.
                if (s.Reforming) hidden=s.phase>24*outro;
            }
            t.gameObject.SetActive(!hidden);
            Place(t,s);
            if (arrival>0 && s.hull!=Hull.SaMatra)
            {
                FlyIn(t,s,color);
                return;
            }
            float roll=Mathf.Lerp(s.oldBank,s.bank,alpha)*Mathf.Exp(-10*outro);
            if (s.hull==Hull.Probe)
                t.localRotation=Quaternion.Euler(0,0,arena.ProbeAngle(alpha));
            else t.localRotation*=Quaternion.AngleAxis(roll,Vector3.up);
            if (s.hull==Hull.Nemesis)
            {
                float hull=Mathf.LerpAngle(s.oldAngle,s.angle,alpha);
                float turret=Mathf.LerpAngle(s.oldTurret,s.turret,alpha);
                // The gun rides the banked deck. Compensate for foreshortening
                // so its projection still points at the cursor.
                Vector2 aim=Arena.Direction(turret-hull);
                aim.x/=Mathf.Cos(roll*Mathf.Deg2Rad);
                t.Find("Howitzer").localRotation=Quaternion.Euler(0,0,Arena.Angle(aim));
            }
            if (s.hull == Hull.SaMatra)
            {
                shields.Display(arena.Target);
                if (!arena.Finished && arena.Target.Generators == 0)
                {
                    Vector2 gate=shields.Entrance;
                    for (int i = 0; i<3; ++i)
                    {
                        Vector2 at = gate+Vector2.down*(Mathf.Repeat(20*i-elapsed*38,60)-7);
                        Line(at,at+new Vector2(9,-7),2,Mint);
                        Line(at,at+new Vector2(-9,-7),2,Mint);
                    }
                }
                return;
            }
            if (arena.Finished || hidden && (s!=arena.player || s.Reforming)) return;
            Vector2 p=t.position;
            // The course marker follows the Probe's controls as its hull spins.
            Vector2 f=s.hull==Hull.Probe ? Arena.Direction(Mathf.LerpAngle(s.oldAngle,s.angle,alpha)) : (Vector2)t.up;
            float size=Mathf.Max(1,cam.orthographicSize*.005f);
            float r=Mathf.Max(s.radius*1.5f,6*size)+4;
            if (s==arena.player)
            {
                Vector2 mark=p+f*r;
                Line(mark,mark-(f+Arena.Right(f))*2.8f*size,size,color);
                Line(mark,mark-(f-Arena.Right(f))*2.8f*size,size,color);
            }
            if (hidden) return;
            // Mark the actual crossing point before the fighters exchange sides.
            Vector2 edge=arena.Size*.25f;
            if (Mathf.Abs(p.x)>edge.x*.90f)
                EdgeMark(new Vector2(Mathf.Sign(p.x)*edge.x,p.y),Vector2.up,size,color);
            if (Mathf.Abs(p.y)>edge.y*.90f)
                EdgeMark(new Vector2(p.x,Mathf.Sign(p.y)*edge.y),Vector2.right,size,color);
            if (s.shield>0) Glow(p,r,new Color(.19f,.72f,1,.8f),9);
            if (s.hurt>0) Glow(p,r*1.3f,Gold*(float)(s.hurt/3));
            if (s.charging>0)
            {
                var charge=s.Stats.Weapons.primary;
                Glow(p+f*s.radius,8+Mathf.Min(charge.period*charge.count,(float)s.charging)*.036f,Gold);
            }
            if (s.strafe!=0)
            {
                Vector2 jet=Arena.Right(f)*Mathf.Sign(s.strafe);
                Vector2 nozzle=p+jet*7-f*2;
                Quad(nozzle,jet*6,f*3,Blue,-1);
                Glow(nozzle,1.8f,Color.white);
            }
            if (s.input.thrust && s.hull!=Hull.Probe || s.hull==Hull.Guardian && s.alternate)
            {
                Vector2 engine=p-f*s.radius*1.12f;
                Quad(engine,Arena.Right(f)*3.3f,f*(7+Mathf.Sin(55*elapsed)*2),Blue,-1);
                Glow(engine,2,Color.white);
            }
        }

        void EdgeMark(Vector2 point,Vector2 tangent,float size,Color color)
        {
            Line(point-tangent*(17*size),point+tangent*(17*size),4*size,color);
        }

        void RenderShot(Shot q)
        {
            if (q.type==Generator) return; // Rendered by the shield assembly.
            Vector2 p=Point(q.At(alpha));
            if (q.type is Sentinel or Comet)
            {
                if (!guards.TryGetValue(q,out var guard))
                {
                    guard=Object.Instantiate(q.Definition.prefab,parent,false);
                    guard.transform.localScale*=q.radius;
                    guards.Add(q,guard);
                    craft.Add(q);
                }
                guard.Display(q,p,alpha);
                return;
            }
            if (q.Model!=null)
            {
                if (!models.TryGetValue(q,out var t))
                {
                    models[q]=t=Models.Create(q.Model,parent).transform;
                    craft.Add(q);
                }
                if (arrival>0 && q.type==Satellite)
                {
                    // Run the orbit up to the exact phase of the first battle tick.
                    var orbit=q.Definition;
                    float angle=q.angle-orbit.turnRate*arrival;
                    t.SetPositionAndRotation(models[q.owner].position+(Vector3)(Arena.Direction(angle)*orbit.muzzle),
                        Quaternion.Euler(0,0,angle));
                }
                else Place(t,q);
                return;
            }
            Color c=q.type switch {
                Bubble or Plasma or Limpet or Crew => Mint,
                Charge or Flame or Gas or Napalm or Fusion => Gold,
                Confuse or Saw => new Color(.94f,.12f,.74f),
                _ => q.owner==arena.player ? Blue : Gold
            };
            float r=Mathf.Max(q.radius,cam.orthographicSize*.008f);
            Glow(p,2.3f*r,c);
            if (q.type==Saw)
            {
                Glow(p,r,c,7);
                for (int tooth=0; tooth<8; tooth++)
                {
                    var dir=Arena.Direction(tooth*45+elapsed*440);
                    Line(p+dir*r*.6f,p+(dir+Arena.Right(dir)*.28f)*r*1.2f,1.2f,Color.white);
                }
            }
            else if (q.type==Bubble || q.type==Plasma) Glow(p,r,c,6);
            else if (q.type==Nuke || q.type==Missile || q.type==Rear)
            {
                Vector2 tail=p-q.Forward*r;
                for (int sign=-1; sign<=1; sign+=2)
                    Line(tail+Arena.Right(q.Forward)*sign*r*.67f,p,1,c);
                Line(tail,p+q.Forward*r,1.8f,Color.white);
                Glow(tail,4,Gold);
                Quad(tail-q.Forward*3,Arena.Right(q.Forward)*1.65f,q.Forward*6,Gold,-1);
            }
            else
            {
                Vector2 tail=q.velocity*.009f;
                Line(p,p-tail,r*.65f,c);
                Glow(p,r*.85f,Color.white);
            }
        }

        void Explosion(Vector2 center,Ship ship,float age)
        {
            // Each flash plays its own nine-frame strip. Spread them across
            // the hull first, then let the later flashes drift into open space.
            float extent=Mathf.Max(ship.radius,10);
            float frame=age*24;
            for (int i=0; i<=18; i++)
            {
                float start=i*1.5f;
                float life=frame-start;
                if (life<0 || life>=9) continue;
                bool core=i==0 || i==10;
                Vector2 dir=Arena.Direction(i*137.5f+(int)ship.hull*17);
                float distance=core ? 0 : .45f+(i*7%11)*.095f+life*.092f;
                Vector2 p=center+dir*extent*distance;
                float size=extent*(core ? 1.7f : .76f+(i*3%7)*.105f);
                float intensity=1-life/9;
                Glow(p,size*1.5f,new Color(1,.09f,.008f,.28f*intensity));
                Vector2 x=Vector2.right*((i&1)==0 ? size : -size);
                Vector2 y=Vector2.up*((i&2)==0 ? size : -size);
                Quad(p,x,y,Color.white,-2-Mathf.FloorToInt(life));
            }
        }

        void RenderEffects()
        {
            for (int i=effects.Count-1; i>=0; i--)
            {
                var (cue,time)=effects[i];
                if (time<0)
                {
                    time=elapsed;
                    effects[i]=(cue,time);
                }
                Vector2 p=Point(cue.position);
                float age=elapsed-time;
                float duration=cue.kind switch {
                    Signal.Beam when (Hull)cue.value==Hull.Probe=>1f/24,
                    Signal.Beam=>.085f, Signal.Pulse=>.45f, Signal.Warp=>.35f, Signal.Blast=>BlastDuration, _=>.24f
                };
                float t=age/duration;
                if (t>=1) { effects.RemoveAt(i); continue; }
                if (cue.kind==Signal.Blast) Explosion(p,cue.source,age);
                else if (cue.kind==Signal.Tractor)
                {
                    // Show the pull near its target, away from the Avatar's main laser.
                    Vector2 d=cue.line.normalized;
                    float reach=Mathf.Min(55,cue.line.magnitude*.65f);
                    for (int j=0; j<4; j++)
                    {
                        float u=Mathf.Repeat(elapsed*2+j*.25f,1);
                        Vector2 at=p+d*reach*u;
                        Quad(at,Arena.Right(d)*(12-5*u),d*3,Blue*(.65f*(1-u)*(1-t)),6);
                    }
                }
                else if (cue.kind==Signal.Beam)
                {
                    Color c=(Hull)cue.value switch {
                        Hull.Intruder=>Mint, Hull.Stinger or Hull.Dreadnought=>Gold, _=>Blue
                    };
                    if (cue.source!=null)
                    {
                        Transform avatar=models[cue.source];
                        Vector2 f=avatar.up;
                        p=(Vector2)avatar.position+f*cue.source.Stats.Weapons.primary.muzzle;
                        Vector2 end=p+f*cue.line.magnitude;
                        Color laser=new Color(1,.085f,.012f,1-t);
                        Line(p,end,3.3f,laser);
                        Line(p,end,1.2f,new Color(1,.72f,.43f,1-t));
                        Glow(p,5,laser);
                        Glow(end,7,laser);
                        continue;
                    }
                    if ((Hull)cue.value==Hull.Probe)
                    {
                        // Each cue is a real link of the collision path.
                        c=cue.tint switch {
                            1=>new Color(22/31f,23/31f,1), 2=>new Color(6/31f,7/31f,1),
                            3=>new Color(0,0,24/31f), _=>Color.white
                        };
                        Line(p,p+cue.line,1.15f,c);
                        Glow(p+cue.line,2,c);
                        continue;
                    }
                    else if ((Hull)cue.value==Hull.Drone)
                    {
                        var cone=Fleet.Stats[(int)Hull.Drone].Weapons.primary;
                        Vector2 f=cue.line.normalized;
                        for (int j=-6; j<=6; j++)
                        {
                            Vector2 edge=p+Arena.Direction(Arena.Angle(f)+j*cone.spread/6)*cone.range;
                            Line(p,edge,1.8f,new Color(.95f,.07f,.38f,.4f)*(1-t));
                            Glow(edge,5,c*(1-t));
                        }
                    }
                    else
                    {
                        Line(p,p+cue.line,2.2f,c*(1-t));
                        Line(p,p+cue.line,.65f,Color.white*(1-t));
                    }
                    Glow(p+cue.line,7,c*(1-t));
                }
                else if (cue.kind==Signal.Warp || cue.kind==Signal.Pulse)
                    Glow(p,(1.5f-t*.5f)*t*(cue.value>0 ? cue.value : 32),Blue*(1-t),17);
                else
                {
                    const int n=9;
                    float spread=14*(1-(1-t)*(1-t));
                    Glow(p,17,Gold*(1-t));
                    for (int j=0; j<n; j++)
                    {
                        var at=p+Arena.Direction(j*137.5f)*spread*(.18f+j*.82f/n);
                        Glow(at,3*(1-t),Color.Lerp(Color.white,Gold,t)*(1-t));
                    }
                }
            }
        }

        public void Draw(float interpolation, float dt, float endingSeconds=0, float arrivalSeconds=0)
        {
            elapsed+=dt;
            alpha=interpolation;
            outro=endingSeconds;
            arrival=arrivalSeconds;
            Vector2 p=arena.player.At(alpha);
            Vector2 span=arena.Wrap(arena.enemy.At(alpha)-p);
            // Cap at half a world per screen. At the shortest-path flip the
            // two fighters are exactly on opposite edges instead of mid-screen.
            float maximum=arena.Size.y*.25f;
            float desired=Mathf.Max(126, Mathf.Max((Mathf.Abs(span.x)*.59f+58)/cam.aspect,
                Mathf.Abs(span.y)*.62f+58));
            if (arena.Target != null)
                desired=Mathf.Max(164,Mathf.Max((Mathf.Abs(span.x)*.5f+176)/cam.aspect,
                    Mathf.Abs(span.y)*.5f+106));
            float smooth=Mathf.Lerp(cam.orthographicSize,desired,1-Mathf.Exp(-5*dt));
            Vector2 next=p+.5f*span;
            if (outro<BlastDuration || arena.Winner==null)
                cam.orthographicSize=duelSize=Mathf.Min(maximum,dt==0 ? desired : Mathf.Max(desired,smooth));
            else
            {
                // Pan along the same wrapped path that framed the duel.
                float focus=Mathf.SmoothStep(0,1,(outro-BlastDuration)/FocusDuration);
                next+=span*(arena.Winner==arena.player ? -.5f : .5f)*focus;
                cam.orthographicSize=Mathf.Lerp(duelSize,Mathf.Max(36,arena.Winner.radius*4.2f),focus);
            }
            // Either midpoint is valid on the seam. Keep the involuntary
            // half-world switch out of the scrolling starfield.
            travel+=.5f*arena.Wrap((next-center)*2);
            center=next;
            sky.SetVector("_Travel",new Vector4(travel.x,travel.y,0,0));
            // The orbital shader spins the surface on its own tilted axis.
            // Keep the rings behind the fighters as they skim the globe.
            if (arena.Orbit.HasValue) planet.position = (Vector3)Point(arena.gravity) + Vector3.forward * (2 * Arena.GlobeRadius);
            else if (planet) planet.SetPositionAndRotation(Point(arena.gravity),Quaternion.Euler(12,elapsed*5,-17));
            foreach (Body rock in arena.rocks)
            {
                Transform t=models[rock];
                t.gameObject.SetActive(rock.rubble<=0);
                if (rock.rubble>0) continue;
                Place(t,rock);
                t.localScale=Vector3.one*(rock.radius/Arena.RockRadius);
                t.Rotate(rock.angle*.34f,rock.angle*.55f,0,Space.Self);
            }
            vertices.Clear(); uv.Clear(); indices.Clear(); colors.Clear();
            FighterView(arena.player,Blue);
            FighterView(arena.enemy,Gold);
            for (int i=craft.Count-1;i>=0;--i)
            {
                var q=craft[i];
                if (!arena.Finished && q.hp>0) continue;
                if (guards.Remove(q,out var guard)) Object.Destroy(guard.gameObject);
                else
                {
                    Object.Destroy(models[q].gameObject);
                    models.Remove(q);
                }
                craft.RemoveAt(i);
            }
            if (!arena.Finished)
                foreach (var q in arena.shots) RenderShot(q);
            RenderEffects();
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0,uv);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices,0);
        }
    }
}
