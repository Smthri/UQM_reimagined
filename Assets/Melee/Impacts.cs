using UnityEngine;

namespace UQM.Melee
{
    // Combat takes place on one plane. Spheres project to circles, and boxes
    // rotate with the ship. Dimensions are in the same units as the imported FBX.
    public static class Impacts
    {
        public const float Fit = .92f;
        readonly struct Shape
        {
            public readonly Vector2 center, half;
            public readonly float radius;
            public Shape(float x,float y,float width,float height,float r)
            {
                center=new Vector2(x,y);
                half=new Vector2(width,height)*(.5f*Fit);
                radius=r*Fit;
            }
            public float Extent(Vector2 axis) => radius + half.x*Mathf.Abs(axis.x) + half.y*Mathf.Abs(axis.y);
        }

        static Shape Box(float x,float y,float width,float height) => new Shape(x,y,width,height,0);
        static Shape Circle(float x,float y,float r) => new Shape(x,y,0,0,r);

        // Measured around each model's pivot, in Hull order. Use a second box
        // on T-shaped ships to keep empty space beside the nose clear.
        static readonly Shape[][] Hulls = {
            new[]{Box(-.5f,4,11,20)},                         // Guardian
            new[]{Circle(-1,.46f,7)},                          // Skiff
            new[]{Circle(.5f,-3.5f,16.8f)},                    // Broodhome
            new[]{Box(0,1.5f,9,37.9f),Box(0,-8,35,9)},        // Avatar
            new[]{Box(.5f,5.5f,6,33.9f),Box(.5f,-7,11,7)},    // Mauler
            new[]{Box(-1,2,12.9f,35)},                        // Cruiser
            new[]{Box(.5f,8,6,28),Box(.5f,.5f,32,12)},        // Avenger
            new[]{Box(-.5f,1.6f,21,37.9f)},                   // Marauder
            new[]{Circle(1,2,14)},                             // Trader
            new[]{Box(.5f,4.8f,6,17.4f),Box(.5f,0,24,6)},     // X-Form
            new[]{Circle(.7f,1,12.3f)},                        // Podship
            new[]{Circle(0,0,11.3f)},                          // Nemesis
            new[]{Box(0,1.5f,6,19.8f),Box(0,-2,27,6)},        // Fury
            new[]{Box(0,1.9f,8,14.6f)},                       // Scout
            new[]{Circle(0,10,12),Circle(0,-10,12)},           // Probe
            new[]{Circle(-.4f,0,11)},                          // Eluder
            new[]{Box(0,-1.4f,13,29.9f)},                     // Blade
            new[]{Box(0,3.6f,6,29.9f),Box(0,-6,16.5f,7.5f)},  // Penetrator
            new[]{Box(0,-.5f,20,21)},                         // Torch
            new[]{Circle(0,.5f,5.9f)},                         // Drone
            new[]{Circle(0,5.1f,14.4f)},                       // Dreadnought
            new[]{Circle(0,1.9f,15.4f)},                       // Jugger
            new[]{Box(0,2.6f,3,17.9f),Box(0,-2,13,7)},        // Intruder
            new[]{Box(0,2.9f,18.9f,12)},                      // Terminator
            new[]{Circle(0,-2.5f,11.8f)},                      // Stinger
            new[]{Box(0,0,11,47),Box(0,-2,25,30)},             // Flagship
            new[]{Box(0,0,262,78), Box(0,0,154,121)}           // Sa-Matra interior
        };
        static readonly Shape[] Blazer={Circle(.5f,0,5.5f)}; // Ignore exhaust.
        static readonly Shape[] YWing={Box(0,.4f,8,24),Box(0,-6,15,9)};
        static Shape[] Parts(Body b) => b is Ship s ?
            (s.alternate ? s.hull==Hull.Guardian ? Blazer : YWing : Hulls[s.BaseIndex]) : null;

        // Older saves used the launch clearance for these mesh projectiles.
        // Their collision radius comes from the weapon that deployed them.
        static float RoundSize(Body b) =>
            b is Shot { type: Round.Fighter or Round.Dogi or Round.Satellite, owner: not null } q
                ? q.Definition.radius : b.radius;

        public static float Radius(Body b) => Fit*RoundSize(b);

        static Vector2 Orientation(Body b) => b is Ship {hull: Hull.Probe} && b.arena!=null
            ? Arena.Direction(b.arena.ProbeAngle(1)) : b.Forward;

        static Vector2 Local(Vector2 p,Vector2 f) =>
            new Vector2(Vector2.Dot(p,Arena.Right(f)),Vector2.Dot(p,f));
        static Vector2 World(Vector2 p,Vector2 f) => Arena.Right(f)*p.x+f*p.y;

