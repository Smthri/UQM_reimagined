using System;
using System.Collections.Generic;
using UQM.Campaign;
using UQM.SolarSystem;
using UQM.Title;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static UQM.Title.GameLanguage;

namespace UQM.Hyperspace
{
    // The caller pauses flight while the chart is open. This keeps the ship,
    // fuel range and available targets on the same instant of campaign time.
    public sealed class StarMap : TitlePanel, IScrollHandler
    {
        const int Rows = 12;
        internal static readonly Color Cyan = new Color32(112,222,255,255);
        static readonly Color Muted = new Color32(142,167,207,255);
        static readonly Color Warning = new Color32(255,119,101,255);
        Texture2D font;
        protected override Texture2D Font => font;
        Action close;
        PlayerProfile profile;
        public int Selected { get; private set; } = HyperFlight.Manual;
        internal Vector2 Origin { get; private set; }
        internal int Fuel => profile.Ship.Fuel;
        internal bool Portal { get; private set; }
        internal bool Quasi => !Preview && profile.Transit.Quasi;
        internal bool Preview { get; private set; }
        StarMap otherMap;
        internal int LastQuasi => Portal ? QuasiSpace.Gate : QuasiSpace.Home;
        internal readonly List<(Vector2 center, float radius, string name, Color color)> Regions = new();
        public int RegionCount => Regions.Count;
        readonly List<(AlienRegion race, Vector2 from, Vector2 to, float initial, float final)> reports = new();
        float reportTime, moveTime, resizeTime;
        public bool UpdatingRegions => showRegions && reportTime < moveTime + resizeTime;
        bool showRegions = true;
        Material sky;

        readonly List<StarHeader> results = new();
        readonly List<(int id, SetupText name)> exitNames = new();
        readonly List<(int id, UnityEngine.Rect bounds)> portalLabels = new();
        readonly List<SetupText> tags = new();
        readonly List<(Vector2 point, float padding)> markers = new();
        readonly Button[] rows = new Button[Rows];
        readonly SetupText[] names = new SetupText[Rows], costs = new SetupText[Rows];
        readonly Image[] chips = new Image[Rows];
        readonly SetupText[] horizontal = new SetupText[14], vertical = new SetupText[14];
        StarChart chart;
        SetupText destination, coordinates, stellarClass, required, hint, pointer, zoom;
        SetupText pageLabel, field, count, regionLabel;
        Button launch, instant, previous, next, clear, search, plus, minus, focusTarget;
        Keyboard keyboard;
        bool typing;
        string query = "";
        int page;

        public static StarMap Show(Transform parent, Texture2D font, PlayerProfile profile, Vector2 origin,
            int selected, Action<int> engage, Action<int> instantTravel, Action close)
        {
            var map = Create(parent,font,profile,origin,close);
            map.Build(selected,engage,instantTravel);
            return map;
        }

        static StarMap Create(Transform parent, Texture2D font, PlayerProfile profile, Vector2 origin,
            Action close, StarMap returnMap = null)
        {
            var rect = Rect(parent,"Star chart overlay",0,0,0,0);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            Tint(rect,Backdrop).raycastTarget = true;
            var map = rect.gameObject.AddComponent<StarMap>();
            map.font = font;
            map.profile = profile;
            map.Origin = origin;
            map.close = close;
            map.Preview = returnMap != null;
            map.otherMap = returnMap;
            map.Portal = profile.Quests.Portal.GateOpen;
            return map;
        }

        void Build(int selected, Action<int> engage, Action<int> instantTravel)
        {
            BuildChart();
            BuildList();
            BuildCourse(engage, instantTravel);
            Select(selected, false);
            if (!Quasi) Filter("");
        }

        void SwitchMap()
        {
            // Keep each chart's selection, zoom and scroll position while switching.
            if (!otherMap)
            {
                otherMap = Create(transform.parent,Font,profile,Origin,close,this);
                otherMap.Build(HyperFlight.Manual,null,null);
            }
            gameObject.SetActive(false);
            otherMap.gameObject.SetActive(true);
        }

