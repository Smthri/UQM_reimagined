using System;
using System.Collections.Generic;
using UQM.AnimatedImages;
using UQM.SolarSystem;
using UQM.Title;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using static UQM.Title.GameLanguage;
using static UQM.PlanetSurface.PlanetSurfaceScene;

namespace UQM.PlanetSurface
{
    public sealed class SurveyHud : TitlePanel
    {
        static readonly Color Muted = new Color32(142,167,207,255);
        static readonly Color Cyan = SurfaceView.Beam[1];
        public ProfilePanel Profile { get; private set; }
        Button profileButton;
        PlanetSurfaceScene scene;
        SurfaceView view;
        protected override Texture2D Font => scene.type;
        Survey Survey => scene.Survey;
        Expedition Trip => Survey.Trip;
        RectTransform side, orbit, scanControls, field, pickupLayer;
        readonly List<(SetupText label, Vector2 site, float offset, float until)> pickups = new();
        CanvasGroup instruments;
        Button scan, exitScan, launch, recall, reports;
        SetupText autoLabel, launchLabel;
        public bool ScanMenu { get; private set; }
        readonly Button[] channels = new Button[3];
        readonly SetupText[] counts = new SetupText[3], supply = new SetupText[4], status = new SetupText[3];
        readonly RectTransform[] gauges = new RectTransform[3];
        MapOverlay chart, radar;
        RectTransform mineralTip;
        readonly List<(Image frame, SpriteTrack icon, SetupText category, SetupText name, SetupText value)> deposits = new();
        Site inspected;
        SetupText instruction, cost, notice, position, phase;
        Image flash;
        float hideNotice;
        public ReportPanel Report { get; private set; }
        public bool Reporting => Report.gameObject.activeSelf;

        public static SurveyHud Create(PlanetSurfaceScene scene, SurfaceView view)
        {
            var root = new GameObject("Survey",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1440,810);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            new GameObject("Survey input",typeof(EventSystem),typeof(InputSystemUIInputModule))
                .GetComponent<EventSystem>().sendNavigationEvents = false;
            var hud = root.AddComponent<SurveyHud>();
            hud.scene = scene;
            hud.view = view;
            hud.Build(view.Radar);
            return hud;
        }

        SetupText Print(Transform parent,string text,int x,int y,int w,int h,Color color,bool left = false)
        {
            var label = Label(parent,text,x,y,w,left);
            label.rectTransform.sizeDelta = new Vector2(w,h);
            label.color = color;
            return label;
        }

        static void Set(SetupText label,string value)
        {
            if (label.Text != value) label.Text = value;
        }

        Button Action(Transform parent,string en,string ru,int y,Action act,int width = 300) =>
            Choice(parent,en,0,y,width,act,46,ru,23);

        static void Rule(Transform parent,int y,int w = 300) =>
            Tint(Rect(parent,"Rule",0,y,w,2),Edge);

        void Build(Material map)
        {
            var damage = Rect(transform,"Damage",0,0,0,0);
            damage.anchorMin = Vector2.zero;
            damage.anchorMax = Vector2.one;
            flash = Tint(damage,Color.clear);
            // The opaque console covers labels that scroll out of the terrain view.
            pickupLayer = Rect(transform,"Surface pickups",0,0,0,0);
            var panel = Rect(transform,"Console",-180,0,360,0);
            side = panel;
            panel.anchorMin = Vector2.right;
            panel.anchorMax = Vector2.one;
            Tint(panel,Ink).raycastTarget = true;
            var rail = Rect(panel,"Telemetry",0,0,360,810);
            MenuFrame.Mount(rail,slim:true);
            var world = Survey.World;
            Print(rail,Survey.Star == "Sol" ? Text("SOL","СОЛНЦЕ") : Survey.Star.ToUpperInvariant(),0,369,300,17,Cyan);
            Print(rail,NavigationHud.Name(world),0,325,310,42,Amber);
            Print(rail,Text(world.type,NavigationHud.WorldTypesRu[world.typeId]),0,284,302,20,Silver);
            Rule(rail,253);
            orbit = Rect(rail,"Orbital controls",0,0,360,810);
            field = Rect(rail,"Lander controls",0,0,360,810);
            BuildOrbit(map);
            BuildField(map);
            Report = ReportPanel.Create(transform, Font, scene);
            Profile = ProfilePanel.Create(transform,Font,Survey.Profile,profileButton,() => Survey.Profile.Save());
        }

