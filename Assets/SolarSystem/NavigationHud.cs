using System;
using System.Collections.Generic;
using UQM.Campaign;
using UQM.Dialogue;
using UQM.Hyperspace;
using UQM.PlanetSurface;
using UQM.Title;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static UQM.Title.GameLanguage;

namespace UQM.SolarSystem
{
    public sealed class NavigationHud : FlightHud
    {
        SolarSystemScene game;
        readonly List<Button> buttons = new();
        readonly List<SetupText> names = new();
        int last = -2;
        bool lastAuto;

        public static NavigationHud Create(SolarSystemScene scene)
        {
            var hud = CreateCanvas<NavigationHud>();
            hud.game = scene;
            hud.Build(scene.type, scene.Profile, scene.Checkpoint, scene.SaveGame);
            return hud;
        }

        protected override void OpenMap() =>
            ShowMap(StarCatalog.Position(game.Current), game.Current.id, game.LeaveSystem);

        static void RemoveControl(GameObject control)
        {
            // Destroy is deferred. Don't leave the previous world's commands
            // clickable while replacing them with the current ones.
            control.SetActive(false);
            Destroy(control);
        }

        protected override void BuildControls()
        {
            Caption(rail, Text("SET COURSE", "ВЫБОР ЦЕЛИ"), -55, 2, 140, 16, Cyan, true);
            Caption(rail, Text("TEMP", "ТЕМП."), 76, 2, 64, 16, Muted);
            Choice(rail, "Star map", -80, -266, 100, OpenMap, 36, "Карта", 19);
            Choice(rail, "Leave system", 52, -266, 156, () => game.LeaveSystem(), 36, "Выйти из системы", 19);
            BuildScanMenu();
        }

        internal static string Name(World w) => !Russian ? w.name : w.name switch {
            "Mercury" => "Меркурий", "Venus" => "Венера", "Earth" => "Земля", "Mars" => "Марс",
            "Jupiter" => "Юпитер", "Saturn" => "Сатурн", "Uranus" => "Уран", "Neptune" => "Нептун",
            "Pluto" => "Плутон", "Starbase" => "База", "Luna" => "Луна", "Io" => "Ио",
            "Europa" => "Европа", "Ganymede" => "Ганимед", "Callisto" => "Каллисто",
            "Titan" => "Титан", "Triton" => "Тритон", _ => w.name.Replace("Planet", "Планета")
        };

        // IDs follow plandata.h. Adjectives agree with the implied noun «планета».
        internal static readonly string[] WorldTypesRu = {
            "Оолитовая", "Иттриевая", "Квазивырожденная", "Лантаноидная", "Сокровищница",
            "Карбамидная", "Металлическая", "Радиоактивная", "Опаловая", "Циановая",
            "Кислотная", "Щелочная", "Галогенидная", "Зелёная", "Медная",
            "Карбидная", "Ультрамариновая", "Благородная", "Лазурная", "Хондритовая",
            "Пурпурная", "Сверхплотная", "Прозрачная", "Пылевая", "Багровая",
            "Сумрачная", "Инфракрасная", "Лунная", "Золотая", "Флуоресцентная",
            "Ультрафиолетовая", "Плутоническая", "Радужная", "Расколотая", "Сапфировая",
            "Органическая", "Ксенолитовая", "Восстановленная", "Первичная", "Изумрудная",
            "Хлорная", "Магнитная", "Водная", "Землеподобная", "Углеводородная",
            "Йодная", "Винилоговая", "Рубиновая", "Магматическая", "Бордовая",
            "Синяя газовая планета-гигант", "Голубая газовая планета-гигант", "Зелёная газовая планета-гигант",
            "Серая газовая планета-гигант", "Оранжевая газовая планета-гигант", "Пурпурная газовая планета-гигант",
            "Красная газовая планета-гигант", "Фиолетовая газовая планета-гигант", "Жёлтая газовая планета-гигант"
        };