        SetupText Caption(Transform parent, string text, int x, int y, int width, int height, Color tint, bool left = false)
        {
            var label = Label(parent,text,x,y,width,left);
            label.rectTransform.sizeDelta = new Vector2(width,height);
            label.color = tint;
            return label;
        }

        static string Name(StarHeader star) => star.special == "SOL" ? Text("Sol","Солнце") : star.name;
        static string Homeworld => Text("Arilou homeworld","Родной мир арилоу");
        static string Natural => Text("Natural","Природный");
        static string Amount(int fuel) => $"{fuel / 100f:0.00}";
        static string Location(Vector2 pos) => FormattableString.Invariant($"{pos.x / 10f:0.0} : {pos.y / 10f:0.0}");
        static string Target(int id) => QuasiSpace.Contains(id) ? QuasiSpace.Name(id) :
            id == HyperFlight.Gate ? StarCatalog.PortalName :
            Name(StarCatalog.Find(id));

        void BuildChart()
        {
            var frame = Rect(transform,"Star grid",14,12,680,680);
            Tint(frame,Edge);
            var clip = Rect(frame,"Plot area",0,0,676,676);
            sky = new Material(Resources.Load<Shader>("ChartSky"));
            if (Quasi) sky.SetFloat("_Quasi",1);
            Tint(clip,Color.white).material = sky;
            clip.gameObject.AddComponent<RectMask2D>();
            chart = Rect(clip,"Chart",0,0,676,676).gameObject.AddComponent<StarChart>();
            for (int i = 0; i < horizontal.Length; ++i)
            {
                horizontal[i] = Caption(frame,"",0,0,50,16,Muted);
                vertical[i] = Caption(frame,"",0,0,50,16,Muted);
            }
            pointer = Caption(frame,"",0,364,660,20,Silver);
            minus = MenuButton.Create(frame,"Zoom out",-317,-389,42,40,"-",() => chart.Zoom(-1),25);
            zoom = Caption(frame,"",-264,-389,56,20,Cyan);
            plus = MenuButton.Create(frame,"Zoom in",-211,-389,42,40,"+",() => chart.Zoom(1),25);
            Choice(frame,Quasi ? "Overview" : "Galaxy",-122,-389,120,chart.Overview,40,"Вся карта",18);
            Choice(frame,"Center ship",6,-389,120,() => chart.View(Origin,Math.Max(2,chart.Level)),40,"К кораблю",18)
                .interactable = !Preview;
            // The target button also brings a selected star back after dragging off course.
            focusTarget = Choice(frame,"Target",115,-389,82,() => chart.Focus(Selected),40,"Цель",18);
            if (Quasi)
                Choice(frame,"All exits",251,-389,174,() => chart.View(QuasiSpace.Center,3),
                    40,"Все выходы",18);
            else
            {
                regionLabel = MenuButton.Create(frame,"Regions",251,-389,174,40,"Regions",CycleRegions,18)
                    .GetComponent<MenuButton>().caption;
                ReadReports();
                RefreshRegions();
            }
            chart.Initialize(this);
        }

        void CycleRegions()
        {
            showRegions = !showRegions;
            reportTime = moveTime + resizeTime;
            RefreshRegions();
            chart.Refresh();
        }

        // pstarmap.c moves each known sphere from its previous chart position
        // before changing its size. Animate fleets together so the chart stays
        // usable even after a long absence. Closing or hiding skips the replay.
        void ReadReports()
        {
            foreach (var region in AlienRegion.All)
            {
                if (!region.Known(profile)) continue;
                float radius = region.Radius(profile);
                if (radius >= AlienRegion.Infinite) continue;
                var to = region.Center(profile);
                var (from,initial) = Preview ? (to,radius) : profile.Story.ChartReport(region.Race);
                if (initial <= 0 && radius <= 0) continue;
                reports.Add((region,from,to,initial,radius));
                float distance = Vector2.Distance(from,to);
                if (distance > 0) moveTime = Mathf.Max(moveTime,Mathf.Clamp(distance / 5000,.15f,.85f));
                if (initial != radius) resizeTime = Mathf.Max(resizeTime,Mathf.Clamp(Mathf.Abs(radius-initial) / 3000,.15f,.5f));
            }
        }

