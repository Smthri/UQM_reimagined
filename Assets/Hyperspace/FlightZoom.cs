using System;
using System.Collections;
using UQM.SolarSystem;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace UQM.Hyperspace
{
    // The departing camera can be unloaded as soon as we have its last
    // view. Only the flight area crosses the boundary, never the HUD.
    sealed class FlightZoom : IDisposable
    {
        readonly RenderTexture departure;
        readonly Material window;
        RawImage layer;
        Camera view;
        float lens;
        bool inward;
        Action<float> place;

        public FlightZoom(Camera source)
        {
            var shader = Resources.Load<Shader>("FlightZoom");
            if (!shader || !shader.isSupported) return;

            var rect = source.rect;
            var target = source.targetTexture;
            var active = RenderTexture.active;
            departure = RenderTexture.GetTemporary(source.pixelWidth, source.pixelHeight, 24);
            try
            {
                source.targetTexture = departure;
                source.rect = new Rect(0, 0, 1, 1);
                source.Render();
            }
            finally
            {
                source.targetTexture = target;
                source.rect = rect;
                RenderTexture.active = active;
            }
            window = new Material(shader);
        }

        // Called from the destination's Awake, before it can render a frame
        // at the normal flight scale. Keep the simulation and save pose intact.
        public void Bind(Camera camera, FlightHud hud, bool zoomIn, Action<float> onZoom = null)
        {
            view = camera;
            lens = view.orthographicSize;
            inward = zoomIn;
            place = onZoom;
            if (window)
            {
                layer = new GameObject("Departing view", typeof(RectTransform)).AddComponent<RawImage>();
                var rect = layer.rectTransform;
                rect.SetParent(hud.transform, false);
                rect.SetAsFirstSibling();
                rect.anchorMin = view.rect.min;
                rect.anchorMax = view.rect.max;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                layer.raycastTarget = false;
                layer.texture = departure;
                layer.material = window;
            }
            Zoom(0);
        }

        void Zoom(float t)
        {
            // Interpolate magnification logarithmically for even apparent motion.
            float progress = Mathf.SmoothStep(0, 1, t);
            view.orthographicSize = lens * Mathf.Pow(3, (inward ? 1 : -1) * (1 - progress));
            place?.Invoke(progress);
            if (layer && layer.enabled)
            {
                float opening = Mathf.SmoothStep(0, 1, t / .68f);
                layer.enabled = opening < 1;
                window.SetVector("_Zoom", new Vector4(view.aspect, opening, inward ? 1 : -1, 0));
            }
        }

        public IEnumerator Arrive(Action<float> mix)
        {
            if (!view) yield break;
            const float duration = .64f;
            for (float t = 0; t < 1; )
            {
                yield return null;
                // Don't spend the animation on a slow scene activation frame.
                t += Mathf.Min(SceneFade.FrameTime, .05f) / duration;
                Zoom(t);
                mix(Mathf.SmoothStep(0, 1, t * 2));
            }
        }

        public void Dispose()
        {
            if (layer) Object.Destroy(layer.gameObject);
            if (window) Object.Destroy(window);
            if (departure) RenderTexture.ReleaseTemporary(departure);
        }
    }
}
