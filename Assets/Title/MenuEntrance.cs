using System.Collections;
using UnityEngine;

namespace UQM.Title
{
    [RequireComponent(typeof(CanvasGroup))]
    internal sealed class MenuEntrance : MonoBehaviour
    {
        internal enum Kind { Window, Title, Popup }
        CanvasGroup group;
        Coroutine fade;

        void Awake() => group = GetComponent<CanvasGroup>();

        internal static Coroutine Play(RectTransform panel, Kind kind = Kind.Window)
        {
            if (!panel.TryGetComponent<MenuEntrance>(out var entrance))
                entrance = panel.gameObject.AddComponent<MenuEntrance>();
            if (entrance.fade != null) entrance.StopCoroutine(entrance.fade);

            float duration = kind switch { Kind.Title => .5f, Kind.Popup => .13f, _ => .32f };
            entrance.fade = entrance.StartCoroutine(entrance.FadeIn(duration));
            return entrance.fade;
        }

        IEnumerator FadeIn(float duration)
        {
            group.blocksRaycasts = false;
            // Menus must finish opening even while gameplay is paused.
            for (float t = 0; t < 1; t += Time.unscaledDeltaTime / duration)
            {
                group.alpha = Mathf.SmoothStep(0, 1, t);
                yield return null;
            }
            Finish();
        }

        void OnDisable()
        {
            if (fade == null) return;
            StopCoroutine(fade);
            Finish();
        }

        void Finish()
        {
            fade = null;
            group.alpha = 1;
            group.blocksRaycasts = true;
        }
    }
}