        void RefreshRegions()
        {
            regionLabel.Text = showRegions ? Text("Known regions","Известные зоны") : Text("Regions off","Зоны скрыты");
            Regions.Clear();
            if (!showRegions) return;
            float move = reportTime >= moveTime ? 1 : Mathf.SmoothStep(0,1,reportTime / moveTime);
            float resize = reportTime >= moveTime + resizeTime ? 1 :
                resizeTime == 0 ? 0 : Mathf.SmoothStep(0,1,(reportTime - moveTime) / resizeTime);
            foreach (var (race,from,to,initial,final) in reports)
            {
                float radius = Mathf.Lerp(initial,final,resize);
                if (radius > 0) Regions.Add((Vector2.Lerp(from,to,move),radius,race.Name,race.Color));
            }
        }

        internal void Axes()
        {
            zoom.Text = $"{chart.Magnification:0.#}x";
            minus.interactable = chart.Level > 0;
            plus.interactable = chart.Level < StarChart.MaxLevel;
            for (int axis = 0; axis < 2; ++axis)
            {
                var labels = axis == 0 ? horizontal : vertical;
                int i = 0;
                foreach (int value in chart.Ticks(axis))
                {
                    float pos = chart.Project(Vector2.one * value)[axis];
                    var label = labels[i++];
                    label.gameObject.SetActive(true);
                    label.rectTransform.anchoredPosition = axis == 0 ? new Vector2(pos,-355) : new Vector2(-369,pos);
                    label.Text = FormattableString.Invariant($"{value / 10f:0.#}");
                }
                while (i < labels.Length) labels[i++].gameObject.SetActive(false);
            }
            MarkStars();
        }