        public void ShowScans(bool open)
        {
            bool changed = ScanMenu != open;
            ScanMenu = open;
            scan.gameObject.SetActive(!open);
            exitScan.gameObject.SetActive(open);
            foreach (var b in channels)
            {
                // Keep the channel totals on the main orbital menu.
                b.enabled = open;
                b.GetComponent<Image>().enabled = open;
            }
            if (changed && scanControls.gameObject.activeInHierarchy)
                MenuEntrance.Play(scanControls,MenuEntrance.Kind.Popup);
        }

        void BuildOrbit(Material map)
        {
            scanControls = Rect(orbit,"Scan controls",0,0,300,480);
            scan = Action(scanControls,"Scan","Сканировать",210,scene.OpenScans);
            string[] en = { "Minerals","Energy","Biological" };
            string[] ru = { "Минералы","Энергия","Биология" };
            for (int i = 0; i < 3; ++i)
            {
                int channel = i, y = 156-i*48;
                var button = Choice(scanControls,en[i],0,y,300,() => scene.Scan(channel),40,ru[i]);
                channels[i] = button;
                var text = button.GetComponentInChildren<SetupText>();
                text.left = true;
                text.rectTransform.anchorMin = text.rectTransform.anchorMax = new Vector2(.5f,.5f);
                text.rectTransform.anchoredPosition = new Vector2(-26,0);
                text.rectTransform.sizeDelta = new Vector2(194,22);
                Tint(Rect(button.transform,"Band",-147,0,6,40),SurfaceView.Beam[i]);
                counts[i] = Print(button.transform,"",100,0,55,22,SurfaceView.Beam[i]);
            }
            exitScan = Action(scanControls,"Back","Назад",210,scene.CloseScans);
            autoLabel = Action(orbit,"Auto scan","Автосканирование",-209,() => {
                if (Survey.Scanning) scene.Sweep(0,true);
                else scene.Scan();
            }).GetComponent<MenuButton>().caption;
            ShowScans(false);
            Rule(orbit,23);
            string[] labels = { Text("Fuel","Топливо"), Text("Crew / Landers","Экипаж / Модули"),
                Text("Cargo","Груз"), Text("Bio data","Биоданные") };
            for (int i = 0; i < 4; ++i)
            {
                int y = -4-i*31;
                Print(orbit,labels[i],-65,y,170,19,Muted,true);
                supply[i] = Print(orbit,"",93,y,114,20,Silver);
            }
            Rule(orbit,-124);
            cost = Print(orbit,"",0,-157,310,20,Amber);
            launch = Action(orbit,"Land","Посадка",-264,scene.Launch);
            launchLabel = launch.GetComponent<MenuButton>().caption;
            profileButton = Action(orbit,"Profile","Профиль",-345,() => Profile.Open(),132);
            ((RectTransform)profileButton.transform).anchoredPosition = new Vector2(-84,-345);
            var leave = Action(orbit,"Leave orbit","Покинуть орбиту",-345,scene.Leave,156);
            ((RectTransform)leave.transform).anchoredPosition = new Vector2(72,-345);

            var left = Rect(transform,"Survey display",-180,0,1080,810);
            instruments = left.gameObject.AddComponent<CanvasGroup>();
            var s = Survey.World.surface;
            string none = Text("None","Нет");
            string Level(int n) => Text("Class ","Класс ") + (n+1);
            string atmosphere = s.atmosphere switch {
                0 => Text("Vacuum","Вакуум"), 65535 => Text("Super thick","Сверхплотная"),
                _ => $"{s.atmosphere/100f:0.##}" + Text(" atm"," атм")
            };
            void Column(int x,string heading,params (string label,string value)[] pairs)
            {
                var group = Rect(left,heading,x,199,310,300);
                Print(group,heading,0,133,300,18,Cyan,true);
                Rule(group,107);
                for (int i = 0; i < pairs.Length; ++i)
                {
                    int y = 77-i*48;
                    Print(group,pairs[i].label,-73,y,154,20,Muted,true);
                    Print(group,pairs[i].value,80,y,140,21,Silver);
                }
            }
            Column(-357,Text("ENVIRONMENT","УСЛОВИЯ"),
                (Text("Orbit","Орбита"),$"{s.distance/100f:0.00} "+Text("AU","а.е.")),
                (Text("Atmosphere","Атмосфера"),atmosphere),
                (Text("Temperature","Температура"),s.temperature+" C"),
                (Text("Weather","Погода"),s.atmosphere == 0 ? none : Level(s.weather)),
                (Text("Tectonics","Тектоника"),s.atmosphere == 65535 ? none : Level(s.tectonics)));
            Column(357,Text("PLANETARY DATA","ПАРАМЕТРЫ"),
                (Text("Mass","Масса"),$"{s.mass/100f:0.00} "+Text("Earth","зем.")),
                (Text("Radius","Радиус"),$"{s.radius/100f:0.00} "+Text("Earth","зем.")),
                (Text("Gravity","Гравитация"),$"{s.gravity/100f:0.00} g"),
                (Text("Day","Сутки"),$"{s.rotation/240f:0.00} "+Text("days","дн.")),
                (Text("Tilt","Наклон"),Mathf.Abs(s.tilt)+Text(" deg"," град.")));

            reports = Action(left,"Reports","Доклады",32,() => Report.Review());
            ((RectTransform)reports.transform).anchoredPosition = new Vector2(-357,32);
            instruction = Print(left,"",0,-15,990,21,Cyan);
            var area = Rect(left,"Chart frame",0,SurfaceView.ChartY,
                Expedition.Width*SurfaceView.ChartScale,Expedition.Height*SurfaceView.ChartScale);
            var relief = Rect(area,"Chart terrain",0,0,area.sizeDelta.x,area.sizeDelta.y)
                .gameObject.AddComponent<RawImage>();
            relief.texture = map.mainTexture;
            relief.material = map;
            relief.raycastTarget = false;
            foreach (int sign in new[]{ -1,1 })
            {
                Tint(Rect(area,"Frame",sign*510,0,3,320),Edge);
                Tint(Rect(area,"Frame",0,sign*159,1022,3),Edge);
                for (int j = -6; j <= 6; ++j)
                    Tint(Rect(area,"Tick",j*84.7f,sign*163,2,j%3==0 ? 12 : 6),Cyan);
            }
            // Contact symbols draw above the relief, frame and tick marks.
            chart = Rect(area,"Landing chart",0,0,area.sizeDelta.x,area.sizeDelta.y)
                .gameObject.AddComponent<MapOverlay>();
            chart.Survey = Survey;

            mineralTip = Rect(area,"Mineral details",0,0,388,0);
            mineralTip.gameObject.SetActive(false);
        }

