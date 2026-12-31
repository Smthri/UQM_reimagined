using System;
using System.Collections.Generic;
using UQM.AnimatedImages;
using UQM.PlanetSurface;
using UQM.SolarSystem;
using UQM.Title;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using static UQM.Title.GameLanguage;

namespace UQM.Dialogue
{
    sealed class DialoguePanel : TitlePanel
    {
        internal const int TextWidth = 1060, TextSize = 32;
        const int Left = -148, Width = 1120, VisibleReplies = 4;
        const int ReplyPitch = 48, ReplyWidth = 1092, ReplyTextWidth = 982;
        static readonly Color Cyan = new Color32(112,222,255,255);
        static readonly Color Green = new Color32(126,238,181,255);
        static readonly Color Muted = new Color32(144,168,201,255);
        static readonly Color Dark = new Color32(4,6,7,255);
        static readonly Color Pale = new Color32(237,243,251,255);
        DialogueScene scene;
        DialogueSession Session => scene.Session;
        protected override Texture2D Font => scene.type;
        internal PortraitTrack Art { get; private set; }
        internal AnimatedImage PortraitPlayer { get; private set; }
        internal VoiceScope Scope { get; private set; }
        internal ProfilePanel Profile { get; private set; }
        FlagshipStatus flagship;
        float offloadRemaining;

        RectTransform main, speech, answers, meter;
        SetupText nameplate, state, timer, status, hint, replyRange;
        Image lamp;
        Button pause, skip, replay, profileButton;
        readonly SetupText[] captions = new SetupText[3];
        readonly List<(Button button, SetupText[] labels)> rows = new();
        ScrollWindow replies;
        int first, selected, lastSecond = -1;
        bool choosing;
        readonly List<(string text, Color color)> transcript = new();
        const int Lines = 18, LinePitch = 29, HistoryWidth = 1080 - ScrollWindow.Gutter;
        readonly SetupText[] textRows = new SetupText[Lines+1];
        RectTransform history;
        ScrollWindow record;
        SetupText historyRange;
        int boundLine = -1, closedFrame = -1;
        string Source => Session.Book.DisplayName;

        internal static DialoguePanel Create(DialogueScene owner)
        {
            var root = new GameObject("Communications", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            var scaler = root.GetComponent<CanvasScaler>();
            root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1440,810);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            new GameObject("Dialogue input",typeof(EventSystem),typeof(InputSystemUIInputModule))
                .GetComponent<EventSystem>().sendNavigationEvents = false;
            var panel = root.AddComponent<DialoguePanel>();
            panel.scene = owner;
            panel.Build();
            return panel;
        }

        SetupText Type(Transform parent, string value, int x, int y, int width, int height, Color color, bool left = false)
        {
            var text = Label(parent, value, x, y, width, left);
            text.rectTransform.sizeDelta = new Vector2(width,height);
            text.color = color;
            return text;
        }

        Button Command(Transform parent, string en, string ru, int x, int y, int w, Action click, int h = 43, int font = 21)
            => Choice(parent, en, x, y, w, () => { scene.Sound(); click(); }, h, ru, font);

        static void Rename(Button button, string text) => button.GetComponent<MenuButton>().caption.Text = text;

