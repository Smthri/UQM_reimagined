using System;
using System.Collections.Generic;
using UQM.Title;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static UQM.Title.GameLanguage;

namespace UQM.Campaign
{
    public sealed class CaptainLogPanel : TitlePanel, IScrollHandler
    {
        static readonly Color Cyan = new Color32(112,222,255,255);
        static readonly Color Muted = new Color32(142,167,207,255);
        static readonly Color Green = new Color32(126,238,181,255);
        static readonly Color Warning = new Color32(255,140,112,255);
        const int Height = 384, QuestHeight = 48, QuestWidth = 324, DetailWidth = 556, NameWidth = 198;
        const int VisibleQuests = Height/QuestHeight;
        const int QuestX = -450 + QuestWidth/2, DetailX = 450 - DetailWidth/2;
        public const int ObjectiveWidth = DetailWidth - 24, BodyWidth = ObjectiveWidth - ScrollWindow.Gutter;
        public const int BodyHeight = 19, BodyLines = 4;

        sealed class QuestRow
        {
            public QuestNotes Quest;
            public RectTransform Root;
            public SetupText Name, SecondLine, Badge;
            public Image Stripe;
        }

        Texture2D font;
        protected override Texture2D Font => font;
        CaptainLog log;
        readonly Button[] tabs = new Button[3];
        readonly List<QuestRow> quests = new();
        readonly List<LogEntry> clues = new();
        // Each clue spans two successive boundaries, including its wrapped lines.
        readonly List<int> boundaries = new();
        SetupText empty, questRange, clueRange, keysHint, clueHeading, pin;
        RectTransform details;
        ScrollWindow questList, clueList;
        QuestRow selected;
        int clueHeight, first, last, questTop, questBottom;
        bool readingClues, dirty;

        internal static CaptainLogPanel Create(Transform parent, Texture2D font, CaptainLog log)
        {
            var root = Rect(parent, "Captain log panel", 0, 0, 0, 0);
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            var panel = root.gameObject.AddComponent<CaptainLogPanel>();
            panel.font = font;
            panel.log = log;
            root.gameObject.SetActive(false);
            return panel;
        }

        internal void Open()
        {
            gameObject.SetActive(true);
            if (!questList) Build();
            Filter(1); // Open quests
        }

        internal bool Close()
        {
            gameObject.SetActive(false);
            bool changed = dirty;
            dirty = false;
            return changed;
        }

        internal void HandleInput()
        {
            if (selected == null) return;
            if (questList.Tick()) UpdateQuestRange();
            if (clueList.Tick()) Observe();
            int horizontal = MenuBindings.Horizontal, vertical = MenuBindings.Vertical;
            int page = MenuBindings.Page;
            var keys = Keyboard.current;
            bool home = keys?.homeKey.wasPressedThisFrame == true;
            bool end = keys?.endKey.wasPressedThisFrame == true;
            if (horizontal != 0) FocusList(horizontal > 0);
            else if (readingClues)
            {
                if (vertical != 0) ScrollClues(vertical);
                else if (page != 0)
                {
                    int edge = Mathf.Clamp(clueList.Target + page*clueHeight,0,clueList.Limit);
                    clueList.ScrollTo(boundaries[page < 0 ? AtOrAfter(edge) : AtOrBefore(edge)]);
                }
                else if (home || end)
                {
                    clueList.ScrollTo(home ? 0 : clueList.Limit,true);
                    Observe();
                }
            }
            else if (page != 0) ScrollQuests(page*VisibleQuests);
            else if (home || end) Select(home ? quests[0] : quests[^1]);
            else if (vertical != 0)
            {
                // Resume from the visible names after browsing away from the
                // current quest with a wheel, drag or page key.
                int top = questList.Target/QuestHeight;
                int index = quests.IndexOf(selected);
                if (index < top || index >= top+VisibleQuests)
                    index = vertical > 0 ? top : top+VisibleQuests-1;
                else index += vertical;
                Select(quests[Mathf.Clamp(index,0,quests.Count-1)]);
            }
        }

        public void OnScroll(PointerEventData e)
        {
            if (selected == null || PauseMenu.Blocked || e.scrollDelta.y == 0) return;
            int step = e.scrollDelta.y > 0 ? -1 : 1;
            if (RectTransformUtility.RectangleContainsScreenPoint(details,e.position,e.enterEventCamera))
                ScrollClues(step);
            else if (RectTransformUtility.RectangleContainsScreenPoint((RectTransform)questList.transform,e.position,e.enterEventCamera))
                ScrollQuests(step);
        }

