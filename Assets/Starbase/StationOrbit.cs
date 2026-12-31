using UQM.SolarSystem;
using UnityEngine;

namespace UQM.Starbase
{
    // Frame the rotating station against the limb of shielded Earth as in
    // ui/starbase-000. Both views share the solar system's live 3D models.
    sealed class StationOrbit : MonoBehaviour
    {
        Camera view;
        Material sky;

        public static void Create()
        {
            var stage = new GameObject("Earth orbit").AddComponent<StationOrbit>();
            stage.view = Camera.main;
            stage.LateUpdate();
            var space = GameObject.CreatePrimitive(PrimitiveType.Quad);
            space.name = "Star field";
            Destroy(space.GetComponent<Collider>());
            space.transform.SetParent(stage.transform,false);
            space.transform.position = Vector3.forward * 200;
            space.GetComponent<Renderer>().sharedMaterial = stage.sky = new Material(Resources.Load<Shader>("DeepSpace"));

            var earth = CelestialArt.CreatePlanet(stage.transform,42,0,true,"Earth").transform;
            // The slave shield fills the close view with red light. Keep
            // the regular atlas and the in-system globe's normal contrast.
            var globe = earth.Find("Globe").GetComponentInChildren<MeshRenderer>();
            var paint = new MaterialPropertyBlock();
            globe.GetPropertyBlock(paint);
            paint.SetFloat("_Shield",1.9f);
            globe.SetPropertyBlock(paint);
            earth.localScale *= 16;
            earth.position = new Vector3(-9.5f,7,30);
            var baseModel = FlagshipModel.CreateStarbase(stage.transform).transform;
            baseModel.localScale *= 9.2f;
            baseModel.localPosition = new Vector3(1,0,0);
        }

        void LateUpdate() => view.orthographicSize = Mathf.Max(5.625f,10/view.aspect);

        void OnDestroy()
        {
            if (sky) Destroy(sky);
        }
    }
}
