using System;
using System.Collections.Generic;
using UQM.Title;
using UnityEngine;
using UnityEngine.EventSystems;
using static UQM.Title.GameLanguage;

namespace UQM.PlanetSurface
{
    // UQM planets/report.c uses a 40 by 12 grid. When more pages follow,
    // the final row carries a centered prompt instead of body text.
    public sealed class ReportPanel : TitlePanel, IPointerClickHandler
    {
        const int Columns = 40, Rows = 12, Cell = 24;
        static readonly Color Grid = new Color32(8, 43, 27, 255);
        static readonly Color Phosphor = new Color32(97, 255, 129, 255);
        readonly List<string> lines = new();
        readonly SetupText[] labels = new SetupText[Rows];
        readonly string[] page = new string[Rows];
        PlanetSurfaceScene scene;
        Action printCharacter;
        Texture2D font;
        protected override Texture2D Font => font;
        SetupText title, action, number;
        int line, row, column, pageNumber;
        int archiveIndex;
        float delay;
        bool instant;
        public bool Printing => row < Rows;

        [Serializable]
        internal struct Bookmark
        {
            public int Archive, Page, Row, Column;
            public float Delay;
            public bool Instant, Russian;
        }

        internal Bookmark Capture() => new() {
            Archive = archiveIndex, Page = pageNumber, Row = row, Column = column,
            Delay = delay, Instant = instant, Russian = GameLanguage.Russian
        };

        internal void Restore(Bookmark saved)
        {
            if (scene.State == PlanetSurfaceScene.Mode.Orbit) Review(saved.Archive);
            else
            {
                var site = scene.Survey.Trip.Pickup;
                Open(site.Name,site.Report);
            }
            // Switching languages reflows the text and changes page breaks.
            if (saved.Russian != GameLanguage.Russian) return;
            while (pageNumber < saved.Page && line < lines.Count) BeginPage();
            instant = saved.Instant;
            if (saved.Row >= Rows) { Complete(); return; }
            for (; row < saved.Row; row++) labels[row].Text = page[row];
            column = Mathf.Clamp(saved.Column,0,page[row].Length);
            labels[row].Text = page[row].Substring(0,column);
            delay = Mathf.Clamp(saved.Delay,0,.55f);
        }

        public static ReportPanel Create(Transform parent, Texture2D atlas, PlanetSurfaceScene scene,
            Action printCharacter = null)
        {
            var area = Rect(parent,"Transmission",0,0,0,0);
            area.anchorMin = Vector2.zero;
            area.anchorMax = Vector2.one;
            Tint(area,new Color(0,0,.03f,.16f)).raycastTarget = true;
            var panel = area.gameObject.AddComponent<ReportPanel>();
            panel.scene = scene;
            panel.printCharacter = printCharacter ?? scene.PrintCharacter;
            panel.font = atlas;
            panel.Build();
            area.gameObject.SetActive(false);
            return panel;
        }

        void Build()
        {
            var window = Rect(transform,"Report",-180,-208,1000,370);
            Tint(window,new Color32(53,145,101,255));
            Tint(Rect(window,"Inset",0,0,996,366),new Color32(4,15,18,255));
            title = Label(window,"",-258,149,444,true);
            title.color = Amber;
            title.rectTransform.sizeDelta = new Vector2(444,25);
            number = Label(window,"",88,149,204);
            number.rectTransform.sizeDelta = new Vector2(204,19);
            var button = Choice(window,"Continue",348,149,264,Next,42,fontHeight:20);
            action = button.GetComponentInChildren<SetupText>();
            var screen = Rect(window,"Readout",0,-23,Columns*Cell,Rows*Cell);
            Tint(screen,new Color32(0,9,3,255));
            for (int i = 0; i <= Columns; ++i)
                Tint(Rect(screen,"Column",(i-Columns/2)*Cell,0,1,Rows*Cell), Grid);
            for (int i = 0; i <= Rows; ++i)
                Tint(Rect(screen,"Row",0,(i-Rows/2)*Cell,Columns*Cell,1), Grid);
            for (int i = 0; i < Rows; ++i)
            {
                var label = labels[i] = Label(screen,"",0,(Rows/2-i)*Cell-Cell/2,Columns*Cell,true);
                label.columns = Columns;
                label.color = Phosphor;
                label.rectTransform.sizeDelta = new Vector2(Columns*Cell,21);
            }
        }

        static string Center(string value) => new string(' ',Mathf.Max(0,(Columns-value.Length)/2)) + value;

        public void Open(string name, string report)
        {
            title.Text = DiscoveryText.Name(name);
            lines.Clear();
            foreach (var paragraph in DiscoveryText.Localize(report).Split('\n'))
            {
                string text = paragraph.Trim();
                if (text.StartsWith("----") || text.StartsWith("!!!!")) text = Center(text);
                while (text.Length > Columns)
                {
                    int split = text.LastIndexOf(' ',Columns);
                    if (split <= 0) split = Columns;
                    lines.Add(text.Substring(0,split));
                    text = text.Substring(split).TrimStart();
                }
                lines.Add(text);
            }
            line = pageNumber = 0;
            instant = false;
            gameObject.SetActive(true);
            BeginPage();
        }

        public void Review(int index = 0)
        {
            var reports = scene.Survey.Reports;
            archiveIndex = index;
            var item = reports[index];
            Open(item.Name,item.Report);
            if (reports.Count > 1) title.Text += $"   {index+1} / {reports.Count}";
        }

        void BeginPage()
        {
            number.Text = Text("Page ","Страница ") + ++pageNumber;
            for (int i = 0; i < Rows; ++i)
            {
                labels[i].Text = "";
                page[i] = i == Rows-1 && lines.Count-line > 1 ? Center(Text("(MORE)","(ДАЛЬШЕ)")) :
                    line < lines.Count ? lines[line++] : "";
            }
            row = column = 0;
            delay = 0;
            action.Text = Text("Show text","Показать текст");
            if (instant) Complete();
        }

        void Complete()
        {
            for (; row < Rows; ++row) labels[row].Text = page[row];
            action.Text = line < lines.Count ? Text("Next page","Далее") : Text("Continue","Продолжить");
        }

        void Update()
        {
            if (PauseMenu.Blocked || !Printing || SceneFade.Busy) return;
            delay -= GameplayTime.Delta;
            while (delay <= 0)
            {
                // Spaces advance the head silently. Pause at the end of each
                // word and longer after punctuation, just as in MakeReport.
                while (column == page[row].Length || page[row][column] == ' ')
                {
                    if (column < page[row].Length) { ++column; continue; }
                    column = 0;
                    if (++row == Rows) { Complete(); return; }
                }
                string text = page[row];
                char c = text[column++];
                labels[row].Text = text.Substring(0,column);
                printCharacter();
                delay += c switch { '.' or '!' or '?' => .5f, ',' => .30f, _ => .05f };
                if (column == text.Length || text[column] == ' ') delay += .05f;
            }
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left) Next();
        }

        public void Next()
        {
            if (Printing)
            {
                instant = true;
                Complete();
            }
            else if (line < lines.Count) BeginPage();
            else if (scene && scene.State == PlanetSurfaceScene.Mode.Orbit && archiveIndex + 1 < scene.Survey.Reports.Count)
                Review(archiveIndex + 1);
            else gameObject.SetActive(false);
        }
    }
}