        internal void InspectTarget() => chart.InspectTarget();

        void RefreshMineral(bool inOrbit)
        {
            Vector2 center = default;
            Site site = inOrbit ? chart.HoveredMineral(out center) : null;
            if (site == inspected) return;
            inspected = site;
            mineralTip.gameObject.SetActive(site != null);
            if (site == null) return;
            // Some deposits share identical coordinates. Show all their categories.
            // Keep the tooltip transparent to pointer movement over the chart.
            int count = 0;
            foreach (var mineral in Trip.Sites)
            {
                if (mineral.Kind != 0 || mineral.Position != site.Position || !Survey.Visible(mineral)) continue;
                if (count == deposits.Count)
                {
                    var row = Rect(mineralTip,"Deposit",0,-32-count*64,388,64);
                    row.anchorMin = row.anchorMax = new Vector2(.5f,1);
                    var frame = Tint(row,Edge);
                    Tint(Rect(row,"Background",0,0,384,60),Ink);
                    var icon = Instantiate(scene.images.MineralPreview,row,false);
                    var rect = (RectTransform)icon.transform;
                    rect.anchoredPosition = new Vector2(-160,0);
                    rect.sizeDelta = new Vector2(56,56);
                    deposits.Add((frame,icon,Print(row,"",30,13,300,22,Silver,true),
                        Print(row,"",-33,-13,174,18,Silver,true),Print(row,"",120,-13,120,18,Amber)));
                }
                var entry = deposits[count++];
                entry.frame.gameObject.SetActive(true);
                entry.icon.Play(scene.images.Contact(mineral).Sequence);
                entry.frame.color = entry.category.color = MapOverlay.MineralColor(mineral.Category);
                entry.category.Text = Minerals.Name(mineral.Category);
                entry.name.Text = DiscoveryText.Name(mineral.Name);
                entry.value.Text = Minerals.Price(mineral.Category) + Text(" RU per unit"," РЕ за ед.");
            }
            for (int i = count; i < deposits.Count; ++i) deposits[i].frame.gameObject.SetActive(false);
            mineralTip.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,count*64);