        // Place the two route labels first, then regions, then nearby stars.
        void MarkStars()
        {
            int used = 0;
            bool Clear(Vector2 at, int width)
            {
                for (int i = 0; i < used; ++i)
                {
                    var rect = tags[i].rectTransform;
                    var gap = at - rect.anchoredPosition;
                    if (Mathf.Abs(gap.x) < (width+rect.sizeDelta.x)*.5f+4 && Mathf.Abs(gap.y) < 22) return false;
                }
                return true;
            }
            void Place(Vector2 at, string title, Color color, int width, int height)
            {
                if (used == tags.Count)
                {
                    var label = Caption(chart.transform,"",0,0,width,height,Silver);
                    label.gameObject.AddComponent<Outline>().effectColor = Color.black;
                    tags.Add(label);
                }
                var tag = tags[used++];
                tag.gameObject.SetActive(true);
                tag.rectTransform.sizeDelta = new Vector2(width,height);
                tag.rectTransform.anchoredPosition = at;
                tag.color = color;
                if (tag.Text != title) tag.Text = title;
            }
            void Tag(Vector2 point, string title, Color color, bool below = false)
            {
                if (!chart.rectTransform.rect.Contains(point)) return;
                if (Mathf.Abs(point.y) > 296) below = point.y > 0;
                var at = new Vector2(Mathf.Clamp(point.x,-258,258),point.y + (below ? -30 : 30));
                if (Clear(at,148)) Place(at,title,color,148,18);
            }
            var ship = chart.Project(Origin);
            if (!Quasi && chart.GridLevel >= 2)
            {
                // Put both names on the outside of the route.
                bool north = !Preview && Selected != HyperFlight.Manual && HyperFlight.Target(Selected).y >= Origin.y;
                if (Selected != HyperFlight.Manual)
                    Tag(chart.Project(HyperFlight.Target(Selected)),Target(Selected),Amber,!north);
                if (!Preview) Tag(ship,profile.Ship.ShipName,Cyan,north);
                if (Portal && Selected != HyperFlight.Gate)
                    Tag(chart.Project(StarCatalog.Portal),Target(HyperFlight.Gate),Cyan);
            }
            // Search outward for the closest open patch, keeping markers
            // readable in overlapping spheres and dense portal clusters.
            void NearbyLabel(Vector2 point, float radius, string name, Color color, int id = HyperFlight.Manual)
            {
                if (!chart.rectTransform.rect.Contains(point)) return;
                int width = Mathf.Min(148,name.Length*9+4);
                float bound = 334-width*.5f;
                bool numbered = id >= QuasiSpace.First && id < QuasiSpace.Home;
                for (int distance = 0; distance < Mathf.Min(radius+28,114); distance += Quasi ? 2 : 10)
                for (int i = 0; i < (distance == 0 ? 1 : 16); ++i)
                {
                    float angle = i*Mathf.PI/8;
                    var at = point + distance*new Vector2(Mathf.Sin(angle),Mathf.Cos(angle));
                    at.x = Mathf.Clamp(at.x,-bound,bound);
                    if (Mathf.Abs(at.y) > 326 || !Clear(at,width)) continue;
                    bool blocked = false;
                    foreach (var (p,padding) in markers)
                    {
                        // Each number must sit clearly closer to its own ring
                        // than to a neighboring portal, even at overview scale.
                        bool ambiguous = numbered && p != point && p != ship &&
                            (p-at).sqrMagnitude < (distance+7)*(distance+7);
                        if (!ambiguous && (Mathf.Abs(p.x-at.x) >= width*.5f+padding ||
                            Mathf.Abs(p.y-at.y) >= 9+padding)) continue;
                        blocked = true;
                        break;
                    }
                    if (blocked) continue;
                    Place(at,name,color,width,16);
                    if (id != HyperFlight.Manual)
                        portalLabels.Add((id,new UnityEngine.Rect(at.x-width*.5f,at.y-8,width,16)));
                    return;
                }
            }
            // Let the rings move continuously without jumping their
            // labels between adjacent stars during the zoom.
            if (chart.Settled && !UpdatingRegions && Regions.Count > 0)
            {
                markers.Clear();
                if (!Preview) markers.Add((ship,20));
                if (Selected != HyperFlight.Manual) markers.Add((chart.Project(HyperFlight.Target(Selected)),14));
                if (Portal) markers.Add((chart.Project(StarCatalog.Portal),10));
                foreach (var star in StarCatalog.All)
                {
                    var p = chart.Project(StarCatalog.Position(star));
                    if (chart.rectTransform.rect.Contains(p)) markers.Add((p,4));
                }
                foreach (var region in Regions)
                    NearbyLabel(chart.Project(region.center),region.radius*chart.Scale,region.name,region.color);
            }
            portalLabels.Clear();
            if (Quasi && chart.Settled && chart.GridLevel >= 2)
            {
                // Compact numbers match the exit table. Keep the reticle
                // and the closely spaced southern portals clear of labels.
                markers.Clear();
                markers.Add((ship,20));
                for (int id = QuasiSpace.First; id <= LastQuasi; ++id)
                    markers.Add((chart.Project(HyperFlight.Target(id)),id == Selected ? 14 : 9));
                for (int id = LastQuasi; id >= QuasiSpace.First; --id)
                {
                    string name = id == QuasiSpace.Gate && chart.GridLevel == 2 ? Natural :
                        id >= QuasiSpace.Home ? Target(id) : (id-QuasiSpace.First+1).ToString("00");
                    var tint = id == Selected ? Amber : id == QuasiSpace.Gate ? Cyan : Silver;
                    NearbyLabel(chart.Project(HyperFlight.Target(id)),20,name,tint,id);
                }
                NearbyLabel(ship,40,profile.Ship.ShipName,Cyan);
            }
            if (!Quasi && chart.GridLevel >= 3)
                foreach (var star in StarCatalog.All)
                {
                    var point = chart.Project(StarCatalog.Position(star));
                    if (star.id != Selected && (Preview || (point-ship).sqrMagnitude > 18*18))
                        Tag(point,Name(star),Silver);
                }
            for (int i = used; i < tags.Count; ++i) tags[i].gameObject.SetActive(false);
        }