        SetupText Line(Transform parent, string value, int x, int y, int width, int height,
            Color color, bool left = true)
        {
            var label = Label(parent, value, x, y, width, left);
            label.rectTransform.sizeDelta = new Vector2(width, height);
            label.color = color;
            return label;
        }

        Button Command(Transform parent, string name, string label, int x, int y, int width,
            Action click, int height = 43, int fontHeight = 21)
        {
            var button = Choice(parent, label, x, y, width, click, height, fontHeight:fontHeight);
            button.name = name;
            return button;
        }

        void Build()
        {
            string[] filters = { Text("All","Все"), Text("Open","В работе"), Text("Closed","Закрыты") };
            const int gap = 6, allWidth = 72, statusWidth = (QuestWidth-allWidth-2*gap)/2;
            int x = QuestX-QuestWidth/2;
            for (int i = 0; i < tabs.Length; ++i)
            {
                int index = i;
                int width = i == 0 ? allWidth : statusWidth;
                tabs[i] = Command(transform,"Filter " + i,filters[i],x+width/2,124,width,() => Filter(index),34,17);
                x += width+gap;
            }
            var view = Rect(transform,"Quest viewport",QuestX,-94,QuestWidth,Height);
            questList = ScrollWindow.Create(view,"Quest list","quests",ScrollQuests,DragQuests);
            empty = Line(transform,"",0,-94,700,24,Muted,false);
            questRange = Line(transform,"",QuestX,-328,QuestWidth,19,Silver);
            keysHint = Line(transform,"",-6,-328,308,17,Muted,false);
            clueRange = Line(transform,"",306,-328,288,18,Muted,false);
        }

        void Filter(int filter)
        {
            foreach (var row in quests)
            {
                row.Root.gameObject.SetActive(false);
                Destroy(row.Root.gameObject);
            }
            quests.Clear();
            selected = null;
            foreach (var quest in log.Quests())
                if (filter == 0 || quest.Closed == (filter == 2))
                    quests.Add(BuildQuest(quest));
            for (int i = 0; i < tabs.Length; ++i)
                tabs[i].GetComponent<MenuButton>().caption.color = i == filter ? Amber : Silver;
            empty.gameObject.SetActive(quests.Count == 0);
            empty.Text = filter switch {
                1 => Text("No open quests.","Нет активных заданий."),
                2 => Text("No closed quests yet.","Закрытых заданий пока нет."),
                _ => Text("No reports to show.","Записей пока нет.")
            };
            LayoutQuests();
            if (quests.Count > 0) Select(quests[0]);
            else ClearDetails();
        }

        QuestRow BuildQuest(QuestNotes quest)
        {
            var row = new QuestRow { Quest = quest };
            const int width = QuestWidth - ScrollWindow.Gutter;
            var button = Command(questList.Content,"","",0,0,width,() => Select(row),QuestHeight-4);
            row.Root = (RectTransform)button.transform;
            row.Root.anchorMin = row.Root.anchorMax = new Vector2(.5f,1);
            row.Stripe = Tint(Rect(row.Root,"Status",3-width/2,0,6,QuestHeight-4),Edge);
            row.Name = Line(row.Root,"",-21,0,NameWidth,19,Silver);
            row.SecondLine = Line(row.Root,"",-21,-10,NameWidth,19,Silver);
            row.Badge = Line(row.Root,Text("NEW","НОВ."),100,0,38,15,Cyan,false);
            return row;
        }

        void LayoutQuests()
        {
            for (int i = 0; i < quests.Count; ++i)
            {
                var row = quests[i];
                row.Root.name = "Quest " + i;
                row.Root.anchoredPosition = new Vector2(-ScrollWindow.Gutter/2,-i*QuestHeight-QuestHeight/2);
                string title = (row.Quest == log.Pinned ? "* " : "") + row.Quest.Title;
                var lines = SetupText.Wrap(title,NameWidth,19);
                row.Name.Text = lines[0];
                row.Name.rectTransform.anchoredPosition = new Vector2(-21,lines.Count > 1 ? 10 : 0);
                row.SecondLine.Text = title[lines[0].Length..].TrimStart();
                StyleQuest(row);
            }
            questList.Layout(quests.Count*QuestHeight);
            questTop = -1;
            UpdateQuestRange();
        }

        void StyleQuest(QuestRow row)
        {
            var quest = row.Quest;
            row.Name.color = row.SecondLine.color = row == selected ? Amber : Silver;
            row.Stripe.color = quest.Outcome == "lost" ? Warning : quest.Closed ? Green : row == selected ? Amber : Edge;
            row.Badge.gameObject.SetActive(quest.Unread);
        }

