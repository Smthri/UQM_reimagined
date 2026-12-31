using UnityEngine;

namespace UQM.Melee
{
    sealed partial class SpaceView
    {
        public const float ArrivalDuration=1.35f;
        float arrival;

        // The arena already holds the starting positions. Fly the models in
        // camera space so crossing the edge never wraps or moves the camera.
        void FlyIn(Transform model,Ship ship,Color tint)
        {
            float u=arrival/ArrivalDuration;
            float distance=u*u;
            Vector2 end=model.position;
            float side=ship==arena.player ? -1 : 1;
            float height=cam.orthographicSize;
            float margin=ship.radius+5;
            if (ship.hull==Hull.Avatar)
            {
                var satellite=ship.Stats.Weapons.auxiliary;
                margin=satellite.muzzle+satellite.radius;
            }
            Vector2 start=arena.Target==null
                ? new Vector2(side*(height*cam.aspect+margin),side*height*.88f)
                : Vector2.down*(height+margin);

            // A quadratic arc with its final tangent along the battle heading.
            // Squaring remaining time brings the ship smoothly to rest.
            Vector2 aft=-ship.Forward*(arena.Target==null ? .65f*Mathf.Abs(start.x-end.x) : end.y-start.y);
            Vector2 bend=start-end-aft;
            Vector2 p=end+distance*(aft+distance*bend);
            Vector2 course=-(aft+2*distance*bend).normalized;
            float heading=Arena.Angle(course);
            float turn=Mathf.DeltaAngle(heading,ship.angle);
            float bank=Mathf.Clamp(turn,-Ship.MaxBank,Ship.MaxBank)*Mathf.Sin(u*Mathf.PI);
            var rotation=ship.hull==Hull.Probe
                ? Quaternion.Euler(0,0,arena.ProbeAngle(alpha)+270*arrival)
                : Quaternion.Euler(0,0,heading)*Quaternion.AngleAxis(bank,Vector3.up);
            model.SetPositionAndRotation(p,rotation);

            // Cut the burn as the pilot levels out. All flicker and particles
            // follow the saved flight time, including across pause and load.
            float burn=Mathf.SmoothStep(0,1,u/.68f);
            Vector2 right=Arena.Right(course);
            var (stern,lateral,spread)=Drives(ship.hull);
            Vector2 engine=p-course*stern+right*lateral;
            float width=Mathf.Clamp(ship.radius*.44f,4,7);
            float length=(26+106*burn)*(.96f+.04f*Mathf.Sin(arrival*53+side));
            if (spread>0)
            {
                Vector2 offset=right*(spread*Mathf.Cos(bank*Mathf.Deg2Rad));
                Jet(engine-offset,course,width*.72f,length,tint,burn);
                Jet(engine+offset,course,width*.72f,length,tint,burn);
            }
            else Jet(engine,course,width,length,tint,burn);

            // Short streaks break away from the continuous exhaust plume.
            for (int i=0;i<14;i++)
            {
                float age=Mathf.Repeat(i*.618f-arrival*(1.7f+.13f*i),1);
                float drift=Mathf.Sin(i*17+side)*(spread+width*(1+age*2));
                Vector2 spark=engine+right*drift-course*(age*length);
                Quad(spark,right*1.3f,course*(3+burn*(i%5)*3),tint*(burn*(1-age)),-1);
            }
        }

        void Jet(Vector2 nozzle,Vector2 course,float width,float length,Color tint,float burn)
        {
            Vector2 tail=-course*(length*.5f);
            tint.a=burn;
            Quad(nozzle+tail,Arena.Right(course)*(width*2),tail,tint,32);
            Glow(nozzle,width*4,tint);
            Glow(nozzle,width,Color.white*burn);
        }

        // Aft distance, lateral center and half-spacing in the Blender models'
        // combat pixels. Group closely spaced outlets into one luminous plume.
        static (float stern,float center,float spread) Drives(Hull hull) => hull switch {
            Hull.Guardian => (6.3f,-.5f,3.1f),
            Hull.Skiff => (6.5f,-1,0),
            Hull.Broodhome => (17.7f,.5f,0),
            Hull.Avatar => (16.5f,0,3.6f),
            Hull.Mauler => (11.5f,.5f,0),
            Hull.Cruiser => (15.5f,-1,5.5f),
            Hull.Avenger or Hull.DamagedAvenger => (8.1f,.5f,6),
            Hull.Marauder => (12.2f,-.5f,7),
            Hull.Trader => (13.4f,1,3),
            Hull.XForm => (4,.5f,0),
            Hull.Podship => (11.4f,.5f,0),
            Hull.Nemesis => (7.6f,0,3),
            Hull.Fury => (8.4f,0,0),
            Hull.Scout => (5.5f,0,0),
            Hull.Probe => (13.3f,0,0),
            Hull.Eluder => (9.6f,-.5f,11.5f),
            Hull.Blade => (14.6f,0,0),
            Hull.Penetrator => (11.4f,0,7.9f),
            Hull.Torch => (9,0,0),
            Hull.Drone => (4.6f,0,4.2f),
            Hull.Dreadnought => (11.5f,0,0),
            Hull.Jugger => (13.6f,0,0),
            Hull.Intruder => (3.5f,0,0),
            Hull.Terminator => (3.6f,0,0),
            Hull.Stinger => (14.5f,0,0),
            Hull.Flagship => (23.3f,0,0),
            _ => default
        };
    }
}