        internal int PickPortalLabel(Vector2 point)
        {
            foreach (var (id,bounds) in portalLabels)
                if (bounds.Contains(point)) return id;
            return HyperFlight.Manual;
        }

        internal void Point(int id, Vector2? position)
        {
            pointer.Text = id != -1 ? Target(id) + "     " + Location(HyperFlight.Target(id)) :
                position.HasValue ? Location(position.Value) :
                Quasi ? Text("Choose a destination     /     Drag to pan     /     Scroll to zoom",
                    "Выберите цель     /     Перетащите карту     /     Колесо меняет масштаб") :
                Text("Click a star to select     /     Drag to pan     /     Scroll to zoom",
                     "Выберите звезду     /     Перетащите карту     /     Колесо меняет масштаб");
            if (id != -1 || position.HasValue)
            {
                var point = id != -1 ? HyperFlight.Target(id) : position.Value;
                foreach (var region in Regions)
                    if ((point-region.center).sqrMagnitude <= region.radius*region.radius)
                        pointer.Text += "     " + region.name;
            }
            pointer.color = id != -1 ? Amber : Muted;
        }

        void BuildList()
        {
            var list = Rect(transform,"Destinations",-553,0,326,790);
            MenuFrame.Mount(list,slim:true);
            if (Quasi)
            {
                Caption(list,Text("HyperSpace exits","Выходы в гиперпространство"),0,356,294,28,Amber);
                Caption(list,Text("PORTAL","ПОРТАЛ"),-79,304,119,17,Cyan);
                Caption(list,Text("ARRIVAL","ПРИБЫТИЕ"),55,304,136,17,Muted);
                for (int id = QuasiSpace.First; id <= LastQuasi; ++id)
                {
                    if (id == QuasiSpace.Home) continue;
                    int target = id;
                    bool gate = id == QuasiSpace.Gate;
                    string key = gate ? "Select portal" : $"Select portal {id-QuasiSpace.First+1:00}";
                    var row = Choice(list,"",0,265-42*exitNames.Count,292,() => Select(target,true),38);
                    row.name = key;
                    Tint(Rect(row.transform,"Portal color",-142,0,7,38),gate ? Cyan : StarChart.Green);
                    exitNames.Add((id,Caption(row.transform,gate ? Natural : Target(id),-72,0,104,19,Silver,true)));
                    Caption(row.transform,Location(QuasiSpace.Exit(id)),55,0,134,18,Cyan);
                }
                MenuEntrance.Play(list);
                return;
            }
            Caption(list,Text("Star systems","Звёздные системы"),-31,360,224,28,Amber,true);
            count = Caption(list,"",117,360,60,22,Muted);
            var input = Rect(list,"Find a star",-25,302,242,44);
            var background = Tint(input,Graphite);
            background.raycastTarget = true;
            search = input.gameObject.AddComponent<Button>();
            search.targetGraphic = background;
            search.onClick.AddListener(search.Select);
            field = Caption(input,"",0,0,214,20,Muted,true);
            clear = MenuButton.Create(list,"Clear",124,302,44,44,"x",() => Filter(""),18);
            if (!Preview)
            {
                Caption(list,Text("NEAREST FIRST","ПО РАССТОЯНИЮ"),-46,250,196,17,Cyan,true);
                Caption(list,Text("FUEL","ТОПЛИВО"),104,250,80,17,Muted);
            }
            for (int i = 0; i < Rows; ++i)
            {
                int index = i;
                var row = rows[i] = Choice(list,"",0,214 - 43 * i,292,
                    () => Select(results[page * Rows + index].id,true),39);
                chips[i] = Tint(Rect(row.transform,"Star color",-142,0,7,39),Silver);
                names[i] = Caption(row.transform,"",Preview ? 0 : -35,0,Preview ? 248 : 177,20,Silver,true);
                if (!Preview) costs[i] = Caption(row.transform,"",90,0,72,18,Cyan);
            }
            Tint(Rect(list,"Divider",0,-296,292,2),Edge);
            previous = Choice(list,"Previous",-96,-344,100,() => Page(-1),44,"Назад",20);
            next = Choice(list,"Next",96,-344,100,() => Page(1),44,"Далее",20);
            pageLabel = Caption(list,"",0,-344,88,18,Silver);
            if (!Preview) MenuEntrance.Play(list);
        }