        void Select(QuestRow row)
        {
            int top = quests.IndexOf(row)*QuestHeight;
            if (top < questList.Target) questList.ScrollTo(top);
            else if (top + QuestHeight > questList.Target + Height) questList.ScrollTo(top + QuestHeight - Height);
            if (row != selected)
            {
                var previous = selected;
                selected = row;
                if (previous != null) StyleQuest(previous);
                ClearDetails();
                BuildDetails(row.Quest);
                StyleQuest(row);
            }
            FocusList(false);
        }

        void TogglePin()
        {
            var quest = selected.Quest;
            log.Pin(log.Pinned == quest ? null : quest.Id);
            dirty = true;
            var order = log.Quests();
            quests.Sort((a,b) => order.IndexOf(a.Quest).CompareTo(order.IndexOf(b.Quest)));
            LayoutQuests();
            Select(selected);
            pin.Text = PinLabel(quest);
        }

        string PinLabel(QuestNotes quest) => quest == log.Pinned ? Text("Unpin","Открепить") : Text("Pin","Закрепить");

        void ClearDetails()
        {
            if (details)
            {
                details.gameObject.SetActive(false);
                Destroy(details.gameObject);
                details = null;
            }
            clues.Clear();
            boundaries.Clear();
            keysHint.Text = clueRange.Text = "";
        }

        void BuildDetails(QuestNotes quest)
        {
            details = Rect(transform,quest.Id,DetailX,-94,DetailWidth,Height);
            Tint(details,Color.clear).raycastTarget = true;
            Tint(Rect(details,"Divider",-DetailWidth/2-10,0,2,Height),Edge);
            Line(details,quest.Title,-78,171,400,23,Amber);
            if (quest.Closed)
                Line(details,quest.Outcome == "lost" ? Text("Lost","Провалено") : Text("Completed","Завершено"),
                    205,171,146,19,quest.Outcome == "lost" ? Warning : Green,false);
            else
                pin = Command(details,"Pin quest",PinLabel(quest),205,171,146,TogglePin,38,19)
                    .GetComponent<MenuButton>().caption;

            // Only the latest delivered task stays fixed. Earlier instructions
            // remain in the history in the order the captain received them.
            int goal = -1;
            for (int i = quest.Notes.Count-1; i >= 0; --i)
                if (quest.Notes[i].Kind == "task") { goal = i; break; }
            int top = 48;
            if (goal >= 0)
            {
                var entry = quest.Notes[goal];
                top += BuildEntry(details,entry,goal,top,true);
                Read(entry);
            }
            else
            {
                Line(details,Text("GOAL","ЦЕЛЬ"),-226,122,104,17,Amber);
                Line(details,Text("No goal recorded.","Цель не указана."),38,122,448,19,Muted);
                top += 44;
            }

            int count = quest.Notes.Count - (goal >= 0 ? 1 : 0);
            clueHeading = Line(details,Text("CLUES  ","ПОДСКАЗКИ  ") + count,0,Height/2-top-16,DetailWidth,17,Cyan);
            top += 32;
            clueHeight = Height - top;
            var view = Rect(details,"Clue viewport",0,-top/2,DetailWidth,clueHeight);
            clueList = ScrollWindow.Create(view,"Clue list","clues",ScrollClues,DragClues);
            boundaries.Add(0);
            for (int i = 0; i < quest.Notes.Count; ++i)
            {
                if (i == goal) continue;
                var entry = quest.Notes[i];
                clues.Add(entry);
                int height = BuildEntry(clueList.Content,entry,i,boundaries[^1],false);
                boundaries.Add(boundaries[^1]+height);
            }
            if (count == 0)
                Line(view,Text("No clues yet.","Подсказок пока нет."),0,clueHeight/2-24,DetailWidth,19,Muted);
            // Settle on a whole clue even at the end of a variable-height list.
            int limit = boundaries[AtOrAfter(boundaries[^1]-clueHeight)];
            clueList.Layout(clueHeight+limit);
            if (limit > 0) keysHint.Text = Text("Left / right to switch lists","Влево / вправо — сменить список");
            first = last = -1;
            Observe();
        }

