using UQM.Title;
using UnityEngine;
using UnityEngine.UI;

namespace UQM.Campaign
{
    sealed class AutosaveHint : TitlePanel
    {
        protected override Texture2D Font => Resources.Load<GameObject>("Controls/Menu Button")
            .GetComponent<MenuButton>().caption.atlas;
        SetupText caption;
        CanvasGroup display;
        float remaining;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            // Checkpoints often precede a scene change. Stay above the fade
            // curtain and below the pause menu without intercepting input.
            var host = new GameObject("Autosave hint", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            DontDestroyOnLoad(host);
            var canvas = host.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32100;
            var scaler = host.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1440,810);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            host.AddComponent<AutosaveHint>();
        }

        void Awake()
        {
            var panel = Rect(transform, "Checkpoint", 16,16,228,42);
            panel.anchorMin = panel.anchorMax = panel.pivot = Vector2.zero;
            Tint(panel, Ink);
            display = panel.gameObject.AddComponent<CanvasGroup>();
            caption = Label(panel, "", 0,0,202);
            caption.rectTransform.sizeDelta = new Vector2(202,22);
            caption.color = Amber;
            PlayerProfile.Autosaved += Show;
            gameObject.SetActive(false);
        }

        void OnDestroy() => PlayerProfile.Autosaved -= Show;

        void Show()
        {
            caption.Text = GameLanguage.Text("Autosaving...", "Автосохранение...");
            remaining = 1.8f;
            display.alpha = 1;
            gameObject.SetActive(true);
        }

        void Update()
        {
            remaining -= Mathf.Min(Time.unscaledDeltaTime, .1f);
            display.alpha = Mathf.Clamp01(remaining / .3f);
            if (remaining <= 0) gameObject.SetActive(false);
        }
    }
}