        public void Populate()
        {
            CloseContact();
            HideScan();
            refreshContacts = true;
            foreach (var button in buttons) RemoveControl(button.gameObject);
            buttons.Clear();
            names.Clear();
            last = -2;
            var s = game.Current;
            star.Text = s.special == "SOL" ? Text("Sol", "Солнце") : s.name;
            coordinates.Text = s.Coordinates;
            classification.Text = StarClass(s);
            for (int i = 0; i < s.planets.Length; i++)
            {
                int index = i;
                var p = s.planets[i];
                var row = Choice(rail, "", 0, -26 - 26 * i, 258, () => game.FlyTo(index), 24);
                row.name = "Course " + p.name;
                var tint = Orrery.RingColors[p.ringClass];
                Tint(Rect(row.transform, "Orbit color", -125, 0, 7, 24), tint);
                names.Add(Caption(row.transform, Name(p), -32, 0, 142, 19, Silver, true));
                Caption(row.transform, p.temperature + " C", 76, 0, 60, 17, Color.Lerp(tint, Color.white, .48f));
                buttons.Add(row);
            }
        }

        RectTransform scanMenu, nearbyMenu;
        Button scanButton;
        bool refreshContacts = true;
        Orrery.Orbit nearby;
        int contactDay;
        SetupText scanName, droneWarning;
        float hideAt;
        internal Orrery.Orbit ScanTarget { get; private set; }
        ReportPanel report;
        internal bool Reporting => report && report.gameObject.activeSelf;

        internal void ShowReport(World world)
        {
            CloseContact();
            HideScan();
            if (!report)
            {
                var sound = gameObject.AddComponent<AudioSource>();
                report = ReportPanel.Create(transform, Font, null,
                    () => sound.PlayOneShot(game.printClip, .55f * TitleSettings.Current.EffectsVolume));
            }
            report.Open(Name(world),world.orbitReport);
        }

        internal bool HandleReport()
        {
            if (!Reporting) return false;
            var keys = Keyboard.current;
            if (keys?.backspaceKey.wasPressedThisFrame == true) report.gameObject.SetActive(false);
            else if (keys?.spaceKey.wasPressedThisFrame == true || keys?.enterKey.wasPressedThisFrame == true)
                report.Next();
            return true;
        }

        void OnEnable() => refreshContacts = true;

        internal void ContactEnded(DialogueOutcome result)
        {
            refreshContacts = true;
            HideScan();
            closedFrame = Time.frameCount;
            if (result == DialogueOutcome.Peace) return;
            saved.Text = result switch {
                DialogueOutcome.Compelled => Text("Signal lost","Связь потеряна"),
                DialogueOutcome.Battle => Text("Hostile contact","Враждебный контакт"),
                DialogueOutcome.Victory => Text("Victory","Победа"),
                _ => Text("Surrender","Сдача")
            };
            date.gameObject.SetActive(false);
            saved.gameObject.SetActive(true);
            savedUntil = Time.time + 3;
        }

        void BuildScanMenu()
        {
            droneWarning = Caption(transform, Text("INCOMING DRONE","ПРИБЛИЖАЕТСЯ ЗОНД"),
                -Width / 2, -106, 330, 24, Amber);
            droneWarning.rectTransform.anchorMin = droneWarning.rectTransform.anchorMax = new Vector2(.5f, 1);
            droneWarning.gameObject.SetActive(false);
            nearbyMenu = Rect(transform,"Nearby scans",144,-45,266,68);
            nearbyMenu.anchorMin = nearbyMenu.anchorMax = Vector2.up;
            MenuFrame.Mount(nearbyMenu,slim:true);
            nearbyMenu.gameObject.SetActive(false);
            scanMenu = Rect(transform, "Scan menu", 0, 0, 254, 102);
            scanMenu.anchorMin = scanMenu.anchorMax = Vector2.zero;
            MenuFrame.Mount(scanMenu,slim:true).raycastTarget = true;
            scanName = Caption(scanMenu, "", 0, 21, 214, 22, Cyan);
            scanButton = Choice(scanMenu, "Scan", 0, -17, 218, () => game.EnterOrbit(ScanTarget, fromButton:true),
                36, "Сканировать", 20);
            HideScan();
        }

        protected override void HideScan()
        {
            ScanTarget = null;
            scanMenu.gameObject.SetActive(false);
        }

        internal void BeginWarp()
        {
            CloseContact();
            HideScan();
            nearbyMenu.gameObject.SetActive(false);
            droneWarning.gameObject.SetActive(false);
        }

        bool OverFloatingMenu(Vector2 pointer) => ScanTarget != null &&
            RectTransformUtility.RectangleContainsScreenPoint(scanMenu, pointer);