        void RefreshField()
        {
            field.Text = typing ? query + "|" : query.Length > 0 ? query : Text("Find a star","Поиск звезды");
            field.color = typing ? Cyan : query.Length > 0 ? Silver : Muted;
        }

        void Filter(string value)
        {
            query = value;
            clear.interactable = query.Length > 0;
            RefreshField();
            results.Clear();
            foreach (var star in StarCatalog.All)
                if (star.name.Contains(query,StringComparison.OrdinalIgnoreCase) ||
                    Name(star).Contains(query,StringComparison.OrdinalIgnoreCase))
                    results.Add(star);
            float Distance(StarHeader s) => (StarCatalog.Position(s) - Origin).sqrMagnitude;
            if (Preview) results.Sort((a,b) => string.Compare(Name(a),Name(b),StringComparison.OrdinalIgnoreCase));
            else results.Sort((a,b) => Distance(a).CompareTo(Distance(b)));
            count.Text = results.Count.ToString();
            page = 0;
            Page(0);
        }

        void Page(int delta)
        {
            int last = (results.Count-1)/Rows;
            page = Mathf.Clamp(page+delta,0,last);
            previous.interactable = page > 0;
            next.interactable = page < last;
            pageLabel.Text = results.Count == 0 ? Text("No match","Не найдено") : $"{page+1} / {last+1}";
            for (int i = 0; i < Rows; ++i)
            {
                int index = page*Rows+i;
                rows[i].gameObject.SetActive(index < results.Count);
                if (index >= results.Count) continue;
                var star = results[index];
                rows[i].name = star == StarCatalog.Sol ? "Listed Sol" : "Select " + star.name;
                names[i].Text = Name(star);
                names[i].color = Selected == star.id ? Amber : Silver;
                chips[i].color = StarChart.SpectralColor(star);
                if (Preview) continue;
                int cost = HyperFlight.FuelCost(Origin,star.id);
                costs[i].Text = Amount(cost);
                costs[i].color = cost <= Fuel ? Cyan : Muted;
            }
        }

        public void OnScroll(PointerEventData e)
        {
            if (!Quasi && e.scrollDelta.y != 0) Page(e.scrollDelta.y < 0 ? 1 : -1);
        }

