using UQM.Melee;
using UnityEngine;

namespace UQM.SolarSystem
{
    // The deployment card needs one snapshot. The combat card retains its
    // camera and model so a hit only updates the lights and redraws the card.
    internal sealed class SaMatraPortrait : System.IDisposable
    {
        readonly GameObject stage;
        readonly SaMatraShields shields;
        readonly Camera camera;
        readonly Fortress target;
        int picturedHealth = -1;

        internal SaMatraPortrait(RenderTexture image, Fortress target)
        {
            this.target = target;
            stage = new GameObject("Sa-Matra portrait");
            stage.transform.position = Vector3.back * 600;
            var model = CelestialArt.CreatePlanet(stage.transform,254,0);
            model.transform.localScale *= Fortress.Diameter;
            shields = model.GetComponentInChildren<SaMatraShields>();
            // Leave room above and below the 2:1 shell for the raised pods.
            camera = FlagshipStatus.PortraitCamera(stage.transform,image,Fortress.Diameter * .6f,false);
            stage.SetActive(false);
        }

        internal void Refresh()
        {
            if (picturedHealth == target.Health && camera.targetTexture.IsCreated()) return;
            shields.Display(target,flash:false);
            stage.SetActive(true);
            try
            {
                camera.Render();
                picturedHealth = target.Health;
            }
            finally { stage.SetActive(false); }
        }

        public void Dispose()
        {
            if (camera) camera.targetTexture = null;
            if (stage) Object.Destroy(stage);
        }
    }
}
