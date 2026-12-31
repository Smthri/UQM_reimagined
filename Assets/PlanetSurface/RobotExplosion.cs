using UnityEngine;

namespace UQM.PlanetSurface
{
    // Use the Super Melee atlas and its 24 Hz cadence. Each flash has a
    // separate frame counter so close hits and the lander's blast can overlap.
    public sealed class RobotExplosion : MonoBehaviour
    {
        MaterialPropertyBlock properties;
        MeshRenderer sprite;
        float elapsed;

        internal static void Play(Transform robot, Material effects)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "Robot explosion";
            Destroy(quad.GetComponent<Collider>());
            quad.transform.SetParent(robot,false);
            quad.transform.localPosition = Vector3.back;
            quad.transform.rotation = Quaternion.identity;
            quad.transform.localScale = Vector3.one * 1.8f;
            var flash = quad.AddComponent<RobotExplosion>();
            flash.sprite = quad.GetComponent<MeshRenderer>();
            flash.sprite.sharedMaterial = effects;
            flash.sprite.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            flash.properties = new MaterialPropertyBlock();
            flash.properties.SetFloat("_Blast",1);
            flash.Frame(0);
        }

        void Frame(int index)
        {
            properties.SetFloat("_Frame",index);
            sprite.SetPropertyBlock(properties);
        }

        void Update()
        {
            if (PauseMenu.Blocked) return;
            elapsed += GameplayTime.Delta;
            int frame = Mathf.FloorToInt(elapsed * 24);
            if (frame >= 9) Destroy(gameObject);
            else Frame(frame);
        }
    }
}
