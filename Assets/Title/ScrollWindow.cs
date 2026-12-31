using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UQM.Title
{
    // Each view chooses its own row boundaries. Offsets are measured down
    // from the top of the content, including while a scroll is in motion.
    internal sealed class ScrollWindow : TitlePanel, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        internal const int Gutter = 44;
        internal RectTransform Content { get; private set; }
        internal int Target { get; private set; }
        internal int Limit { get; private set; }
        internal float Position => Content.anchoredPosition.y;
        RectTransform viewport;
        Button up, down;
        float velocity, dragStart;
        Action<int,bool> drag;

        internal static ScrollWindow Create(RectTransform viewport, string contentName, string subject,
            Action<int> step, Action<int,bool> drag = null)
        {
            var window = Create(viewport,contentName,drag);
            window.up = window.Arrow("Scroll " + subject + " up",-1,step);
            window.down = window.Arrow("Scroll " + subject + " down",1,step);
            return window;
        }

        // Some menus have their own navigation buttons outside the viewport.
        internal static ScrollWindow Create(RectTransform viewport, string contentName, Action<int,bool> drag)
        {
            var window = viewport.gameObject.AddComponent<ScrollWindow>();
            window.viewport = viewport;
            window.drag = drag;
            if (drag != null) Tint(viewport,Color.clear).raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();
            var size = viewport.sizeDelta;
            var content = window.Content = Rect(viewport,contentName,0,0,size.x,size.y);
            content.anchorMin = content.anchorMax = content.pivot = new Vector2(.5f,1);
            return window;
        }

        Button Arrow(string name, int direction, Action<int> step)
        {
            const int width = Gutter - 4;
            var size = viewport.sizeDelta;
            var rect = Rect(viewport,name,(size.x-width)/2,-direction*(size.y-48)/2,width,44);
            var hit = Tint(rect,Graphite);
            hit.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = hit;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var colors = button.colors;
            colors.normalColor = Color.clear;
            colors.highlightedColor = Color.white;
            button.colors = colors;
            button.onClick.AddListener(() => step(direction));
            // Stepped chevrons match the pixel grid of the menu lettering.
            for (int i = -2; i <= 2; ++i)
                Tint(Rect(rect,"Chevron",4*i,direction*(Mathf.Abs(i)-1)*3,6,6),new Color32(112,222,255,255));
            return button;
        }

        internal static string Hint(int first, int last, int count) =>
            GameLanguage.Text("Mouse wheel", "Колесо мыши") + $"    {first}–{last} / {count}";

        internal void Layout(int height, int start = 0)
        {
            int visible = (int)viewport.sizeDelta.y;
            Limit = Mathf.Max(0,height-visible);
            Content.sizeDelta = new Vector2(viewport.sizeDelta.x,visible+Limit);
            ScrollTo(start,true);
        }

        internal void ScrollTo(int top, bool immediate = false)
        {
            Target = Mathf.Clamp(top,0,Limit);
            if (up) up.gameObject.SetActive(Target > 0);
            if (down) down.gameObject.SetActive(Target < Limit);
            if (!immediate) return;
            velocity = 0;
            Content.anchoredPosition = new Vector2(0,Target);
        }

        internal void DragRows(int top, bool released, int rowHeight) =>
            ScrollTo(released ? Mathf.RoundToInt(top/(float)rowHeight)*rowHeight : top,!released);

        internal bool Tick()
        {
            if (Position == Target) return false;
            float y = Mathf.SmoothDamp(Position,Target,ref velocity,.05f,Mathf.Infinity,SceneFade.FrameTime);
            if (Mathf.Abs(Target-y) < .25f)
            {
                y = Target;
                velocity = 0;
            }
            Content.anchoredPosition = new Vector2(0,y);
            return true;
        }

        public void OnBeginDrag(PointerEventData e) => dragStart = Position;

        public void OnDrag(PointerEventData e)
        {
            if (drag == null || Limit == 0 || PauseMenu.Blocked || e.button != PointerEventData.InputButton.Left) return;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport,e.pressPosition,e.pressEventCamera,out var origin) &&
                RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport,e.position,e.pressEventCamera,out var point))
                drag(Mathf.RoundToInt(dragStart + point.y - origin.y),false);
        }

        public void OnEndDrag(PointerEventData e)
        {
            // Let the view settle on the nearest line or variable-height entry.
            if (Limit > 0 && !PauseMenu.Blocked && e.button == PointerEventData.InputButton.Left)
                drag?.Invoke(Target,true);
        }
    }
}