            var bounds = chart.rectTransform.rect;
            var margin = mineralTip.rect.size * .5f + new Vector2(6,26);
            float x = Mathf.Clamp(center.x,bounds.xMin+margin.x,bounds.xMax-margin.x);
            float y = center.y + (center.y > 0 ? -margin.y : margin.y);
            mineralTip.anchoredPosition = new Vector2(x,y);
        }

        void BuildField(Material map)
        {
            phase = Print(field,"",0,216,310,23,Amber);
            var screen = Rect(field,"Radar",0,132,300,93);
            var image = screen.gameObject.AddComponent<RawImage>();
            image.texture = map.mainTexture;
            image.material = map;
            image.raycastTarget = false;
            radar = Rect(screen,"Contacts",0,0,300,93).gameObject.AddComponent<MapOverlay>();
            radar.Radar = true;
            radar.Survey = Survey;
            radar.raycastTarget = false;
            position = Print(field,"",0,56,300,18,Muted);
            string[] labels = { Text("Crew","Экипаж"),Text("Minerals","Минералы"),Text("Bio data","Биоданные") };
            for (int i = 0; i < 3; i++)
            {
                int y = 6-i*58;
                Print(field,labels[i],-66,y,168,19,Silver,true);
                status[i] = Print(field,"",93,y,114,19,Silver);
                Tint(Rect(field,"Track",0,y-21,300,8),Graphite);
                gauges[i] = Rect(field,"Level",-150,y-21,0,8);
                gauges[i].pivot = new Vector2(0,.5f);
                Tint(gauges[i],SurfaceView.Beam[i == 0 ? 1 : i == 1 ? 0 : 2]);
            }
            Rule(field,-158);
            notice = Print(field,"",0,-191,310,21,Amber);
            Print(field,Text("W/S   Forward / Reverse","W/S   Вперёд / Назад"),0,-234,310,17,Muted);
            Print(field,Text("A/D   Strafe    Mouse   Aim","A/D   Вбок    Мышь   Прицел"),0,-262,310,17,Muted);
            Print(field,Text("Left   Fire     Right   Return","ЛКМ   Огонь     ПКМ   Взлёт"),0,-290,310,16,Muted);
            recall = Action(field,"Return to orbit","На орбиту",-345,scene.Recall);
        }

        public bool OverTerrain(Vector2 p) => !RectTransformUtility.RectangleContainsScreenPoint(side,p);
        public void Damage() => flash.color = new Color(1,.05f,.01f,.38f);
        public void Shield(LanderUpgrade shield)
        {
            flash.color = new Color(.12f,.8f,1,.22f);
            Notify(Text("Shield absorbed impact","Щит поглотил удар"));
        }

        public void Notify(string text)
        {
            notice.Text = text;
            hideNotice = Time.time+2.3f;
        }

        public void ShowPickup(Site site)
        {
            string text = DiscoveryText.Name(site.Name);
            if (site.Retrieved > 0) text += "  +" + site.Retrieved;
            var label = Print(pickupLayer,text,0,0,310,24,SurfaceView.Beam[site.Kind]);
            var outline = label.gameObject.AddComponent<Outline>();
            outline.effectColor = Ink;
            outline.effectDistance = new Vector2(2,-2);

            // Place the text on the side away from the lander. Neighboring nodes
            // can be collected on the same tick, so reserve a line for each.
            float direction = site.Position.y - Trip.Position.y > .25f ? -1 : 1;
            float offset = direction * 65;
            Vector2 at = view.TerrainPoint(site.Position);
            bool Overlaps()
            {
                foreach (var previous in pickups)
                {
                    Vector2 delta = view.TerrainPoint(previous.site) - at;
                    if (Mathf.Abs(delta.x) < label.rectTransform.sizeDelta.x &&
                        Mathf.Abs(delta.y + previous.offset - offset) < 29) return true;
                }
                return false;
            }
            while (Overlaps()) offset += direction * 30;
            pickups.Add((label,site.Position,offset,Time.time+1.8f));
        }

        void RefreshPickups()
        {
            for (int i = pickups.Count-1; i >= 0; --i)
            {
                var (label,site,offset,until) = pickups[i];
                float remaining = until - Time.time;
                if (remaining <= 0 || scene.State != Mode.Exploring)
                {
                    Destroy(label.gameObject);
                    pickups.RemoveAt(i);
                    continue;
                }
                label.rectTransform.anchoredPosition = view.TerrainPoint(site) + Vector2.up * offset;
                label.canvasRenderer.SetAlpha(Mathf.Clamp01(remaining / .45f));
            }
        }