        void BuildCourse(Action<int> engage, Action<int> instantTravel)
        {
            var panel = Rect(transform,"Course",539,0,338,790);
            MenuFrame.Mount(panel,slim:true);
            bool canSwitch = profile.Transit.Quasi;
            Caption(panel,Quasi ? Text("QuasiSpace","Квазипространство") :
                Text("HyperSpace","Гиперпространство"),canSwitch ? -30 : 0,356,canSwitch ? 236 : 300,32,Amber);
            if (canSwitch)
            {
                var button = MenuButton.Create(panel,"Switch map",120,356,52,42,"",SwitchMap);
                for (int d = -1; d <= 1; d += 2)
                {
                    Tint(Rect(button.transform,"Arrow",0,7*d,24,4),Cyan);
                    for (int i = -2; i <= 2; ++i)
                        Tint(Rect(button.transform,"Arrowhead",d*(12-3*Math.Abs(i)),7*d+3*i,4,4),Cyan);
                }
            }
            Caption(panel,profile.Clock.Date.ToString(Text("yyyy-MM-dd","dd.MM.yyyy")),0,313,300,21,Muted);
            Tint(Rect(panel,"Divider",0,281,298,2),Edge);
            Caption(panel,profile.Ship.ShipName,0,244,294,26,Cyan);
            Caption(panel,Preview ? Text("QuasiSpace","Квазипространство") : Location(Origin),0,209,294,22,Silver);
            Caption(panel,Text("Fuel aboard","Запас топлива"),-48,165,196,21,Silver,true);
            Caption(panel,Amount(Fuel),98,165,96,23,Cyan);
            var gauge = Rect(panel,"Fuel range",0,137,292,7);
            Tint(gauge,Graphite);
            var fill = Rect(gauge,"Fuel",0,0,0,0);
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = new Vector2(Fuel/(float)profile.Ship.FuelCapacity,1);
            Tint(fill,Cyan);
            if (Quasi)
                MenuButton.Create(panel,"Select Arilou",0,87,292,43,Homeworld,
                    () => Select(QuasiSpace.Home,true),21);
            else
            {
                MenuButton.Create(panel,"Select Sol",Portal ? -95 : 0,87,Portal ? 102 : 292,43,
                    Name(StarCatalog.Sol),() => Select(StarCatalog.Sol.id,true),21);
                if (Portal)
                    MenuButton.Create(panel,"Select portal",56,87,180,43,StarCatalog.PortalName,
                        () => Select(HyperFlight.Gate,true),20);
            }
            Tint(Rect(panel,"Divider",0,38,298,2),Edge);
            Caption(panel,Text("DESTINATION","ПУНКТ НАЗНАЧЕНИЯ"),0,5,294,17,Muted);
            destination = Caption(panel,"",0,-36,298,28,Amber);
            stellarClass = Caption(panel,"",0,-72,298,19,Silver);
            coordinates = Caption(panel,"",0,-105,298,22,Silver);
            if (Quasi)
                required = Caption(panel,"",0,-156,294,23,Cyan);
            else if (!Preview)
            {
                Caption(panel,Text("Fuel required","Расход топлива"),-48,-156,196,21,Silver,true);
                required = Caption(panel,"",98,-156,96,23,Cyan);
            }
            hint = Caption(panel,"",0,-206,298,19,Muted);
            launch = Choice(panel,"Engage",0,-269,292,() => Finish(engage),56,"Автопилот",27);
            if (!Quasi && !Preview)
            {
                instant = Choice(panel,"Instant travel",0,-294,292,() => Finish(instantTravel),44,"Мгновенный прыжок",23);
                LayoutTravel();
            }
            Choice(panel,"Back",0,-344,292,() => Finish(),46,"Назад",21);
            if (!Preview) MenuEntrance.Play(panel);
        }

        void LayoutTravel()
        {
            bool developerMode = TitleSettings.DeveloperMode;
            instant.gameObject.SetActive(developerMode);
            var button = (RectTransform)launch.transform;
            button.anchoredPosition = new Vector2(0, developerMode ? -244 : -269);
            button.sizeDelta = new Vector2(292, developerMode ? 44 : 56);
        }

        internal void Select(int id, bool focus)
        {
            if (Quasi) SelectQuasi(id);
            else SelectHyper(id);
            focusTarget.interactable = Selected != HyperFlight.Manual;
            if (focus) chart.Focus(Selected);
            else
            {
                MarkStars();
                chart.SetVerticesDirty();
            }
        }