        void Build()
        {
            var backdrop = Rect(transform, "Deep space", 0,0,0,0);
            backdrop.anchorMin = Vector2.zero;
            backdrop.anchorMax = Vector2.one;
            Tint(backdrop,Dark);
            main = Rect(transform, "Channel", Left,0,Width,810);
            var header = Rect(main, "Call sign", 0,374,Width,42);
            Tint(header, Ink);
            lamp = Tint(Rect(header,"Carrier", -538,0,10,10),Green);
            nameplate = Type(header, Source, -299,0,440,29,Amber,true);
            status = Type(header, Text("CONNECTING","СОЕДИНЕНИЕ"), 0,0,245,18,Green);
            Type(header, Session.Profile.Clock.Date.ToString("dd.MM.yyyy"), 452,0,184,21,Cyan);
            Tint(Rect(main, "Bezel", 0,103,Width+4,498), Edge);
            Art = Instantiate(scene.portrait, main, false);
            Art.name = scene.portrait.name;
            ((RectTransform)Art.transform).anchoredPosition = new Vector2(0,103);
            PortraitPlayer = Art.GetComponent<AnimatedImage>();
            Art.Bind(Session);

            var deck = Rect(main, "Channel deck", 0,-274,Width+4,248);
            MenuFrame.Mount(deck,slim:true);
            speech = Rect(deck, "Subtitles", 0,0,Width,242);
            answers = Rect(deck, "Replies", 0,0,Width,242);
            answers.gameObject.SetActive(false);
            Tint(Rect(speech, "Line", 0,98,Width-32,2),Edge);
            Tint(Rect(speech, "Tag", 0,98,276,25),Ink);
            state = Type(speech, Text("INCOMING CALL","ВХОДЯЩИЙ ВЫЗОВ"), 0,98,254,18,Cyan);
            for (int i = 0; i < captions.Length; i++)
                captions[i] = Type(speech, "", 0,0,TextWidth,TextSize,Pale);
            hint = Type(speech, "", 0,-91,840,17,Muted);
            BuildAnswers();
            BuildBridge();
            BuildHistory();
            // Reading, pinning and log changes are checkpointed with this
            // conversation, never with half of a scripted state change.
            Profile = ProfilePanel.Create(transform,Font,Session.Profile,profileButton,checkpoint:null);
            RefreshTrade();
        }

        internal void RefreshTrade()
        {
            if (Session.Trade is not { } trade) return;
            flagship.ShowTrade(trade.ship,trade.credits);
            Profile.Trade = trade;
        }

        void BuildBridge()
        {
            var rail = Rect(transform, "Bridge instruments", 574,0,286,810);
            MenuFrame.Mount(rail,slim:true);
            flagship = FlagshipStatus.Create(rail, Font, Session.Profile);
            // The first allied briefing includes a 2,500 RU grant.
            if (Session.Request.Group == "starbase")
                flagship.ShowCargo(Session.Cargo.minerals, Session.Cargo.ru);
            Tint(Rect(rail,"Divider",0,16,258,2),Edge);
            Tint(Rect(rail,"Audio monitor",0,-42,258,90),Dark);
            Scope = Rect(rail,"Voice signal",0,-39,224,68).gameObject.AddComponent<VoiceScope>();
            Scope.raycastTarget = false;
            var bar = Rect(rail, "Duration", 0,-90,258,5);
            Tint(bar, Edge);
            meter = Rect(bar,"Elapsed",0,0,0,5);
            meter.anchorMin = meter.anchorMax = meter.pivot = new Vector2(0,.5f);
            Tint(meter,Cyan);
            timer = Type(rail, "", 0,-114,250,18,Muted);
            pause = Command(rail, "Pause", "Пауза", -66,-161,126,scene.Pause);
            skip = Command(rail, "Next", "Далее", 66,-161,126,scene.Advance);
            replay = Command(rail, "Replay", "Повторить", 0,-211,258,scene.Replay);
            Command(rail, "Transcript", "Стенограмма", 0,-261,258,ShowHistory);
            Tint(Rect(rail, "Divider",0,-300,258,2),Edge);
            Type(rail, Text("MISSION", "МИССИЯ"), 0,-322,258,17,Muted);
            profileButton = Command(rail, "Profile", "Профиль", 0,-365,258,() => scene.OpenProfile(),47,20);
            LogChanged(false);
        }

        internal void BeginOffload() => offloadRemaining = 1;

