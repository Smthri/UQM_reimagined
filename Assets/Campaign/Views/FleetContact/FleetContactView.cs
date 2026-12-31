using UQM.Melee;
using UQM.SolarSystem;
using UnityEngine;

namespace UQM.Campaign
{
    // One scene-owned instance per group. Its transform follows simulation
    // coordinates and never owns flight orders, crew or quest progress.
    [DisallowMultipleComponent]
    public sealed class FleetContactView : MonoBehaviour
    {
        [Header("Interplanetary flight")]
        [SerializeField, Min(.01f)] float relativeDiameter = .78f;
        [SerializeField, Min(.01f)] float guardDiameterLimit = 2.9f;
        [SerializeField] float systemDepth = -7;
        [Header("HyperSpace")]
        [SerializeField] Renderer wake;
        [SerializeField] Color unknownTint = new Color32(245,148,112,255);
        [SerializeField, Min(.01f)] float hyperDiameter = 29;
        [SerializeField] float hyperDepth = -30;

        Transform model;
        Vector3 unitScale;
        public AlienRegion FleetRegion { get; private set; }
        public float HyperDiameter => hyperDiameter;

        public float SystemDiameter(float flagshipDiameter, bool guarding)
        {
            float diameter = flagshipDiameter * relativeDiameter;
            return guarding ? Mathf.Min(guardDiameterLimit,diameter) : diameter;
        }

        public FleetContactView Spawn(Transform parent, AlienRegion fleet, bool hyperspace = false, bool known = false)
        {
            var view = Instantiate(this,parent,false);
            view.Bind(fleet,hyperspace,known);
            return view;
        }

        void Bind(AlienRegion fleet, bool hyperspace, bool known)
        {
            FleetRegion = fleet;
            if (fleet.Race == FleetId.EarthProbe)
            {
                name = fleet.Name;
                model = CelestialArt.CreateDrone(transform);
            }
            else
            {
                var stats = Fleet.StatsFor(fleet.Hull);
                name = stats.Name;
                model = Models.Create(stats.Key,transform).transform;
            }
            var parts = model.GetComponentsInChildren<Renderer>();
            var bounds = parts[0].bounds;
            foreach (var part in parts) bounds.Encapsulate(part.bounds);
            unitScale = model.localScale / Mathf.Max(bounds.size.x,bounds.size.y);
            wake.gameObject.SetActive(hyperspace);
            if (!hyperspace) return;
            model.localScale = unitScale * hyperDiameter;
            var tint = new MaterialPropertyBlock();
            tint.SetColor("_Tint",known ? fleet.Color : unknownTint);
            wake.SetPropertyBlock(tint);
        }

        public void Place(Vector2 position, float heading, float diameter)
        {
            model.localScale = unitScale * diameter;
            Pose(position,heading,systemDepth);
        }

        public void PlaceInHyperSpace(Vector2 position, float heading, bool visible)
        {
            gameObject.SetActive(visible);
            Pose(position,heading,hyperDepth);
        }

        void Pose(Vector2 position, float heading, float depth) =>
            transform.SetPositionAndRotation(new Vector3(position.x,position.y,depth),Quaternion.Euler(0,0,heading));

        public void Retire()
        {
            gameObject.SetActive(false);
            Destroy(gameObject);
        }
    }
}
