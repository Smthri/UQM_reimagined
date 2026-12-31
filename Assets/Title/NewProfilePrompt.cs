using UQM.Campaign;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static UQM.Title.GameLanguage;

namespace UQM.Title
{
    public sealed class NewProfilePrompt : TitlePanel
    {
        SetupText field, hint;
        Button start, replace, cancel;
        Image selection;
        Keyboard keyboard;
        string captain = "";
        int cursor;
        bool selected;
        int opened;

        public static void Show(TitleMenu owner)
        {
            var area = Rect(owner.transform,"New profile",0,0,0,0);
            area.anchorMin = Vector2.zero;
            area.anchorMax = Vector2.one;
            Tint(area,new Color(0,0,0,.78f)).raycastTarget = true;
            var prompt = area.gameObject.AddComponent<NewProfilePrompt>();
            prompt.menu = owner;
            prompt.Build();
        }

        void Build()
        {
            opened = Time.frameCount;
            menu.ShowMenu(false);
            // Menu movement includes WASD, which must remain typable.
            EventSystem.current.sendNavigationEvents = false;
            var box = Rect(transform,"Commission",0,0,800,374);
            MenuFrame.Mount(box);
            Label(box,Text("Captain's name","Имя капитана"),0,111,660).color = Amber;
            var input = Rect(box,"Captain name",0,35,660,62);
            selection = Tint(input, Graphite);
            selection.raycastTarget = true;
            input.gameObject.AddComponent<Button>().onClick.AddListener(SelectName);
            field = Label(input,"",0,0,626);
            hint = Label(box,"",0,-29,690);
            hint.rectTransform.sizeDelta = new Vector2(690,23);
            cancel = Choice(box,"Cancel",-170,-104,318,Cancel,56,"Отмена");
            start = Choice(box,"Start",170,-104,318,() => Begin(false),56,"Начать");
            replace = Choice(box,"Start over",170,-104,318,() => Begin(true),56,"Начать заново");
            captain = PlayerProfile.DefaultName;
            SelectName();
            BindKeyboard();
        }

        void SelectName()
        {
            selected = true;
            cursor = captain.Length;
            Refresh();
        }

        void Refresh()
        {
            replace.gameObject.SetActive(false);
            start.gameObject.SetActive(true);
            start.interactable = !string.IsNullOrWhiteSpace(captain);
            selection.color = selected ? new Color32(64,79,79,255) : Graphite;
            field.color = Color.white;
            field.Text = selected ? captain : captain.Insert(cursor,"|");
            hint.Text = Text("Type a name or keep the default. Up to 15 characters.",
                "Введите имя или оставьте предложенное. До 15 символов.");
        }

        void BindKeyboard()
        {
            if (keyboard == Keyboard.current) return;
            if (keyboard != null) keyboard.onTextInput -= Type;
            keyboard = Keyboard.current;
            if (keyboard != null) keyboard.onTextInput += Type;
        }

        void OnDisable()
        {
            if (keyboard != null) keyboard.onTextInput -= Type;
        }

        void Type(char c)
        {
            if (Time.frameCount == opened || keyboard.ctrlKey.isPressed || keyboard.altKey.isPressed) return;
            Insert(c);
        }

        void Insert(char c)
        {
            if (!SetupText.Supports(c)) return;
            if (selected) { captain = ""; cursor = 0; selected = false; }
            if (captain.Length == PlayerProfile.NameLimit) return;
            captain = captain.Insert(cursor++,c.ToString());
            Refresh();
        }

        void Update()
        {
            BindKeyboard();
            if (keyboard == null || Time.frameCount == opened) return;
            if (keyboard.escapeKey.wasPressedThisFrame) { Cancel(); return; }
            if (replace.isActiveAndEnabled)
            {
                if (keyboard.leftArrowKey.wasPressedThisFrame) { cancel.Select(); return; }
                if (keyboard.rightArrowKey.wasPressedThisFrame) { replace.Select(); return; }
            }
            if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)
            {
                if (start.isActiveAndEnabled && start.interactable) Begin(false);
                else if (replace.isActiveAndEnabled && EventSystem.current.currentSelectedGameObject == replace.gameObject)
                    Begin(true);
                else if (EventSystem.current.currentSelectedGameObject == cancel.gameObject) Cancel();
                return;
            }
            if (keyboard.ctrlKey.isPressed && keyboard.aKey.wasPressedThisFrame) { SelectName(); return; }
            if (keyboard.ctrlKey.isPressed && keyboard.vKey.wasPressedThisFrame)
            {
                foreach (char c in GUIUtility.systemCopyBuffer)
                {
                    Insert(c);
                    if (captain.Length >= PlayerProfile.NameLimit && !selected) break;
                }
                return;
            }
            bool back = keyboard.backspaceKey.wasPressedThisFrame;
            if (back || keyboard.deleteKey.wasPressedThisFrame)
            {
                if (selected) { captain = ""; cursor = 0; }
                else if (back && cursor > 0) captain = captain.Remove(--cursor,1);
                else if (!back && cursor < captain.Length) captain = captain.Remove(cursor,1);
            }
            else if (keyboard.homeKey.wasPressedThisFrame) cursor = 0;
            else if (keyboard.endKey.wasPressedThisFrame) cursor = captain.Length;
            else if (keyboard.leftArrowKey.wasPressedThisFrame) cursor = selected ? 0 : Mathf.Max(0,cursor - 1);
            else if (keyboard.rightArrowKey.wasPressedThisFrame) cursor = Mathf.Min(captain.Length,cursor + 1);
            else return;
            selected = false;
            Refresh();
        }

        void Begin(bool overwrite)
        {
            string name = captain.Trim();
            if (!overwrite && PlayerProfile.HasCheckpoint(name))
            {
                start.gameObject.SetActive(false);
                replace.gameObject.SetActive(true);
                hint.Text = Text("Replace this captain's autosave? Manual saves are kept.",
                    "Заменить автосохранение капитана? Ручное сохранение останется.");
                cancel.Select();
                return;
            }
            if (!PlayerProfile.BeginNew(name,overwrite))
            {
                hint.Text = Text("Could not save this profile.","Не удалось сохранить профиль.");
                return;
            }
            Close();
            menu.StartIntro();
        }

        void Cancel()
        {
            Close();
            menu.ShowMenu(true);
            menu.newGameButton.Select();
        }

        void Close()
        {
            EventSystem.current.sendNavigationEvents = true;
            gameObject.SetActive(false);
            Destroy(gameObject);
        }
    }
}