        internal void TickOffload(float dt)
        {
            if (offloadRemaining <= 0) return;
            offloadRemaining = Mathf.MoveTowards(offloadRemaining, 0, dt / 2);
            var ship = Session.Profile.Ship;
            float mass = ship.Minerals * Mathf.SmoothStep(0, 1, offloadRemaining);
            // Sell in original category order. Subtract the value still in
            // the hold from the script's final balance, including any grant.
            float remaining = mass, value = 0;
            for (int i = ship.ByCategory.Length - 1; i >= 0 && remaining > 0; --i)
            {
                float amount = Mathf.Min(ship.ByCategory[i], remaining);
                value += amount * PlanetSurface.Minerals.Price(i);
                remaining -= amount;
            }
            flagship.ShowCargo(mass, Session.Cargo.ru - Mathf.CeilToInt(value));
        }

        void BuildAnswers()
        {
            Type(answers,Text("YOUR REPLY","ВАШ ОТВЕТ"),-364,99,354,20,Cyan,true);
            replyRange = Type(answers,"",385,99,324,18,Muted);
            var view = Rect(answers,"Reply viewport",0,-18,ReplyWidth,VisibleReplies*ReplyPitch);
            replies = ScrollWindow.Create(view,"Reply list","replies",step => { scene.Sound(true); ScrollReplies(step); });
        }

        void AddReply(int index)
        {
            // Each button keeps its own reply even if clicked partway through a scroll.
            var row = MenuButton.Create(replies.Content,"Reply " + (index+1),0,-ReplyPitch/2-ReplyPitch*index,
                ReplyWidth,44,"",() => Respond(index));
            var rect = (RectTransform)row.transform;
            rect.anchorMin = rect.anchorMax = Vector2.up;
            rect.pivot = new Vector2(0,.5f);
            var number = Type(row.transform,(index+1).ToString(),51,0,48,20,Amber).rectTransform;
            number.anchorMin = number.anchorMax = new Vector2(0,.5f);
            var labels = new SetupText[3];
            for (int j = 0; j < labels.Length; ++j)
                labels[j] = Type(row.transform,"",18,0,ReplyTextWidth,24,Pale,true);
            rows.Add((row,labels));
        }

        internal void LogChanged(bool fresh)
        {
            profileButton.GetComponent<MenuButton>().caption.color = fresh ? Green : Pale;
            hint.Text = fresh ? Text("Captain's log updated", "Журнал капитана обновлён") :
                Text("Space   Next line        R   Replay        L   Captain's log",
                    "Пробел   Далее        R   Повторить        L   Журнал капитана");
            hint.color = fresh ? Green : Muted;
        }

        string Speaker(Speech line) => line.Actor switch {
            1 => Text("Zoq", "Зок"), 2 => Text("Pik", "Пик"), _ => Source
        };

        internal void Speak(Speech line, string text)
        {
            choosing = false;
            answers.gameObject.SetActive(false);
            speech.gameObject.SetActive(true);
            nameplate.Text = Speaker(line);
            pause.interactable = skip.interactable = replay.interactable = true;
            ShowPause(false);
            Rename(replay, scene.Replaying ? Text("End replay","К ответам") : Text("Replay line","Повторить фразу"));
            lastSecond = -1;
            Progress(0,line.Duration);
            Caption(text);
        }

        internal void ShowPause(bool paused)
        {
            Rename(pause, paused ? Text("Resume","Дальше") : Text("Pause","Пауза"));
            status.Text = paused ? Text("PAUSED","ПАУЗА") : scene.Replaying ? Text("REPLAY","ПОВТОР") :
                Text("RECEIVING","ПРИЁМ");
            lamp.color = status.color = paused ? Amber : Green;
            state.Text = scene.Playing?.Audio.Count == 0 ? Text("TEXT","ТЕКСТ") : Text("TRANSMISSION","ПЕРЕДАЧА");
        }

        internal void Caption(string text)
        {
            string[] lines = text.Split('\n');
            for (int i = 0; i < captions.Length; ++i)
            {
                captions[i].Text = i < lines.Length ? lines[i] : "";
                captions[i].rectTransform.anchoredPosition = new Vector2(0, (lines.Length - 1 - i * 2) * 21);
            }
        }

