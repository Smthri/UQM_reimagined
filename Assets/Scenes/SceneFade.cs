using System;
using System.Collections;
using UQM.Hyperspace;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace UQM
{
    // Keep input and audio under one owner across scene activation, even
    // when the outgoing scene is unloaded along with all its coroutines.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class SceneFade : MonoBehaviour
    {
        static SceneFade current;
        IEnumerator departureAnimation;
        FlightZoom arrival;
        float volume;
        public static bool Busy => current;
        internal static bool Departing => current && current.departureAnimation != null;
        internal static FlightZoom Arrival => current ? current.arrival : null;
        internal static float FrameTime => PauseMenu.Blocked ? 0 :
            Time.captureDeltaTime > 0 ? Time.captureDeltaTime : Time.unscaledDeltaTime;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetState() => current = null;

        internal static Image Curtain(string name, bool black)
        {
            var overlay = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            DontDestroyOnLoad(overlay);
            var canvas = overlay.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;
            var curtain = overlay.AddComponent<Image>();
            curtain.color = black ? Color.black : Color.clear;
            return curtain;
        }

        internal static IEnumerator Fade(Image curtain, bool toBlack, Action<float> mix, float duration = .32f)
        {
            for (float t = 0; t < 1; t += FrameTime / duration)
            {
                float gain = Mathf.SmoothStep(0, 1, toBlack ? 1 - t : t);
                curtain.color = new Color(0, 0, 0, 1 - gain);
                mix(gain);
                yield return null;
            }
            curtain.color = toBlack ? Color.black : Color.clear;
            mix(toBlack ? 0 : 1);
        }

        internal static void Load(string scene, LoadSceneMode mode = LoadSceneMode.Single, bool fromBlack = false)
            => Change(() => SceneManager.LoadSceneAsync(scene, mode), fromBlack);

        internal static void Travel(string scene, Camera view, Departure departure)
            => Begin(() => SceneManager.LoadSceneAsync(scene), false, view, departure);

        internal delegate IEnumerator Departure(Image curtain, Action<float> mix);

        // The departure is a playable scene's animation. It can be abandoned
        // right up to the point where Unity starts the async scene operation.
        internal static void CancelDeparture()
        {
            if (!Departing) return;
            var fade = current;
            fade.StopAllCoroutines();
            (fade.departureAnimation as IDisposable)?.Dispose();
            fade.Finish();
        }

        void Finish()
        {
            if (current != this) return;
            AudioListener.volume = volume;
            current = null;
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        internal static void Change(Func<AsyncOperation> swap, bool fromBlack = false)
            => Begin(swap, fromBlack, null, null);

        static void Begin(Func<AsyncOperation> swap, bool fromBlack, Camera view, Departure departure)
        {
            if (Busy) return;
            var curtain = Curtain("Scene fade", fromBlack);
            current = curtain.gameObject.AddComponent<SceneFade>();
            current.StartCoroutine(current.Run(curtain, swap, fromBlack, view, departure));
        }

        IEnumerator Run(Image curtain, Func<AsyncOperation> swap, bool fromBlack, Camera view, Departure departure)
        {
            volume = AudioListener.volume;
            void Mix(float gain) => AudioListener.volume = volume * gain;
            try
            {
                if (view)
                {
                    if (departure != null)
                    {
                        departureAnimation = departure(curtain, Mix);
                        yield return departureAnimation;
                        departureAnimation = null;
                    }
                    Mix(0);
                    using var zoom = arrival = new FlightZoom(view);
                    yield return swap();
                    yield return zoom.Arrive(Mix);
                    yield break;
                }
                if (fromBlack) Mix(0);
                else yield return Fade(curtain, true, Mix);
                yield return swap();
                // Render the destination's cameras and UI once before revealing it.
                yield return null;
                yield return Fade(curtain, false, Mix);
            }
            finally
            {
                Finish();
            }
        }
    }
}