        internal bool OverScan(Vector2 pointer) =>
            OverContact(pointer) ||
            OverFloatingMenu(pointer) ||
            (nearbyMenu.gameObject.activeSelf && RectTransformUtility.RectangleContainsScreenPoint(nearbyMenu,pointer));

        internal bool HasAction(Orrery.Orbit body) => game.InOrbitRange(body) &&
            (body.data.typeId < 254 || !string.IsNullOrEmpty(body.data.orbitReport) || game.OrbitContact(body).HasValue);

        string HailCaption(DialogueRequest contact) => contact.Group switch {
            "talkingpet" when contact.Context == EncounterContext.SaMatra && game.Profile.Quests.Assault.CheckDiversion()
                => Text("Plan diversion","План отвлечения"),
            "commander" => Text("Hail starbase","Связь с базой"),
            "starbase" => Text("Dock at starbase","Стыковка с базой"),
            "spathi" when contact.Context == EncounterContext.Pluto => Text("Hail Fwiffo","Вызов Фвиффо"),
            "chmmr" when contact.Context == EncounterContext.SunDevice => Text("Use Sun Device","Солнечный прибор"),
            "ilwrath" when contact.Context is EncounterContext.RemoteBroadcast or EncounterContext.Broadcast => Text("Broadcast","Передать сигнал"),
            _ => Text("Hail ","Связь  ") + LogCatalog.Source(contact.Group + "/")
        };

        // Keep fixed targets available even when a small moon moves away
        // from the cursor. The existing hover shortcut remains available.
        internal void NearbyScans()
        {
            if (game.Intercepting)
            {
                if (!droneWarning.gameObject.activeSelf)
                {
                    droneWarning.gameObject.SetActive(true);
                    nearbyMenu.gameObject.SetActive(false);
                    HideScan();
                    refreshContacts = true;
                }
                return;
            }
            if (droneWarning.gameObject.activeSelf) droneWarning.gameObject.SetActive(false);
            var planet = game.InOrbitRange(game.Nearby) ? game.Nearby : null;
            // Mission events can lift a blockade while we stay in orbit.
            if (!refreshContacts && planet == nearby && contactDay == game.Profile.Clock.Days) return;
            refreshContacts = false;
            contactDay = game.Profile.Clock.Days;
            nearby = planet;
            HideScan();
            foreach (Transform child in nearbyMenu) RemoveControl(child.gameObject);
            int count = 0;
            void Place(Button b)
            {
                var rect = (RectTransform)b.transform;
                rect.anchorMin = rect.anchorMax = new Vector2(.5f,1);
                rect.anchoredPosition = Vector2.down * (34 + 48 * count++);
            }
            void Add(Orrery.Orbit body)
            {
                if (!HasAction(body) || game.OrbitContact(body).HasValue) return;
                if (!string.IsNullOrEmpty(body.data.orbitReport))
                {
                    Place(MenuButton.Create(nearbyMenu, "Inspect starbase", 0, 0, 240, 43,
                        Text("Inspect starbase","Осмотреть базу"), () => game.EnterOrbit(body, fromButton:true), 22));
                    return;
                }
                string target = Name(body.data) switch {
                    "Земля" => "Землю", "Луна" => "Луну", "Венера" => "Венеру", "Европа" => "Европу",
                    var name => name.Replace("Планета ", "Планету ")
                };
                // Temporary captions must not accumulate in TitlePanel's
                // language switch list every time we enter a new orbit.
                string command = "Scan " + body.data.name;
                Place(MenuButton.Create(nearbyMenu, command, 0, 0, 240, 43,
                    Text(command, "Сканировать " + target), () => game.EnterOrbit(body, fromButton:true), 23));
            }
            if (planet != null)
            {
                Add(planet);
                foreach (var moon in planet.moons) Add(moon);
            }
            foreach (var contact in DialogueEncounters.Contacts(game.Current,planet == null ? -1 : game.Nearest,game.Profile))
            {
                if (contact.Group == "melnorme") continue; // Hail via the ship or its gold halo.
                if (game.IsPatrolCall(contact) && game.PatrolFor(contact.Group) == null) continue;
                string caption = HailCaption(contact);
                var hail = Choice(nearbyMenu,caption,0,0,240,() => game.Hail(contact),43,fontHeight:22);
                hail.name = contact.Context switch {
                    EncounterContext.RemoteBroadcast or EncounterContext.Broadcast => "Broadcast",
                    EncounterContext.SunDevice => "Use Sun Device",
                    _ => "Hail " + contact.Group
                };
                hail.GetComponent<MenuButton>().caption.color = Cyan;
                Place(hail);
            }
            nearbyMenu.gameObject.SetActive(count > 0);
            nearbyMenu.sizeDelta = new Vector2(266,count * 48 + 20);
            nearbyMenu.anchoredPosition = new Vector2(144,-88-count*24);
            if (count > 0) MenuEntrance.Play(nearbyMenu,MenuEntrance.Kind.Popup);
        }