        internal void Progress(float time, float length)
        {
            meter.sizeDelta = new Vector2(Mathf.Round(258 * Mathf.Clamp01(time / length)),5);
            if (lastSecond == (int)time) return;
            lastSecond = (int)time;
            string Clock(int s) => $"{s / 60:00}:{s % 60:00}";
            timer.Text = Clock(lastSecond) + "   /   " + Clock(Mathf.CeilToInt(length));
        }

        internal void Offer()
        {
            // Skipping Hayes' response settles the display. Replay never sells again.
            if (offloadRemaining > 0)
            {
                offloadRemaining = 0;
                flagship.ShowCargo(Session.Cargo.minerals, Session.Cargo.ru);
            }
            choosing = true;
            speech.gameObject.SetActive(false);
            answers.gameObject.SetActive(true);
            nameplate.Text = Source;
            status.Text = Text("CHANNEL OPEN","КАНАЛ ОТКРЫТ");
            status.color = lamp.color = Cyan;
            pause.interactable = skip.interactable = false;
            replay.interactable = Session.Lines.Count > 0;
            Rename(pause, Text("Pause","Пауза"));
            Rename(replay, Text("Replay message","Повторить сообщение"));
            timer.Text = Text("Awaiting reply","Ожидание ответа");
            meter.sizeDelta = new Vector2(0,5);
            LayoutReplies();
        }

        void LayoutReplies()
        {
            first = selected = 0;
            int count = Session.Choices.Count;
            replies.Layout(count*ReplyPitch);
            int gutter = count > VisibleReplies ? ScrollWindow.Gutter : 0;
            int width = ReplyTextWidth - gutter;
            while (rows.Count < count) AddReply(rows.Count);
            for (int i = 0; i < rows.Count; ++i)
            {
                var (button, labels) = rows[i];
                button.gameObject.SetActive(i < count);
                if (i >= count) continue;
                ((RectTransform)button.transform).sizeDelta = new Vector2(ReplyWidth-gutter,44);
                int size = 24;
                string text = Session.Choices[i].Text;
                var lines = SetupText.Wrap(text,width,size);
                if (lines.Count > 1)
                {
                    size = 19;
                    lines = SetupText.Wrap(text,width,size);
                    while (lines.Count > 2 && size > 14) lines = SetupText.Wrap(text,width,--size);
                }
                for (int j = 0; j < labels.Length; j++)
                {
                    var label = labels[j];
                    label.Text = j < lines.Count ? lines[j] : "";
                    label.rectTransform.sizeDelta = new Vector2(width,size);
                    label.rectTransform.anchoredPosition = new Vector2(18, (lines.Count - 1 - j*2)*size*.5f);
                }
            }
            ShowReplies();
        }

        void ShowReplies()
        {
            int count = Session.Choices.Count;
            replies.ScrollTo(first*ReplyPitch);
            replyRange.Text = count > VisibleReplies
                ? ScrollWindow.Hint(first+1,first+VisibleReplies,count) : "";
            rows[selected].button.Select();
        }

        void TickReplies()
        {
            // Moving rows can trigger pointer-enter events under a stationary mouse.
            // Keep the intended selection until the list settles.
            if (replies.Tick())
            {
                if (replies.Position == replies.Target) rows[selected].button.Select();
                return;
            }
            var focus = EventSystem.current?.currentSelectedGameObject;
            for (int i = first; i < Mathf.Min(first + VisibleReplies,Session.Choices.Count); ++i)
                if (focus == rows[i].button.gameObject) selected = i;
        }

        void Respond(int index)
        {
            if (!choosing || index >= Session.Choices.Count) return;
            scene.Sound();
            scene.Choose(index);
        }

        void ScrollReplies(int step)
        {
            int last = Session.Choices.Count - VisibleReplies;
            if (last <= 0) return;
            int start = Mathf.Clamp(first + step, 0, last);
            if (start == first) return;
            // Keep the focused row under a stationary pointer as the list moves.
            selected += start - first;
            first = start;
            ShowReplies();
        }

