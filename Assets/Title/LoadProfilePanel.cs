using System;
using System.IO;
using UQM.Campaign;
using UQM.PlanetSurface;
using UQM.Melee;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static UQM.Title.GameLanguage;

namespace UQM.Title
{
    public sealed class LoadProfilePanel : TitlePanel, IScrollHandler
    {
        internal static string ResumeScene => MeleeSave.Pending != null ? "Melee" : PlayerProfile.Current.ResumeScene;
        const int Rows = 5;
        Texture2D font;
        protected override Texture2D Font => font;
        Action cancel, loaded;
        FileInfo[] files;
        int page;
        readonly Button[] rows = new Button[Rows];
        readonly SetupText[] names = new SetupText[Rows], details = new SetupText[Rows], stamps = new SetupText[Rows];
        Button previous, next, back;
        SetupText hint;

        public static void Show(Transform parent, Texture2D font, Action onCancel, Action onLoad = null)
        {
            var area = Rect(parent,"Saved games",0,0,0,0);
            area.anchorMin = Vector2.zero;
            area.anchorMax = Vector2.one;
            Tint(area,new Color(0,0,0,.8f)).raycastTarget = true;
            var panel = area.gameObject.AddComponent<LoadProfilePanel>();
            panel.font = font;
            panel.cancel = onCancel;
            panel.loaded = onLoad;
            panel.files = PlayerProfile.SavedGames();
            var melee = new FileInfo(MeleeSave.FileName);
            if (melee.Exists)
            {
                Array.Resize(ref panel.files,panel.files.Length + 1);
                panel.files[^1] = melee;
                Array.Sort(panel.files,(a,b) => b.LastWriteTimeUtc.CompareTo(a.LastWriteTimeUtc));
            }
            panel.Build();
        }

        void Build()
        {
            int halfHeight = 124 + 42 * Mathf.Clamp(files.Length, 1, Rows);
            var box = Rect(transform,"Load window",0,0,924,2*halfHeight+34);
            MenuFrame.Mount(box);
            Label(box,Text("Load game","Загрузить игру"),0,halfHeight-56,800).color = Amber;
            hint = Label(box,"",0,halfHeight-104,802);
            hint.rectTransform.sizeDelta = new Vector2(802,22);
            for (int i = 0; i < Rows; ++i)
            {
                int index = i;
                var row = rows[i] = Choice(box,"",0,halfHeight-174-i*85,804,() => Load(index),75);
                row.name = "Save slot " + i;
                names[i] = Label(row.transform,"",-164,14,402,true);
                names[i].color = Amber;
                stamps[i] = Label(row.transform,"",200,14,332);
                stamps[i].rectTransform.sizeDelta = new Vector2(332,23);
                details[i] = Label(row.transform,"",0,-18,730,true);
                details[i].rectTransform.sizeDelta = new Vector2(730,20);
            }
            previous = Choice(box,"Previous",-277,65-halfHeight,248,() => Page(-1),52,"Назад",24);
            back = Choice(box,"Cancel",0,65-halfHeight,248,Close,52,"Отмена",24);
            next = Choice(box,"Next",277,65-halfHeight,248,() => Page(1),52,"Далее",24);
            previous.gameObject.SetActive(files.Length > Rows);
            next.gameObject.SetActive(files.Length > Rows);
            Page(0);
            MenuEntrance.Play(box);
        }

        void Page(int delta)
        {
            page = Mathf.Clamp(page + delta,0,(files.Length - 1) / Rows);
            previous.interactable = page > 0;
            next.interactable = (page + 1) * Rows < files.Length;
            hint.Text = files.Length == 0 ? Text("No saved games","Нет сохранений") :
                Text("Select a save to resume","Выберите сохранение");
            if (files.Length > Rows) hint.Text += $"     {page + 1} / {(files.Length + Rows - 1) / Rows}";
            Button focus = null;
            for (int i = 0; i < Rows; ++i)
            {
                int index = page * Rows + i;
                rows[i].gameObject.SetActive(index < files.Length);
                if (index >= files.Length) continue;
                var file = files[index];
                bool isMelee = file.FullName == MeleeSave.FileName;
                var profile = isMelee ? null : PlayerProfile.ReadSlot(file);
                var match = isMelee ? MeleeSave.Read() : null;
                bool manual = isMelee || file.Name.EndsWith(".manual.json", StringComparison.Ordinal);
                stamps[i].Text = (manual ? Text("Manual","Вручную") : Text("Auto","Авто")) +
                    file.LastWriteTime.ToString("   yyyy-MM-dd  HH:mm");
                rows[i].interactable = profile != null || match != null;
                if (!rows[i].interactable)
                {
                    names[i].Text = Text("Unreadable save","Ошибка чтения");
                    details[i].Text = Text("Damaged or incompatible save","Повреждённое или несовместимое сохранение");
                    continue;
                }
                focus ??= rows[i];
                if (match != null)
                {
                    names[i].Text = Text("Super Melee","Супербой");
                    details[i].Text = ShipLabels.Name(match.Player.Stats) + "   /   " + ShipLabels.Name(match.Enemy.Stats);
                    continue;
                }
                names[i].Text = profile.CaptainName;
                var ship = profile.Ship;
                details[i].Text = ship.ShipName + Text("     Crew  ","     Экипаж  ") + ship.Crew +
                    Text("     Fuel  ","     Топливо  ") + $"{ship.Fuel/100f:0.00}" +
                    Text("     Cargo  ","     Груз  ") + ship.Minerals +
                    Text("     Landings  ","     Посадки  ") + profile.Visits.Count;
            }
            (focus ?? back).Select();
        }

        void Load(int row)
        {
            var file = files[page * Rows + row];
            if (!(file.FullName == MeleeSave.FileName ? MeleeSave.Select() : PlayerProfile.TrySelect(file)))
            {
                hint.Text = Text("Could not load this save.","Не удалось загрузить сохранение.");
                return;
            }
            gameObject.SetActive(false);
            if (loaded != null) loaded();
            else SceneFade.Load(ResumeScene);
            Destroy(gameObject);
        }

        void Close()
        {
            gameObject.SetActive(false);
            cancel();
            Destroy(gameObject);
        }

        void Update()
        {
            if (PauseMenu.Blocked && !GetComponentInParent<PauseMenu>()) return;
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true ||
                Keyboard.current?.backspaceKey.wasPressedThisFrame == true) Close();
        }

        public void OnScroll(PointerEventData e)
        {
            if (e.scrollDelta.y != 0) Page(e.scrollDelta.y > 0 ? -1 : 1);
        }
    }
}
