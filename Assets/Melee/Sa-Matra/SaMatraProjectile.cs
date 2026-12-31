using UnityEngine;

namespace UQM.Melee
{
    // The mesh and its luminous field share one clock. A prefab on its own
    // loops in the shader. In combat the saved shot owns the animation time.
    [DisallowMultipleComponent]
    public sealed class SaMatraProjectile : MonoBehaviour
    {
        [SerializeField] MeshRenderer body, field;
        MaterialPropertyBlock properties;
        float lastTravel = -1, lastHeading, curvature;

        internal void Display(Shot shot, Vector2 position, float alpha)
        {
            float heading = Mathf.LerpAngle(shot.oldAngle,shot.angle,alpha);
            // Keep launches visible over the raised central hull.
            transform.SetPositionAndRotation(new Vector3(position.x,position.y,-44),
                Quaternion.Euler(0,0,heading));

            double lag = (1-alpha)*Arena.Frame;
            float age = Mathf.Max(0,(float)((shot.age-lag)/24));
            float cooldown = shot.cooldown > 0
                ? Mathf.Clamp01((float)((shot.cooldown+lag)/shot.Definition.period)) : 0;
            float speed = shot.speed/shot.radius;
            float travel = age*speed;
            if (shot.type == Round.Comet && speed > 0)
            {
                // A six-radius wake takes time to straighten. Average the
                // change of course over two radii, independent of camera
                // motion and wrap seams. Seed from the saved turn on load.
                if (lastTravel < 0)
                    curvature = Mathf.DeltaAngle(shot.oldAngle,shot.angle)*Mathf.Deg2Rad/(speed*Arena.Step);
                else if (travel > lastTravel)
                {
                    float distance = travel-lastTravel;
                    float bend = Mathf.DeltaAngle(lastHeading,heading)*Mathf.Deg2Rad/distance;
                    curvature = Mathf.Lerp(curvature,bend,1-Mathf.Exp(-distance*.5f));
                }
                lastTravel = travel;
                lastHeading = heading;
            }
            properties ??= new MaterialPropertyBlock();
            properties.SetVector("_Flight",new Vector4(age,cooldown,travel,curvature));
            body.SetPropertyBlock(properties);
            field.SetPropertyBlock(properties);
        }
    }
}