        void MoveReply(int step)
        {
            int count = Session.Choices.Count;
            selected = (selected + step + count) % count;
            if (selected < first || selected >= first + VisibleReplies)
            {
                first = Mathf.Clamp(first, selected - VisibleReplies + 1, selected);
                ShowReplies();
            }
            else rows[selected].button.Select();
        }

        internal void Record(Speech line) => Record(Speaker(line), line.Text, Cyan);

        internal void RecordAnswer(string answer) => Record(Session.Profile.CaptainName, answer, Amber);

        void Record(string speaker, string text, Color color)
        {
            if (transcript.Count > 0) transcript.Add(("", Silver));
            transcript.Add((speaker, color));
            foreach (string row in SetupText.Wrap(text.Trim().Replace('\n',' '),HistoryWidth,24))
                transcript.Add((row,Pale));
        }

        void BuildHistory()
        {
            history = Rect(transform,"Transcript panel",0,0,0,0);
            history.anchorMin = Vector2.zero;
            history.anchorMax = Vector2.one;
            Tint(history,Backdrop).raycastTarget = true;
            var sheet = Rect(history,"Record",0,0,1200,776);
            MenuFrame.Mount(sheet);
            Type(sheet, Text("Transmission transcript", "Стенограмма передачи"), -211,316,658,32,Amber,true);
            Type(sheet, Source,360,316,358,24,Silver);
            Tint(Rect(sheet,"Rule",0,278,1080,2),Edge);
            var view = Rect(sheet,"Transcript viewport",0,0,1080,Lines*LinePitch);
            record = ScrollWindow.Create(view,"Transcript list","transcript",
                step => { scene.Sound(true); ScrollHistory(step); },
                (top,released) => {
                    if (released) record.ScrollTo(Mathf.RoundToInt(top/(float)LinePitch)*LinePitch);
                    else record.ScrollTo(top,true);
                    ShowLines();
                });
            for (int i = 0; i < textRows.Length; ++i)
            {
                var row = textRows[i] = Type(record.Content,"",0,0,HistoryWidth,24,Pale,true);
                row.rectTransform.anchorMin = row.rectTransform.anchorMax = new Vector2(.5f,1);
            }
            Tint(Rect(sheet,"Rule",0,-276,1080,2),Edge);
            historyRange = Type(sheet,"",-190,-310,700,20,Muted,true);
            Command(sheet,"Close transcript","Закрыть",410,-310,260,CloseHistory);
            history.gameObject.SetActive(false);
        }

        void ShowHistory()
        {
            scene.Reading(true);
            history.gameObject.SetActive(true);
            int height = transcript.Count*LinePitch;
            record.Layout(height,Mathf.Max(0,height-Lines*LinePitch));
            boundLine = -1;
            ShowLines();
            MenuEntrance.Play((RectTransform)record.transform.parent);
        }

        void ScrollHistory(int lines) => record.ScrollTo(record.Target+lines*LinePitch);

        // Keep just the visible lines and one entering line in the canvas,
        // even for a long or restored conversation.
        void ShowLines()
        {
            int top = Mathf.FloorToInt(record.Position/LinePitch);
            if (top == boundLine) return;
            boundLine = top;
            for (int i = 0; i < textRows.Length; ++i)
            {
                int n = top+i;
                var row = textRows[i];
                row.gameObject.SetActive(n < transcript.Count);
                if (n >= transcript.Count) continue;
                row.rectTransform.anchoredPosition = new Vector2(-ScrollWindow.Gutter/2,-(n+.5f)*LinePitch);
                row.Text = transcript[n].text;
                row.color = transcript[n].color;
            }
            historyRange.Text = record.Limit > 0 ? ScrollWindow.Hint(top+1,top+Lines,transcript.Count) : "";
        }

        void CloseHistory()
        {
            history.gameObject.SetActive(false);
            closedFrame = Time.frameCount;
            scene.Reading(false);
            if (choosing) rows[selected].button.Select();
        }

