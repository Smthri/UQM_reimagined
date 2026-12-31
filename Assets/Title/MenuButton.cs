using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UQM.Title
{
    // The original title rows use a single strip. The reusable button splits
    // that same texture at its ends so both triangles keep their proportions.
    [RequireComponent(typeof(Button))]
    public sealed class MenuButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        ISelectHandler, IDeselectHandler
    {
        public Graphic markers, rightMarker;
        public SetupText caption;
        Button button;
        Coroutine pulse;

        public static Button Create(Transform parent, string name, int x, int y, int width, int height,
            string text, Action click, int fontHeight = 32)
        {
            var obj = Instantiate(Resources.Load<GameObject>("Controls/Menu Button"),parent,false);
            obj.name = name;
            var rect = (RectTransform)obj.transform;
            rect.sizeDelta = new Vector2(width,height);
            rect.anchoredPosition = new Vector2(x,y);
            var label = obj.GetComponent<MenuButton>().caption;
            var control = obj.GetComponent<Button>();
            if (string.IsNullOrEmpty(text))
            {
                // The caller supplies a ship portrait or a multi-column row.
                label.gameObject.SetActive(false);
                control.targetGraphic = obj.GetComponent<Image>();
            }
            else
            {
                label.Text = text;
                label.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,fontHeight);
            }
            control.onClick.AddListener(() => click());
            return control;
        }

        void OnRectTransformDimensionsChange()
        {
            if (!rightMarker || !markers) return;
            var size = ((RectTransform)transform).rect.size;
            float w = Mathf.Clamp(Mathf.Round(Mathf.Min(size.y * .23f,size.x * .085f)),5,14);
            float inset = Mathf.Min(7,Mathf.Round(size.x * .05f));
            markers.rectTransform.sizeDelta = rightMarker.rectTransform.sizeDelta = new Vector2(w,w*11/6);
            markers.rectTransform.anchoredPosition = new Vector2(inset,0);
            rightMarker.rectTransform.anchoredPosition = new Vector2(-inset,0);
            // Only regular captions stretch between the markers. Compound
            // controls (e.g. scan totals) have their own fixed text columns.
            if (caption && caption.rectTransform.anchorMin.x != caption.rectTransform.anchorMax.x)
            {
                var label = caption.rectTransform;
                label.sizeDelta = new Vector2(-2*(inset+w+4),label.sizeDelta.y);
            }
        }

        void OnEnable()
        {
            button = GetComponent<Button>();
            OnRectTransformDimensionsChange();
            Hide();
        }

        void OnDisable() => Hide();

        void Hide()
        {
            if (pulse != null) StopCoroutine(pulse);
            pulse = null;
            if (markers) markers.enabled = false;
            if (rightMarker) rightMarker.enabled = false;
        }

        public void OnPointerEnter(PointerEventData e)
        {
            if (button.isActiveAndEnabled && button.IsInteractable()) button.Select();
        }

        public void OnPointerExit(PointerEventData e)
        {
            // In flight the keyboard steers the ship. Only the hovered
            // command has focus. Navigable menus retain their keyboard focus.
            var events = EventSystem.current;
            if (events && !events.sendNavigationEvents && events.currentSelectedGameObject == gameObject)
                events.SetSelectedGameObject(null);
        }

        public void OnSelect(BaseEventData e)
        {
            if (!button.isActiveAndEnabled || !button.IsInteractable()) return;
            Hide();
            pulse = StartCoroutine(Pulse());
            var title = GetComponentInParent<TitleMenu>();
            if (title) title.MoveSound();
        }

        public void OnDeselect(BaseEventData e) => Hide();

        IEnumerator Pulse()
        {
            markers.enabled = true;
            if (rightMarker) rightMarker.enabled = true;
            while (button.isActiveAndEnabled && button.IsInteractable())
            {
                float alpha = .8f + .2f * Mathf.Cos(Time.unscaledTime * (2f * Mathf.PI / .75f));
                markers.canvasRenderer.SetAlpha(alpha);
                if (rightMarker) rightMarker.canvasRenderer.SetAlpha(alpha);
                yield return null;
            }
            markers.enabled = false;
            if (rightMarker) rightMarker.enabled = false;
            pulse = null;
        }
    }
}
