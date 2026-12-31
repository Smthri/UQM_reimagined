using UnityEngine;
using UnityEngine.UI;

namespace UQM.Title
{
    public sealed class LanguageSelector : TitlePanel
    {
        Button english, russian;

        public static LanguageSelector Create(TitleMenu owner)
        {
            var root = Rect(owner.transform, "Eng/Рус", -118, -52, 196, 72);
            root.anchorMin = root.anchorMax = Vector2.one;
            root.SetSiblingIndex(owner.blackout.transform.GetSiblingIndex());
            var selector = root.gameObject.AddComponent<LanguageSelector>();
            selector.menu = owner;
            selector.Build();
            return selector;
        }

        void Build()
        {
            english = Choice(transform, "Eng", -42, 0, 76, () => Select(false), 44);
            russian = Choice(transform, "Рус", 42, 0, 76, () => Select(true), 44);
            english.navigation = new Navigation { mode = Navigation.Mode.Explicit,
                selectOnRight = russian, selectOnDown = menu.newGameButton };
            russian.navigation = new Navigation { mode = Navigation.Mode.Explicit,
                selectOnLeft = english, selectOnDown = menu.newGameButton };
            foreach (Transform row in menu.menu.transform)
            {
                var button = row.GetComponent<Button>();
                string caption = row.name switch {
                    "New Game" => "Новая игра", "Load Game" => "Загрузить",
                    "Super Melee!" => "Супербой!", "Setup" => "Настройки", "Quit" => "Выход",
                    _ => null
                };
                if (caption == null) continue;
                var ru = Label(row, caption, 0, 0, 310);
                ru.name = "Russian";
                ru.rectTransform.sizeDelta = new Vector2(310, 61);
                ru.color = Color.white;
                var nav = button.navigation;
                nav.selectOnRight = english;
                button.navigation = nav;
            }
            Refresh();
        }

        void Select(bool useRussian)
        {
            GameLanguage.Select(useRussian);
            Refresh();
        }

        void Refresh()
        {
            bool useRussian = GameLanguage.Russian;
            Highlight(english, !useRussian);
            Highlight(russian, useRussian);
            foreach (Transform row in menu.menu.transform)
            {
                var ru = row.GetComponentInChildren<SetupText>(true);
                if (!ru) continue;
                var en = row.Find("Label").GetComponent<RawImage>();
                en.enabled = !useRussian;
                ru.enabled = useRussian;
                row.GetComponent<Button>().targetGraphic = useRussian ? (Graphic)ru : en;
            }
        }

        static void Highlight(Button button, bool active)
        {
            button.GetComponentInChildren<SetupText>().color = active ? Amber : Color.white;
        }
    }
}