        internal bool HandleInput()
        {
            if (closedFrame == Time.frameCount) return true;
            var keys = Keyboard.current;
            var gamepad = Gamepad.current;
            bool cancel = MenuBindings.Pressed(5) || keys?.backspaceKey.wasPressedThisFrame == true || gamepad?.buttonEast.wasPressedThisFrame == true;
            if (Profile.HandleInput(cancel)) return true;
            int horizontal = MenuBindings.Horizontal;
            int vertical = MenuBindings.Vertical;
            int wheel = MenuBindings.Wheel;
            int page = MenuBindings.Page;
            bool submit = MenuBindings.Pressed(4) || keys?.enterKey.wasPressedThisFrame == true || keys?.spaceKey.wasPressedThisFrame == true
                || gamepad?.buttonSouth.wasPressedThisFrame == true;
            bool read = keys?.tKey.wasPressedThisFrame == true || gamepad?.buttonNorth.wasPressedThisFrame == true;
            if (history.gameObject.activeSelf)
            {
                if (record.Tick()) ShowLines();
                if (read || cancel) CloseHistory();
                else if (vertical != 0 || wheel != 0) ScrollHistory(vertical != 0 ? vertical : wheel);
                else if (horizontal != 0 || page != 0) ScrollHistory((horizontal != 0 ? horizontal : page)*Lines);
                else if (keys?.homeKey.wasPressedThisFrame == true) record.ScrollTo(0);
                else if (keys?.endKey.wasPressedThisFrame == true) record.ScrollTo(record.Limit);
                return true;
            }
            if (read) { ShowHistory(); return true; }
            if (keys?.lKey.wasPressedThisFrame == true || gamepad?.selectButton.wasPressedThisFrame == true)
            {
                scene.OpenProfile(journal:true);
                return true;
            }
            if (keys?.rKey.wasPressedThisFrame == true || gamepad?.buttonWest.wasPressedThisFrame == true)
            {
                scene.Replay();
                return true;
            }
            if (!choosing)
            {
                if (cancel || keys?.pKey.wasPressedThisFrame == true || gamepad?.startButton.wasPressedThisFrame == true)
                    scene.Pause();
                else if (submit || horizontal > 0) scene.Advance();
                else if (horizontal < 0) scene.Replay();
                return false;
            }
            TickReplies();
            if (keys != null)
                for (int i = 0; i < Mathf.Min(9,Session.Choices.Count); ++i)
                    if (keys[UnityEngine.InputSystem.Key.Digit1 + i].wasPressedThisFrame)
                    {
                        scene.Sound();
                        scene.Choose(i);
                        return true;
                    }
            if (submit) { Respond(selected); return true; }
            if (vertical != 0)
            {
                scene.Sound(true);
                MoveReply(vertical);
            }
            else if (wheel != 0) ScrollReplies(wheel);
            else if (horizontal != 0 || page != 0) ScrollReplies((horizontal != 0 ? horizontal : page)*VisibleReplies);
            return false;
        }

        internal void SaveFailure(string error)
        {
            var overlay = Rect(transform, "Checkpoint error", 0,0,0,0);
            overlay.anchorMin = Vector2.zero;
            overlay.anchorMax = Vector2.one;
            Tint(overlay,new Color(0,0,.04f,.96f)).raycastTarget = true;
            Type(overlay,Text("Unable to save this conversation","Не удалось сохранить разговор"),0,88,1050,32,Amber);
            Type(overlay,error ?? "",0,20,1150,22,Silver);
            Command(overlay,"Try again","Повторить",-182,-68,334,() => {
                overlay.gameObject.SetActive(false);
                Destroy(overlay.gameObject);
                scene.Checkpoint();
            });
            Command(overlay,"Continue without saving","Продолжить без сохранения",182,-68,334,() => {
                overlay.gameObject.SetActive(false);
                Destroy(overlay.gameObject);
                scene.Continue();
            });
        }
    }
}
