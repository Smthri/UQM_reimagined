using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace UQM.Title
{
    public sealed class SetupPanel : TitlePanel
    {
        public Texture2D type;
        protected override Texture2D Font => type;
        public Volume lighting;
        public Button First => tabs[0];

        readonly Button[] tabs = new Button[5];
        readonly RectTransform[] pages = new RectTransform[5];
        readonly SetupText[] values = new SetupText[5];
        readonly SetupText[] bindings = new SetupText[6];
        readonly SetupText[] combat = new SetupText[CombatBindings.Defaults.Length];
        readonly SetupText[] percentages = new SetupText[3];
        readonly Slider[] levels = new Slider[3];
        TitleSettings edit;
        InputSystemUIInputModule input;
        Action<TitleSettings> preview, closed;
        List<Vector2Int> sizes;
        RectTransform modal;
        SetupText prompt, developer;
        Button confirm, dismiss;
        int listening = -1, listenFrame;
        bool combatKey;
        float deadline;

        public void Initialize(TitleMenu owner)
        {
            menu = owner;
            Build(owner.input);
            Preview(TitleSettings.Current);
        }

        // A paused scene keeps its own camera, audio and UI action asset.
        public static SetupPanel CreateInGame(Transform parent, Texture2D font, InputSystemUIInputModule input,
            Action<TitleSettings> preview, Action<TitleSettings> closed)
        {
            var rect = Rect(parent, "Game settings", 0, 0, 808, 580);
            rect.gameObject.SetActive(false);
            rect.gameObject.AddComponent<CanvasGroup>();
            MenuFrame.Mount(rect).raycastTarget = true;
            var panel = rect.gameObject.AddComponent<SetupPanel>();
            panel.type = font;
            panel.preview = preview;
            panel.closed = closed;
            panel.Build(input);
            return panel;
        }

        void Preview(TitleSettings settings)
        {
            if (menu)
            {
                menu.music.volume = settings.MusicVolume;
                menu.sounds.volume = settings.EffectsVolume;
                settings.ApplyGraphics(Camera.main, lighting);
            }
            else preview(settings);
        }

        void Build(InputSystemUIInputModule module)
        {
            input = module;
            sizes = TitleSettings.Resolutions();
            MenuBindings.Apply(input, TitleSettings.Current.keys);

            var header = Rect(transform, "Tabs", 0, 210, 700, 84);
            (string en, string ru)[] names = {
                ("Graphics", "Графика"), ("Audio", "Звук"), ("Menu keys", "Клавиши"),
                ("Melee", "Бой"), ("Game", "Игра")
            };
            for (int i = 0; i < tabs.Length; i++)
            {
                int index = i;
                tabs[i] = Choice(header, names[i].en, i*140-280, 0, 132, () => Page(index),
                    russian: names[i].ru, fontHeight:24);
                pages[i] = Rect(transform, names[i].en + " options", 0, 0, 700, 336);
            }
            BuildGraphics();
            BuildAudio();
            BuildControls(2, bindings, ("Up", "Вверх"), ("Down", "Вниз"), ("Left", "Влево"),
                ("Right", "Вправо"), ("Select", "Выбор"), ("Back", "Назад"));
            BuildControls(3, combat, ("Thrust", "Тяга"), ("Turn left", "Поворот влево"),
                ("Turn right", "Поворот вправо"), ("Primary", "Огонь"), ("Secondary", "Спецприём"));
            BuildGame();

            var footer = Rect(transform, "Actions", 0, -210, 700, 84);
            Choice(footer, "Defaults", -231, 0, 220, ResetAll, russian: "По умолчанию");
            Choice(footer, "Cancel", 0, 0, 220, Cancel, russian: "Отмена");
            Choice(footer, "Apply", 231, 0, 220, Apply, russian: "Применить")
                .GetComponentInChildren<SetupText>(true).color = Amber;

            modal = Rect(transform, "Confirmation", 0, 0, 708, 480);
            prompt = Label(modal, "", 0, 40, 680);
            confirm = Choice(modal, "Keep", -124, -50, 220, Commit, russian: "Сохранить");
            dismiss = Choice(modal, "Cancel", 124, -50, 220, Dismiss, russian: "Отмена");
            modal.gameObject.SetActive(false);
        }

        public void Open()
        {
            RefreshCaptions();
            edit = JsonUtility.FromJson<TitleSettings>(JsonUtility.ToJson(TitleSettings.Current));
            Refresh();
            Page(0);
        }

        void Page(int index)
        {
            for (int i = 0; i < pages.Length; i++)
            {
                tabs[i].GetComponentInChildren<SetupText>(true).color = i == index ? Amber : Color.white;
                pages[i].gameObject.SetActive(i == index);
            }
        }

        void BuildGraphics()
        {
            (string en, string ru)[] names = {
                ("Display", "Режим экрана"), ("Resolution", "Разрешение"), ("Vertical sync", "Верт. синхронизация"),
                ("Anti-aliasing", "Сглаживание"), ("Bloom", "Свечение")
            };
            for (int i = 0; i < names.Length; i++)
            {
                int index = i;
                int y = 128 - i * 64;
                Label(pages[0], names[i].en, -171, y, 310, true, names[i].ru);
                Choice(pages[0], "<", 18, y, 54, () => Change(index, -1));
                var button = Choice(pages[0], names[i].en, 171, y, 246, () => Change(index, 1));
                values[i] = button.GetComponentInChildren<SetupText>(true);
                Choice(pages[0], ">", 324, y, 54, () => Change(index, 1));
            }
        }

        void BuildGame()
        {
            var page = pages[4];
            var toggle = Choice(page, "Developer mode", 0, 108, 656, () => {
                edit.developerMode = !edit.developerMode;
                Refresh();
            }, 56);
            developer = toggle.GetComponent<MenuButton>().caption;
            void Hint(int y, string en, string ru)
            {
                var label = Label(page, en, 0, y, 650, russian:ru);
                label.rectTransform.sizeDelta = new Vector2(650, 22);
            }
            Hint(48, "Travel instantly to any system on the star map.", "Мгновенные перелёты в любую систему на карте.");
            Hint(10, "Fit any module for free at Earth Starbase.", "На земной базе все модули доступны бесплатно.");
            Hint(-28, "Build any fighter and hire crew for free.", "На верфи все корабли и наём экипажа бесплатны.");
            Hint(-66, "Landers have all seven upgrades.", "У катеров есть все семь улучшений.");
            Hint(-126, "You keep your ships, crew and parts when this is off.", "После отключения корабли, экипаж и модули останутся.");
        }

        void Change(int index, int step)
        {
            switch (index)
            {
                case 0: edit.fullscreen = !edit.fullscreen; break;
                case 1:
                    int next = (sizes.IndexOf(edit.size) + step + sizes.Count) % sizes.Count;
                    edit.size = sizes[next];
                    break;
                case 2: edit.vsync = !edit.vsync; break;
                case 3: edit.smoothing = !edit.smoothing; break;
                case 4: edit.bloom = !edit.bloom; break;
            }
            Refresh();
        }

        void BuildAudio()
        {
            (string en, string ru)[] names = {
                ("Master", "Общая громкость"), ("Music", "Музыка"), ("Sound effects", "Эффекты")
            };
            for (int i = 0; i < levels.Length; i++)
            {
                int index = i;
                int y = 86 - i * 86;
                Label(pages[1], names[i].en, -212, y, 226, true, names[i].ru);
                percentages[i] = Label(pages[1], "", 290, y, 102);
                var bar = Rect(pages[1], names[i].en, 72, y, 300, 60);
                Tint(bar, Color.clear).raycastTarget = true;
                var track = Rect(bar, "Track", 0, 0, 300, 14);
                Tint(track, Graphite);
                var fill = Rect(track, "Level", 0, 0, 0, 0);
                Tint(fill, Amber);
                var handle = Rect(track, "Thumb", 0, 0, 16, 20);
                var thumb = Tint(handle, Color.white);
                var slider = bar.gameObject.AddComponent<Slider>();
                slider.fillRect = fill;
                slider.handleRect = handle;
                slider.targetGraphic = thumb;
                var colors = ColorBlock.defaultColorBlock;
                colors.normalColor = Silver;
                colors.pressedColor = Amber;
                slider.colors = colors;
                slider.maxValue = 100;
                slider.wholeNumbers = true;
                slider.onValueChanged.AddListener(v => Level(index, (int)v));
                levels[i] = slider;
            }
        }

        void Level(int index, int value)
        {
            if (index == 0) edit.master = value;
            if (index == 1) edit.music = value;
            if (index == 2) edit.effects = value;
            percentages[index].Text = value + "%";
            Preview(edit);
            if (menu && index == 2 && !menu.sounds.isPlaying) menu.MoveSound();
        }

        void BuildControls(int page, SetupText[] labels, params (string en, string ru)[] names)
        {
            for (int i = 0; i < names.Length; i++)
            {
                int index = i;
                int y = names.Length == 5 ? 128 - 64*i : 140 - 56*i;
                var action = Label(pages[page], names[i].en, -171, y, 310, true, names[i].ru);
                var key = Choice(pages[page], names[i].en, 177, y, 320, () => Listen(index, labels == combat, action.Text));
                labels[i] = key.GetComponentInChildren<SetupText>(true);
            }
        }

        void ShowModal()
        {
            modal.gameObject.SetActive(true);
            tabs[0].transform.parent.gameObject.SetActive(false);
            transform.Find("Actions").gameObject.SetActive(false);
            foreach (var page in pages) page.gameObject.SetActive(false);
        }

        void HideModal()
        {
            modal.gameObject.SetActive(false);
            tabs[0].transform.parent.gameObject.SetActive(true);
            transform.Find("Actions").gameObject.SetActive(true);
            Page(listening < 0 ? 0 : combatKey ? 3 : 2);
        }

        void Listen(int index, bool inCombat, string action)
        {
            combatKey = inCombat;
            listening = index;
            listenFrame = Time.frameCount;
            ShowModal();
            confirm.gameObject.SetActive(false);
            dismiss.GetComponent<RectTransform>().anchoredPosition = new Vector2(0, -50);
            prompt.Text = combatKey
                ? GameLanguage.Text($"Press a key or mouse button for {action}", $"Нажмите клавишу или кнопку мыши для «{action}»")
                : GameLanguage.Text($"Press a key for {action}", $"Нажмите клавишу для «{action}»");
            EventSystem.current.sendNavigationEvents = false;
            dismiss.Select();
        }

        // Wait for UI raycasts to finish before removing the modal. Otherwise a
        // captured left button can also activate the setting underneath it.
        void LateUpdate()
        {
            // In a paused game, Cancel can interrupt the entrance just as
            // it can in Load game. The title owns its navigation lock.
            if (menu && !GetComponent<CanvasGroup>().blocksRaycasts) return;
            if (listening >= 0)
            {
                if (Time.frameCount == listenFrame) return;
                if (combatKey && Mouse.current != null)
                {
                    foreach (string name in CombatBindings.MouseNames)
                    {
                        if (CombatBindings.Resolve(name)?.wasPressedThisFrame != true) continue;
                        var canvas = dismiss.targetGraphic.canvas;
                        var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
                        if (name == "leftButton" && RectTransformUtility.RectangleContainsScreenPoint(
                            (RectTransform)dismiss.transform, Mouse.current.position.ReadValue(), camera)) return;
                        Assign(name);
                        return;
                    }
                }
                if (Keyboard.current == null) return;
                foreach (var key in Keyboard.current.allKeys)
                {
                    if (!key.wasPressedThisFrame) continue;
                    if (combatKey && key.keyCode == Key.Escape)
                    {
                        Dismiss();
                        return;
                    }
                    if (!(combatKey ? CombatBindings.CanAssign(key.name) : MenuBindings.CanAssign(key.name)))
                    {
                        prompt.Text = GameLanguage.Text("Reserved key. Choose another.", "Клавиша занята. Выберите другую.");
                        return;
                    }
                    Assign(key.name);
                    return;
                }
                return;
            }

            bool back = input.cancel.action.WasPressedThisFrame();
            if (modal.gameObject.activeSelf)
            {
                int seconds = Mathf.CeilToInt(deadline - Time.unscaledTime);
                prompt.Text = GameLanguage.Text("Keep display changes?", "Сохранить настройки экрана?") + $"  ({seconds})";
                if (back || seconds <= 0) Dismiss();
            }
            else if (back) Cancel();
        }

        void Assign(string name)
        {
            var keys = combatKey ? edit.combat : edit.keys;
            int other = Array.IndexOf(keys, name);
            if (other >= 0) keys[other] = keys[listening];
            keys[listening] = name;
            Dismiss();
        }

        void Dismiss()
        {
            HideModal();
            if (listening >= 0)
            {
                int key = listening;
                listening = -1;
                EventSystem.current.sendNavigationEvents = true;
                (combatKey ? combat : bindings)[key].GetComponentInParent<Button>().Select();
            }
            else
            {
                var saved = TitleSettings.Current;
                saved.SetDisplay();
                edit.size = saved.size;
                edit.fullscreen = saved.fullscreen;
                First.Select();
            }
            Refresh();
        }

        void Refresh()
        {
            Preview(edit);
            var on = GameLanguage.Text("On", "Вкл.");
            var off = GameLanguage.Text("Off", "Выкл.");
            developer.Text = GameLanguage.Text("Developer mode", "Режим разработчика") + "   " +
                (edit.developerMode ? on : off);
            developer.color = edit.developerMode ? Amber : Color.white;
            values[0].Text = edit.fullscreen ? GameLanguage.Text("Fullscreen", "Во весь экран") : GameLanguage.Text("Windowed", "В окне");
            values[1].Text = $"{edit.size.x} x {edit.size.y}";
            values[2].Text = edit.vsync ? on : off;
            values[3].Text = edit.smoothing ? "SMAA" : off;
            values[4].Text = edit.bloom ? on : off;
            int[] volume = { edit.master, edit.music, edit.effects };
            for (int i = 0; i < levels.Length; i++)
            {
                levels[i].SetValueWithoutNotify(volume[i]);
                percentages[i].Text = volume[i] + "%";
            }
            for (int i = 0; i < bindings.Length; i++)
                bindings[i].Text = MenuBindings.Label(edit.keys[i]);
            for (int i = 0; i < combat.Length; i++)
                combat[i].Text = CombatBindings.Label(edit.combat[i]);
        }

        void ResetAll()
        {
            edit = TitleSettings.Defaults();
            Refresh();
        }

        void Cancel()
        {
            var saved = TitleSettings.Current;
            Preview(saved);
            if (menu) menu.CloseSetup();
            else closed(saved);
        }

        void Apply()
        {
            var saved = TitleSettings.Current;
            if (edit.size == saved.size && edit.fullscreen == saved.fullscreen)
            {
                Commit();
                return;
            }
            edit.SetDisplay();
            deadline = Time.unscaledTime + 12;
            ShowModal();
            confirm.gameObject.SetActive(true);
            dismiss.GetComponent<RectTransform>().anchoredPosition = new Vector2(124, -50);
            confirm.Select();
        }

        void Commit()
        {
            if (modal.gameObject.activeSelf) HideModal();
            edit.Save();
            MenuBindings.Apply(input, edit.keys);
            if (menu) menu.CloseSetup();
            else closed(edit);
        }
    }
}