        void SelectQuasi(int id)
        {
            bool valid = id >= QuasiSpace.First && id <= LastQuasi;
            Selected = valid ? id : HyperFlight.Manual;
            destination.Text = valid ? Target(id) : Text("Choose a destination","Выберите цель");
            stellarClass.Text = !valid ? "" : id == QuasiSpace.Home ? Homeworld :
                Text("Exit to HyperSpace","Выход в гиперпространство");
            coordinates.Text = valid ? Location(HyperFlight.Target(id)) : "";
            required.Text = valid && id != QuasiSpace.Home ?
                Text("Arrival   ","Прибытие   ") + Location(QuasiSpace.Exit(id)) : "";
            hint.Text = Text("No fuel required","Топливо не расходуется");
            launch.interactable = valid;
            foreach (var (exit,name) in exitNames)
                name.color = exit == Selected ? Amber : Silver;
        }

        void SelectHyper(int id)
        {
            var star = StarCatalog.Find(id);
            if (star == null && !(id == HyperFlight.Gate && Portal)) id = -1;
            Selected = id;
            bool here = !profile.Transit.Active && id >= 0 && profile.CurrentStar == id;
            destination.Text = id == -1 ? Text("Select a star","Выберите звезду") : Target(id);
            stellarClass.Text = star != null ? FlightHud.StarClass(star) : "";
            stellarClass.color = star == null ? Cyan : StarChart.SpectralColor(star);
            coordinates.Text = id == -1 ? "" : Location(HyperFlight.Target(id));
            for (int i = 0; i < Rows && page*Rows+i < results.Count; ++i)
                names[i].color = results[page*Rows+i].id == id ? Amber : Silver;
            if (Preview)
            {
                launch.interactable = false;
                return;
            }
            int cost = id == -1 ? 0 : HyperFlight.FuelCost(Origin,id);
            required.Text = id == -1 ? "-" : Amount(cost);
            required.color = cost > Fuel ? Warning : Cyan;
            hint.color = cost > Fuel ? Warning : Muted;
            hint.Text = here ? Text("Current system","Текущая система") :
                cost > Fuel ? Text("Not enough fuel for autopilot","Мало топлива для автопилота") :
                id == -1 ? "" : Text("Est. fuel remaining   ","Примерный остаток   ") + Amount(Fuel-cost);
            launch.interactable = id != -1 && !here && cost <= Fuel;
            instant.interactable = star != null && !here;
        }

        void Finish(Action<int> travel = null)
        {
            gameObject.SetActive(false);
            if (otherMap) Destroy(otherMap.gameObject);
            Destroy(gameObject);
            close();
            travel?.Invoke(Selected);
        }

        void Update()
        {
            if (PauseMenu.Blocked || Quasi) return;
            if (UpdatingRegions)
            {
                reportTime += GameplayTime.Delta;
                RefreshRegions();
                chart.Refresh();
            }
            // Pause settings can change while this chart is open.
            if (instant && instant.gameObject.activeSelf != TitleSettings.DeveloperMode) LayoutTravel();
            if (keyboard != Keyboard.current)
            {
                if (keyboard != null) keyboard.onTextInput -= Type;
                keyboard = Keyboard.current;
                if (keyboard != null) keyboard.onTextInput += Type;
            }
            if (keyboard == null) return;
            bool focused = EventSystem.current.currentSelectedGameObject == search.gameObject;
            if (typing != focused)
            {
                typing = focused;
                RefreshField();
            }
            if (!typing) return;
            if (keyboard.backspaceKey.wasPressedThisFrame && query.Length > 0) Filter(query[..^1]);
            if (keyboard.enterKey.wasPressedThisFrame && results.Count > 0) Select(results[page*Rows].id,true);
        }

        void Type(char c)
        {
            if (!PauseMenu.Blocked && EventSystem.current.currentSelectedGameObject == search.gameObject &&
                query.Length < 30 && SetupText.Supports(c)) Filter(query+c);
        }

        void OnDisable()
        {
            if (keyboard != null) keyboard.onTextInput -= Type;
            keyboard = null;
        }

        void OnDestroy()
        {
            if (sky) Destroy(sky);
        }
    }
}
