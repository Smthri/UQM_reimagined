using UQM.PlanetSurface;
using UQM.SolarSystem;
using UnityEngine;

namespace UQM.Starbase
{
    static class OutfitArt
    {
        public static Rect Tile(int id) => new((id % 4) * .25f, (id / 4) * .25f, .25f, .25f);

        // All fourteen store models share a cached sheet. Only the fitted
        // tank close-up needs a separate render when its fuel changes.
        public static void DrawParts(RenderTexture target, LanderUpgrade upgrades, bool bomb)
        {
            FlagshipStatus.Render(target, stage => {
                for (int id = 0; id < 14; ++id)
                {
                    var part = id != 0 ? FlagshipModel.CreatePart(stage.transform,id) :
                        bomb ? FlagshipModel.CreateBomb(stage.transform) : SurfaceModels.Lander(stage.transform).transform;
                    if (id == 0 && !bomb) SurfaceModels.Equip(part,upgrades);
                    Place(part,id,(Tile(id).center - Vector2.one * .5f) * 40);
                }
            },40,transparent:true);
        }

        public static void DrawTank(RenderTexture target, Supplies ship, int slot)
        {
            FlagshipStatus.Render(target, stage => {
                int id = (int)ship.ModuleSlots[slot];
                var part = FlagshipModel.CreatePart(stage.transform,id);
                FlagshipModel.ShowFuel(part,ship,slot);
                Place(part,id,Vector2.zero);
            },10,transparent:true);
        }

        static void Place(Transform part, int id, Vector2 center)
        {
            // The nozzles share a single mesh across the width of the ship.
            // Foreshorten that gap for a close-up of both.
            part.localRotation = id is 1 or 2
                ? Quaternion.Euler(0,85,-35)
                : Quaternion.Euler(24, -14, id == 0 ? -27 : -19);

            var renderers = part.GetComponentsInChildren<Renderer>();
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            float scale = 9.6f / Mathf.Max(bounds.size.x,bounds.size.y);
            part.localScale *= scale;
            part.localPosition = (Vector3)center - (bounds.center-part.parent.position) * scale;
        }
    }
}
