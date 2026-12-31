using UQM.PlanetSurface;
using UQM.SolarSystem;
using UnityEngine;

namespace UQM.Title
{
    // The whole opening, including the reverse shot through the escape pod
    // window, shares the same fitted flagship, capture arms and open bastion.
    sealed class SaMatraDocking : MonoBehaviour
    {
        [SerializeField] Camera lens;
        [SerializeField] Transform berth, carrier, pod;
        [SerializeField] Transform exhaust, ejection, booster;
        [SerializeField] MeshRenderer upperClamp, lowerClamp, window;

        RenderTexture picture;
        MaterialPropertyBlock properties;
        float grip = -1;

        internal RenderTexture Begin(Supplies ship)
        {
            // The dialogue scene is still loaded behind the transmission curtain.
            transform.position = Vector3.back * 4000;
            FlagshipModel.Create(carrier,ship);
            properties = new MaterialPropertyBlock();
            picture = new RenderTexture(1600,1000,24) {
                name = "Sa-Matra docking", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
            };
            lens.targetTexture = picture;
            lens.aspect = (float)picture.width / picture.height;
            lens.enabled = true;
            return picture;
        }

        // Evaluate from the film clock, including a direct jump to victory2.
        // No physics or animation state needs to catch up after an advance.
        internal float Show(OutroFilm film, float time)
        {
            float turn = Ease(film.turn,film.docked,time);
            float closed = Ease(film.docked-.08f,film.docked+.52f,time);
            if (grip < 1 || closed < 1) Approach(film,time,turn);
            if (grip != closed) Capture(closed);
            if (time >= film.explosion)
            {
                if (!window.enabled)
                {
                    window.enabled = true;
                    pod.gameObject.SetActive(false);
                    ejection.gameObject.SetActive(false);
                }
                Retreat(time-film.explosion);
                return Mathf.InverseLerp(film.story-.9f,film.story-.1f,time);
            }

            window.enabled = false;
            float launch = Mathf.InverseLerp(film.launch,film.departure,time);
            float flash = Ease(-.12f,.03f,time-film.launch) * (1-Ease(.06f,.37f,time-film.launch));
            Plume(ejection,.72f*flash);
            pod.gameObject.SetActive(time >= film.launch);
            if (time >= film.launch) Eject(launch);
            TrackShip(film,time,turn,launch);
            return Mathf.InverseLerp(film.explosion-.5f,film.explosion-.1f,time);
        }

        static float Ease(float from, float to, float time) =>
            Mathf.SmoothStep(0,1,Mathf.InverseLerp(from,to,time));

        void Approach(OutroFilm film, float time, float turn)
        {
            float fly = Mathf.InverseLerp(film.entry,film.turn,time);
            float coast = 1-(1-fly)*(1-fly);
            float bank = Mathf.Sin(turn*Mathf.PI);
            // As in victory1 the bow turns clockwise from up through right
            // and down to face left. Stay above the jaws until aligned.
            var start = new Vector3(-1.6f,-4.85f,-5.9f);
            var gate = new Vector3(-.18f,-1.68f,-2.94f);
            carrier.localPosition = Vector3.Lerp(start,gate,coast)*(1-turn) +
                new Vector3(.35f,-.26f,-.47f)*bank;
            carrier.localRotation = Quaternion.AngleAxis(-270*turn,Vector3.forward) *
                Quaternion.Euler(27*(1-turn),-46*bank+13*(1-coast),0);
            Plume(exhaust,1-Ease(film.turn-.88f,film.turn+.65f,time));
        }

        void Capture(float closed)
        {
            grip = closed;
            upperClamp.transform.localPosition = Vector3.up * (.34f*(1-closed));
            lowerClamp.transform.localPosition = -upperClamp.transform.localPosition;
            properties.SetFloat("_Unlatched",1-Ease(.91f,1,closed));
            upperClamp.SetPropertyBlock(properties);
            lowerClamp.SetPropertyBlock(properties);
            properties.Clear();
        }

        static void Plume(Transform source, float strength)
        {
            source.gameObject.SetActive(strength > 0);
            if (strength > 0) source.localScale = Vector3.one*strength;
        }

        void Eject(float t)
        {
            // Lift from the bow blister before firing the motor. Perspective
            // alone enlarges the constant-size capsule on the way past us.
            float lift = Ease(0,.21f,t);
            float burn = t*t;
            float depth = -.17f+.67f*lift+2.35f*burn;
            float drift = Ease(0,.69f,t);
            pod.localPosition = new Vector3(-.95f+.17f*lift+.14f*drift+1.93f*burn*burn*t,
                -.4f*depth-1.47f*drift, -depth);
            pod.localRotation = Quaternion.Euler(18-42*t,44-46*burn,-23+13*t);
            Plume(booster,Ease(.16f,.38f,t));
        }

        void TrackShip(OutroFilm film, float time, float turn, float launch)
        {
            float approach = Ease(0,film.turn,time);
            float close = Ease(film.docked-.48f,film.launch+.78f,time);
            float follow = Ease(0,.69f,launch);
            var focus = Vector3.Lerp(new Vector3(0,-.52f,0),new Vector3(.4f,-1.15f,-1.8f),approach);
            var eye = Vector3.Lerp(new Vector3(-2.1f,-5.25f,-10.35f),new Vector3(-1.25f,-5.7f,-9),approach);
            Vector3 target = berth.localPosition;
            eye = Vector3.Lerp(eye,target+new Vector3(1.44f,-3.35f,-3.6f),turn);
            eye += close*new Vector3(-.7f,.63f,.35f);
            focus = Vector3.Lerp(focus,target+Vector3.up*(.33f-.13f*close),turn);
            eye = Vector3.Lerp(eye,target+new Vector3(.12f,-2.96f,-3.59f),follow);
            focus = Vector3.Lerp(focus,target+new Vector3(.16f,-.86f,0),follow);
            Frame(eye,focus,39-5*turn+1.5f*follow,4-8*turn+4*follow);
        }

        void Retreat(float seconds)
        {
            // The countdown runs for ten seconds, followed by the original
            // two-second hold at zero before the light reaches the window.
            float t = Mathf.Min(seconds,6.5f);
            float distance = 1+t*(1.75f+t*(1.65f+.36f*t));
            var focus = new Vector3(.9f,0,-.5f);
            Frame(focus+new Vector3(-7.7f,-6.3f,-9.1f)*distance,focus,42,
                -10+Ease(0,4,t)*8+Ease(0,12,seconds)*2);
            properties.SetFloat("_Seconds",seconds);
            window.SetPropertyBlock(properties);
        }

        void Frame(Vector3 eye, Vector3 focus, float fov, float roll)
        {
            lens.transform.SetLocalPositionAndRotation(eye,
                Quaternion.LookRotation(focus-eye)*Quaternion.AngleAxis(roll,Vector3.forward));
            lens.fieldOfView = fov;
        }

        void OnDestroy()
        {
            if (lens) lens.targetTexture = null;
            if (picture) Destroy(picture);
        }
    }
}
