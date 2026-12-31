using System;
using System.Collections;
using UQM.Title;
using UnityEngine;
using UnityEngine.UI;

namespace UQM.SolarSystem
{
    public sealed partial class SolarSystemScene
    {
        IEnumerator Warp(Image curtain, Action<float> mix)
        {
            // A boundary crossing starts inside Fly. Let Tick finish placing
            // the hull and camera before taking over the view.
            yield return null;
            while (PauseMenu.Blocked) yield return null;
            var shader = Resources.Load<Shader>("HyperspaceWarp");
            var start = View.transform.position;
            var target = new Vector3(Ship.position.x, Ship.position.y, start.z);
            float lens = View.orthographicSize;
            var hull = Ship.localScale;
            hud.BeginWarp();
            selection.Show(default, 0, 0);
            hover.Show(default, 0, 0);
            var sound = gameObject.AddComponent<AudioSource>();
            sound.PlayOneShot(Resources.Load<AudioClip>("Audio/skiff/01 secondary"), .55f * TitleSettings.Current.EffectsVolume);

            var warp = shader && shader.isSupported ? new Material(shader) : null;
            if (warp)
            {
                curtain.material = warp;
                curtain.color = Color.white;
            }
            try
            {
                const float duration = .9f;
                for (float t = 0; t < 1; )
                {
                    while (PauseMenu.Blocked) yield return null;
                    float dt = SceneFade.FrameTime;
                    float focus = Mathf.SmoothStep(0, 1, t / .52f);
                    View.transform.position = Vector3.Lerp(start, target, focus);
                    View.orthographicSize = Mathf.Lerp(lens, hull.y * 4, focus);
                    system.Background(View.transform.position);

                    // Collapse the fitted 3D model into the vanishing point.
                    exhaust.SetThrust(1, dt);
                    Ship.localScale = hull * Mathf.SmoothStep(1, 0, Mathf.InverseLerp(.54f, .72f, t));
                    if (warp)
                    {
                        var origin = View.WorldToScreenPoint(Ship.position);
                        warp.SetVector("_Warp", new Vector4(origin.x / Screen.width, origin.y / Screen.height,
                            (float)Screen.width / Screen.height, t));
                        warp.SetFloat("_ViewWidth", View.rect.width);
                    }
                    mix(Mathf.SmoothStep(1, 0, Mathf.InverseLerp(.7f, 1, t)));
                    yield return null;
                    t += dt / duration;
                }
                while (PauseMenu.Blocked) yield return null;
                mix(0);
            }
            finally
            {
                curtain.material = null;
                curtain.color = Color.clear;
                Destroy(warp);
            }
        }
    }
}
