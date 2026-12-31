using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UQM.SolarSystem
{
    /// <summary>One reusable orbit marker. The parent stays at unit scale in the chart.</summary>
    public sealed class PlanetHalo : IDisposable
    {
        readonly GameObject card;
        readonly Material light;

        public PlanetHalo(Transform parent, bool trader = false)
        {
            card = Object.Instantiate(Resources.Load<GameObject>("Celestial/Aura"), parent, false);
            card.name = trader ? "Melnorme halo" : "Planet halo";
            light = new Material(Resources.Load<Shader>("Celestial/PlanetHalo"));
            if (trader) light.SetFloat("_Trader", 1);
            card.GetComponentInChildren<MeshRenderer>().sharedMaterial = light;
            card.SetActive(false);
        }

        // Diameter includes the target's full silhouette and current zoom.
        public void Show(Vector2 position, float diameter, float intensity)
        {
            bool visible = intensity > 0 && diameter > 0;
            if (visible != card.activeSelf) card.SetActive(visible);
            if (!visible) return;

            // Behind the ship and moons, ahead of the planet's equatorial rings.
            card.transform.position = new Vector3(position.x, position.y, -2);
            card.transform.localScale = Vector3.one * diameter;
            light.SetFloat("_Intensity", Mathf.Clamp01(intensity));
        }

        // The trader's golden ring is a separate target outside the cyan
        // navigation marker. Match its screen-space radius in PlanetHalo.shader.
        public bool ContainsRing(Camera view, Vector2 screen)
        {
            if (!card.activeSelf) return false;
            float scale = Mathf.Clamp(view.pixelHeight / 900f, 1, 2.5f);
            float radius = card.transform.localScale.x * view.pixelHeight / (4 * view.orthographicSize);
            float ring = radius * 1.12f + 12 * scale;
            float distance = Vector2.Distance(screen, view.WorldToScreenPoint(card.transform.position));
            return Mathf.Abs(distance - ring) <= 6 * scale;
        }

        public void Dispose()
        {
            Object.Destroy(card);
            Object.Destroy(light);
        }
    }
}