        public void Refresh()
        {
            RefreshPickups();
            flash.color = Color.Lerp(flash.color,Color.clear,1-Mathf.Exp(-GameplayTime.Delta*7));
            bool inOrbit = scene.State == Mode.Orbit;
            orbit.gameObject.SetActive(inOrbit);
            field.gameObject.SetActive(!inOrbit);
            instruments.alpha = 1-Mathf.SmoothStep(0,1,scene.Flight*7);
            instruments.blocksRaycasts = inOrbit;
            RefreshMineral(inOrbit);
            if (inOrbit)
            {
                var ship = Trip.Ship;
                bool scanning = Survey.Scanning;
                exitScan.interactable = !scanning;
                reports.gameObject.SetActive(Survey.Reports.Count > 0);
                reports.interactable = !scanning;
                for (int i = 0; i < 3; ++i)
                {
                    channels[i].interactable = !scanning;
                    Set(counts[i],Survey.Known(i) ? Survey.Count(i).ToString() : "--");
                }
                Set(autoLabel,scanning ? Text("Skip sweep   [Enter]","Пропустить   [Enter]") :
                    Text("Auto scan   [4]","Автосканирование   [4]"));
                launch.interactable = Trip.CanLaunch && !scanning;
                Set(launchLabel,launch.interactable ? Text("Land   [Enter]","Посадка   [Enter]") : Text("Land","Посадка"));
                Set(supply[0],$"{ship.Fuel/100f:0.00}");
                Set(supply[1],$"{ship.Crew} / {ship.Landers}");
                Set(supply[2],$"{ship.Minerals} / {ship.Capacity}");
                Set(supply[3],ship.Bio.ToString());
                string reason = Survey.World.shielded ? Text("Planetary shield","Планетарный щит") :
                    Survey.World.surface.atmosphere == 65535 ? Text("Gas giant","Газовый гигант") :
                    ship.Landers <= 0 ? Text("No landers","Нет модулей") :
                    ship.Crew <= 0 ? Text("No crew","Нет экипажа") :
                    ship.Fuel < Trip.FuelCost ? Text("Insufficient fuel","Мало топлива") : "";
                Set(cost,reason.Length > 0 ? reason : Text("Landing fuel   ","Расход топлива   ")+$"{Trip.FuelCost/100f:0.00}");
                instruction.color = scanning ? SurfaceView.Beam[Survey.Channel] : Cyan;
                Set(instruction,!string.IsNullOrEmpty(Survey.Profile.Error) ? Text("Profile not saved. Open Profile for details.","Ошибка сохранения. Откройте профиль.") :
                    scanning ? channels[Survey.Channel].GetComponentInChildren<SetupText>().Text +
                    $"    {Mathf.FloorToInt(Survey.Progress*100)}%" :
                    Trip.Lost ? Text("Lander destroyed","Модуль уничтожен") :
                    !Trip.CanLaunch ? reason : (Survey.Count(0) > 0
                        ? Text("Landing site   WASD or arrow keys     Hover for mineral value",
                            "Место посадки — WASD или стрелки     Наведите на минерал для оценки")
                        : Text("Choose a landing site with WASD or the arrow keys",
                            "Выберите место посадки клавишами WASD или стрелками")) +
                    $"      X {Survey.Target.x:000}   Y {Survey.Target.y:00}");
                chart.SetVerticesDirty();
                return;
            }
            Set(phase,scene.State switch {
                Mode.Descending => Text("DESCENT","СНИЖЕНИЕ"),
                Mode.Exploring => Text("ON SURFACE","НА ПОВЕРХНОСТИ"),
                _ => Trip.Lost ? Text("SIGNAL LOST","СИГНАЛ ПОТЕРЯН") : Text("ASCENT","ВЗЛЁТ")
            });
            Set(position,$"X {Trip.Position.x:000.0}      Y {Trip.Position.y:00.0}");
            void Gauge(int index,int n,int max)
            {
                Set(status[index],$"{n} / {max}");
                gauges[index].sizeDelta = new Vector2(300f*n/Mathf.Max(1,max),8);
            }
            Gauge(0,Trip.Crew,12);
            Gauge(1,Trip.Minerals,Trip.Active ? Trip.MineralLimit : Trip.MaxMinerals);
            Gauge(2,Trip.Bio,Expedition.Hold);
            if (Time.time>hideNotice) Set(notice,"");
            recall.interactable = scene.State == Mode.Exploring;
            radar.SetVerticesDirty();
        }
    }
}
