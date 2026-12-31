using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace UQM.Title
{
    public abstract class TitlePanel : MonoBehaviour
    {
        protected TitleMenu menu;
        protected virtual Texture2D Font => menu.setup.type;
        protected static readonly Color Amber = new Color32(255, 189, 85, 255);
        protected static readonly Color Silver = new Color32(198, 211, 233, 255);
        protected static readonly Color Backdrop = new Color32(5, 7, 8, 255);
        protected static readonly Color Ink = new Color32(14, 17, 20, 255);
        protected internal static readonly Color Graphite = new Color32(38, 44, 48, 255);
        protected internal static readonly Color Edge = new Color32(77, 88, 88, 255);
        readonly List<(SetupText label, string english, string russian)> captions = new();

        // Panels are retained while the player changes languages on the title screen.
        protected void RefreshCaptions()
        {
            foreach (var (label, english, russian) in captions)
                label.Text = GameLanguage.Text(english, russian);
        }

        protected static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
        {
            var obj = new GameObject(name, typeof(RectTransform));
            obj.layer = parent.gameObject.layer;
            var rect = (RectTransform)obj.transform;
            rect.SetParent(parent, false);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(w, h);
            return rect;
        }

        protected static Image Tint(RectTransform rect, Color tint)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            image.color = tint;
            return image;
        }

        // Part of the title in both languages. Scale with the artwork.
        internal static GameObject UnitySuffix(Transform parent, Texture2D texture, Vector2 min, Vector2 max)
        {
            var rect = Rect(parent, "Unity", 0, 0, 0, 0);
            rect.anchorMin = min;
            rect.anchorMax = max;
            var label = rect.gameObject.AddComponent<RawImage>();
            label.texture = texture;
            label.raycastTarget = false;
            return rect.gameObject;
        }

        protected SetupText Label(Transform parent, string text, int x, int y, int width, bool left = false,
            string russian = null)
        {
            var label = Rect(parent, "Label", x, y, width, 32).gameObject.AddComponent<SetupText>();
            label.atlas = Font;
            label.left = left;
            label.color = Silver;
            label.raycastTarget = false;
            if (russian != null) captions.Add((label, text, russian));
            label.Text = russian == null ? text : GameLanguage.Text(text, russian);
            return label;
        }

        protected Button Choice(Transform parent, string text, int x, int y, int width, Action action,
            int height = 48, string russian = null, int fontHeight = 32)
        {
            var button = MenuButton.Create(parent,text,x,y,width,height,
                russian == null ? text : GameLanguage.Text(text,russian),
                () => { if (menu) menu.SelectSound(); action(); },fontHeight);
            if (russian != null) captions.Add((button.GetComponent<MenuButton>().caption,text,russian));
            return button;
        }
    }
}