        int BuildEntry(Transform parent, LogEntry entry, int index, int top, bool goal)
        {
            int width = goal ? ObjectiveWidth : BodyWidth;
            var lines = SetupText.Wrap(entry.Text,width,BodyHeight);
            int height = 38 + lines.Count*22;
            var row = Rect(parent,(goal ? "Objective " : "Clue ") + index,goal ? 0 : -ScrollWindow.Gutter/2,
                -top-height/2,width+24,height-4);
            row.anchorMin = row.anchorMax = new Vector2(.5f,1);
            if (goal) Tint(Rect(row,"Accent",-width/2-10,0,4,height-10),Amber);
            else Tint(row,Graphite);

            int meta = height/2-17;
            var (kind,color) = goal ? (Text("GOAL","ЦЕЛЬ"),Amber) : Style(entry.Kind);
            Line(row,kind,40-width/2,meta,80,16,color);
            bool location = !string.IsNullOrEmpty(entry.Coordinates);
            int right = width/2 - (location ? 164 : 0);
            int sourceWidth = right-100 + width/2-86;
            Line(row,entry.Source,86-width/2+sourceWidth/2,meta,sourceWidth,16,Silver);
            Line(row,CampaignClock.DateOf(entry.Day).ToString(Text("yyyy-MM-dd","dd.MM.yyyy")),
                right-46,meta,92,16,Muted,false);
            if (location)
            {
                var copy = Command(row,"Coordinates " + entry.Quest + " " + index,entry.Coordinates,
                    width/2-79,meta,158,() => GUIUtility.systemCopyBuffer = entry.Coordinates,26,16);
                copy.onClick.AddListener(() => copy.GetComponent<MenuButton>().caption.Text = Text("Copied","Скопировано"));
            }
            for (int i = 0; i < lines.Count; ++i)
                Line(row,lines[i],0,meta-24-i*22,width,BodyHeight,Silver);
            return height;
        }

        void FocusList(bool right)
        {
            readingClues = right && clueList.Limit > 0;
            questRange.color = readingClues ? Muted : Cyan;
            clueHeading.color = readingClues ? Amber : Cyan;
        }

        void ScrollQuests(int step)
        {
            FocusList(false);
            questList.ScrollTo(questList.Target + step*QuestHeight);
        }

        void DragQuests(int top, bool released)
        {
            FocusList(false);
            questList.DragRows(top,released,QuestHeight);
            UpdateQuestRange();
        }

        void UpdateQuestRange()
        {
            int start = Mathf.CeilToInt(questList.Position/QuestHeight);
            int end = Mathf.FloorToInt((questList.Position+Height)/QuestHeight);
            if (questTop == start && questBottom == end) return;
            questTop = start;
            questBottom = end;
            questRange.Text = Text("Quests  ","Задания  ") +
                (questList.Limit > 0 ? $"{start+1}–{end} / {quests.Count}" : quests.Count.ToString());
        }

        void ScrollClues(int step)
        {
            FocusList(true);
            int index = step < 0 ? AtOrAfter(clueList.Target)-1 : AtOrBefore(clueList.Target)+1;
            if (index >= 0 && index < clues.Count) clueList.ScrollTo(boundaries[index]);
        }

        int AtOrAfter(int y)
        {
            int i = boundaries.BinarySearch(y);
            return i >= 0 ? i : ~i;
        }

        int AtOrBefore(int y)
        {
            int i = boundaries.BinarySearch(y);
            return i >= 0 ? i : ~i-1;
        }

        void DragClues(int top, bool released)
        {
            FocusList(true);
            if (released)
            {
                int above = boundaries[AtOrBefore(top)], below = boundaries[AtOrAfter(top)];
                clueList.ScrollTo(top-above < below-top ? above : below);
            }
            else clueList.ScrollTo(top,true);
            Observe();
        }

        void Read(LogEntry entry)
        {
            if (entry.Read) return;
            log.Read(entry);
            dirty = true;
        }

        void Observe()
        {
            int start = AtOrAfter(Mathf.CeilToInt(clueList.Position));
            int end = AtOrBefore(Mathf.FloorToInt(clueList.Position+clueHeight));
            if (first == start && last == end) return;
            first = start;
            last = end;
            clueRange.Text = clueList.Limit > 0 && first < last ? ScrollWindow.Hint(first+1,last,clues.Count) : "";
            // Scrolling names or partially exposing a clue never marks it read.
            for (int i = first; i < last; ++i) Read(clues[i]);
            selected.Badge.gameObject.SetActive(selected.Quest.Unread);
        }

        static (string,Color) Style(string kind) => kind switch {
            "task" => (Text("PAST GOAL","ПРЕД. ЦЕЛЬ"),Amber),
            "rumor" => (Text("RUMOR","СЛУХ"),Amber),
            "lead" => (Text("LEAD","ЗАЦЕПКА"),Cyan),
            "warning" => (Text("WARNING","УГРОЗА"),Warning),
            "done" => (Text("DONE","ГОТОВО"),Green),
            "lost" => (Text("LOST","ПОТЕРЯ"),Warning),
            _ => (Text("REPORT","ДОКЛАД"),Muted)
        };
    }
}