        void UpdateScan(Orrery.Orbit pointed)
        {
            if (HasAction(pointed))
            {
                if (ScanTarget != pointed)
                {
                    ScanTarget = pointed;
                    scanName.Text = Name(pointed.data);
                    var contact = game.OrbitContact(pointed);
                    bool inspect = !string.IsNullOrEmpty(pointed.data.orbitReport);
                    scanButton.name = contact.HasValue ? "Hail" : inspect ? "Inspect" : "Scan";
                    scanButton.GetComponent<MenuButton>().caption.Text = contact.HasValue ? HailCaption(contact.Value) :
                        inspect ? Text("Inspect","Осмотреть") : Text("Scan","Сканировать");
                    scanMenu.gameObject.SetActive(true);
                    MenuEntrance.Play(scanMenu,MenuEntrance.Kind.Popup);
                }
                // Give the pointer time to cross the gap to the floating menu.
                hideAt = Time.time + .2f;
            }
            else if (ScanTarget == null) return;
            else if (!HasAction(ScanTarget) || pointed != null ||
                (Time.time >= hideAt && (Mouse.current == null || !OverFloatingMenu(Mouse.current.position.ReadValue()))))
            {
                HideScan();
                return;
            }
            PositionScan();
        }

        public void PositionScan()
        {
            if (ScanTarget == null) return;
            var view = game.View;
            Vector2 size = ((RectTransform)transform).rect.size;
            float scale = size.y / view.pixelHeight;
            Vector2 center = (Vector2)view.WorldToScreenPoint(ScanTarget.Position) * scale;
            float radius = ScanTarget.Diameter * size.y / (4 * view.orthographicSize);
            float gap = radius + 64;
            // Keep the path to a satellite's button clear of the planet.
            float y = ScanTarget.Position.y < game.Nearby.Position.y ? center.y - gap : center.y + gap;
            if (y > size.y - 128 || y < 96) y = 2 * center.y - y;
            scanMenu.anchoredPosition = new Vector2(Mathf.Clamp(center.x, 130, size.x - Width - 130),
                Mathf.Clamp(y, 96, size.y - 128));
        }

        internal void Refresh(int hovered, Orrery.Orbit pointed, SystemPatrolState.Group group)
        {
            RefreshStatus();
            if (!ContactOpen && !Reporting) UpdateScan(pointed);
            if (group != null || (game.Incoming != null && pointed == null))
            {
                group ??= game.Incoming;
                last = -2;
                destination.Text = group.Fleet.Name;
                details.Text = Text("Ships  ","Корабли  ") + group.Ships;
                satellites.Text = group.Order == SystemPatrolState.Orders.Intercept && game.CanApproach(group) ?
                    Text("Approaching", "Сближение") : Text("Click for contact menu", "Нажмите для связи");
                return;
            }
            int i = hovered >= 0 ? hovered : game.Destination;
            bool auto = i >= 0 && i == game.Destination;
            if (i < 0 && game.Zoom > .05f) i = game.Nearest;
            if (last == i && auto == lastAuto) return;
            last = i;
            lastAuto = auto;
            for (int j = 0; j < names.Count; ++j) names[j].color = j == i ? Amber : Silver;
            if (i < 0)
            {
                destination.Text = Text("Manual flight", "Ручное управление");
                details.Text = Text("Click a planet to engage", "Выберите планету");
                satellites.Text = Text("autopilot", "для автопилота");
                return;
            }
            var p = game.Current.planets[i];
            destination.Text = (auto ? Text("Course  ", "Курс  ") : "") + Name(p);
            details.Text = Text(p.type, WorldTypesRu[p.typeId]) + (p.shielded ? Text("  /  Shielded", "  /  Щит") : "");
            satellites.Text = p.moons.Length == 0 ? Text("No satellites", "Нет спутников") :
                string.Join("  ", Array.ConvertAll(p.moons, Name));
        }

    }
}