        // Earliest fraction of a beam or relative projectile path. Check the
        // rounded corners separately so a near miss cannot hit an empty corner.
        public static float Trace(Body b,Vector2 start,Vector2 path,float radius)
        {
            var shapes=Parts(b);
            if (shapes==null) return RayCircle(start,path,Radius(b)+radius);
            Vector2 f=Orientation(b);
            start=Local(start,f);
            path=Local(path,f);
            float first=float.PositiveInfinity;
            foreach (var shape in shapes)
            {
                var p=start-shape.center;
                if (shape.radius>0)
                {
                    first=Mathf.Min(first,RayCircle(p,path,shape.radius+radius));
                    continue;
                }
                float enter=0, exit=1;
                Vector2 h=shape.half;
                if (!Clip(p.x,path.x,h.x+radius,ref enter,ref exit) ||
                    !Clip(p.y,path.y,h.y+radius,ref enter,ref exit)) continue;
                var at=p+path*enter;
                if (Mathf.Abs(at.x)>h.x && Mathf.Abs(at.y)>h.y)
                {
                    var corner=new Vector2(Mathf.Sign(at.x)*h.x,Mathf.Sign(at.y)*h.y);
                    enter=RayCircle(p-corner,path,radius);
                }
                first=Mathf.Min(first,enter);
            }
            return first;
        }

        static float RayCircle(Vector2 p,Vector2 path,float radius)
        {
            float c=p.sqrMagnitude-radius*radius;
            if (c<=0) return 0;
            float b=Vector2.Dot(p,path);
            if (b>=0) return float.PositiveInfinity;
            float disc=b*b-path.sqrMagnitude*c;
            if (disc<0) return float.PositiveInfinity;
            float t=c/(-b+Mathf.Sqrt(disc));
            return t<=1 ? t : float.PositiveInfinity;
        }

        internal static bool Clip(float p,float v,float h,ref float enter,ref float exit)
        {
            if (Mathf.Abs(v)<.00001f) return Mathf.Abs(p)<=h;
            float a=(-h-p)/v, b=(h-p)/v;
            enter=Mathf.Max(enter,Mathf.Min(a,b));
            exit=Mathf.Min(exit,Mathf.Max(a,b));
            return enter<=exit;
        }

        // Find the deepest contact once per pair. A two-part hull still takes
        // just one impact and receives just one separation impulse.
        public static bool Contact(Body a,Body b,out Vector2 normal,out float depth)
        {
            normal=default;
            depth=0;
            var delta=a.arena.Delta(a,b);
            // Even the largest pair of hulls fits inside 80 combat units.
            if (delta.sqrMagnitude>80*80) return false;
            var aa=Parts(a);
            var bb=Parts(b);
            Vector2 fa=Orientation(a), fb=Orientation(b);
            for (int i=0; i<(aa?.Length ?? 1); i++)
            for (int j=0; j<(bb?.Length ?? 1); j++)
            {
                var x=aa==null ? Circle(0,0,RoundSize(a)) : aa[i];
                var y=bb==null ? Circle(0,0,RoundSize(b)) : bb[j];
                Vector2 d=delta+World(y.center,fb)-World(x.center,fa);
                float overlap=float.PositiveInfinity;
                Vector2 n=default;
                // Test face normals, plus the nearest corner for a circle and box.
                bool Axis(Vector2 axis)
                {
                    float offset=Vector2.Dot(d,axis);
                    float gap=x.Extent(Local(axis,fa))+y.Extent(Local(axis,fb))-Mathf.Abs(offset);
                    if (gap<overlap) { overlap=gap; n=offset<0 ? -axis : axis; }
                    return gap>0;
                }
                if (x.radius==0 && (!Axis(fa) || !Axis(Arena.Right(fa)))) continue;
                if (y.radius==0 && (!Axis(fb) || !Axis(Arena.Right(fb)))) continue;
                if (x.radius>0 || y.radius>0)
                {
                    var f=x.radius>0 ? fb : fa;
                    var h=x.radius>0 ? y.half : x.half;
                    var p=Local(d,f);
                    var v=World(p-Vector2.Max(-h,Vector2.Min(p,h)),f);
                    if (v.sqrMagnitude>.000001f) Axis(v.normalized);
                    else if (x.radius>0 && y.radius>0) Axis(Vector2.up);
                }
                if (overlap>depth) { depth=overlap; normal=n; }
            }
            return depth>0;
        }
    }
}
