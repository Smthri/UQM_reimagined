using System;
using UQM.Campaign;
using UQM.Dialogue;
using UQM.SolarSystem;
using UQM.Title;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static UQM.Title.GameLanguage;

namespace UQM.PlanetSurface
{
    // Flight, orbit and dialogue suspend their controls for the whole
    // profile, including the captain's log and its return to the same page.
    public sealed class ProfilePanel : TitlePanel, IScrollHandler
    {
        enum Section { Log, Artifacts, Cargo, Roster, Flagship, Worlds, Recoveries }
        const int Rows = 8, Width = 900;
        static readonly Color Cyan = SurfaceView.Beam[1];
        static readonly Color Muted = new Color32(142,167,207,255);
        static readonly Color Warning = new Color32(255,134,112,255);
        readonly SetupText[] stores = new SetupText[8], stats = new SetupText[10];
        readonly SetupText[] headings = new SetupText[5];
        readonly SetupText[,] cells = new SetupText[Rows,5];
        readonly Image[] stripes = new Image[Rows];
        readonly RectTransform[] rows = new RectTransform[Rows];
        readonly Button[] worlds = new Button[Rows], sections = new Button[(int)Section.Recoveries];
        readonly Button[] toFlagship = new Button[Rows], toEscort = new Button[Rows];
        ArtifactGallery artifacts;
        Action checkpoint;
        bool changed;
        PlayerProfile profile;
        internal (Supplies ship, int credits)? Trade { get; set; }
        CaptainLogPanel log;
        Texture2D font;
        protected override Texture2D Font => font;
        RectTransform frame, right, table, flagship, fill, highlight, pager, bombPrompt;
        Button previous, next, back, recoveries;
        SetupText status, error, title, summary, range, empty, drive, profileCaption, logCaption;
        int unread = -1, closedFrame = -1;
        int page, worldPage;
        Section section;
        (Section view, WorldRecord world, int page) beforeLog;
        WorldRecord selected;

        // Dialogue commits its own copy of the ship and escorts on exit.
        // A deployed lander also needs room for its returning crew.
        bool CanEditShip => checkpoint != null && !profile.Deployed;

        public static ProfilePanel Create(Transform parent, Texture2D font, PlayerProfile profile, Button opener,
            Action checkpoint)
        {
            var root = Rect(parent,"Player profile",0,0,0,0);
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            Tint(root,Backdrop).raycastTarget = true;
            var panel = root.gameObject.AddComponent<ProfilePanel>();
            panel.profile = profile;
            panel.font = font;
            panel.profileCaption = opener.GetComponent<MenuButton>().caption;
            panel.checkpoint = checkpoint;
            panel.UpdateUnread();
            root.gameObject.SetActive(false);
            return panel;
        }

        public void Open()
        {
            if (gameObject.activeSelf) return;
            transform.SetAsLastSibling();
            gameObject.SetActive(true);
            if (!table) Build();
            if (bombPrompt) bombPrompt.gameObject.SetActive(false);
            frame.gameObject.SetActive(true);
            RefreshShip();
            worldPage = 0;
            beforeLog = (Section.Cargo,null,0);
            SetSection(Section.Log,null,0);
            MenuEntrance.Play(frame);
        }

        void Close()
        {
            closedFrame = Time.frameCount;
            LeaveLog();
            gameObject.SetActive(false);
            if (changed) checkpoint?.Invoke();
            changed = false;
        }

        public void OpenLog()
        {
            if (!gameObject.activeSelf) Open();
            else if (frame.gameObject.activeSelf) Show(Section.Log);
        }

        void LeaveLog()
        {
            if (!log.gameObject.activeSelf || !log.Close()) return;
            changed = true;
            RefreshShip();
        }

        string WithUnread(string label) => profile.Log.Unread > 0 ? $"{label} ({profile.Log.Unread})" : label;
        static string LogTitle => Text("Captain's log","Журнал капитана");

        void UpdateUnread()
        {
            if (unread == profile.Log.Unread) return;
            unread = profile.Log.Unread;
            profileCaption.Text = WithUnread(Text("Profile","Профиль"));
            if (logCaption) logCaption.Text = WithUnread(LogTitle);
        }

        internal bool HandleInput(bool cancel = false)
        {
            UpdateUnread();
            if (closedFrame == Time.frameCount) return true;
            if (!gameObject.activeSelf) return false;
            var keys = Keyboard.current;
            bool back = cancel || keys?.backspaceKey.wasPressedThisFrame == true;
            bool journal = keys?.lKey.wasPressedThisFrame == true;
            if (keys?.pKey.wasPressedThisFrame == true) Close();
            else if (section == Section.Log)
            {
                if (back || journal) Show(beforeLog.view,beforeLog.world,beforeLog.page);
                else log.HandleInput();
                UpdateUnread();
            }
            else if (back) Close();
            else if (journal) OpenLog();
            return true;
        }

        void RefreshShip()
        {
            UpdateUnread();
            var (ship, credits) = Trade ?? (profile.Ship, profile.Story.Credits);
            stores[0].Text = $"{ship.Fuel / 100f:0.00} / {ship.FuelCapacity / 100}";
            stores[1].Text = $"{ship.Crew} / {ship.CrewCapacity}";
            stores[2].Text = ship.Landers.ToString();
            stores[3].Text = ship.Bio.ToString();
            stores[4].Text = $"{ship.Minerals} / {ship.Capacity}";
            stores[5].Text = ship.MineralValue + Text(" RU"," РЕ");
            stores[6].Text = ship.ResourceUnits.ToString();
            stores[7].Text = credits.ToString();
            fill.sizeDelta = new Vector2(128f * Mathf.Clamp01((float)ship.Minerals / Mathf.Max(1,ship.Capacity)),4);

            bool problem = !string.IsNullOrEmpty(profile.Error);
            status.color = problem ? Warning : Silver;
            status.Text = problem ? Text("Profile error — progress may not be saved",
                "Ошибка профиля — прогресс может не сохраниться") :
                Text("Worlds visited  ","Посещено миров  ") + profile.Worlds.Count +
                Text("      Landings  ","      Посадок  ") + profile.Visits.Count;
            error.Text = problem ? profile.Error.Replace('\n',' ').Replace('\r',' ') : "";
            if (error.Text.Length > 72) error.Text = error.Text.Substring(0,71) + "…";
            status.rectTransform.anchoredPosition = new Vector2(65,problem ? 339 : 327);
        }

        SetupText Print(Transform parent, string caption, int x, int y, int w, int h, Color color, bool left = false)
        {
            var label = Label(parent,caption,x,y,w,left);
            label.rectTransform.sizeDelta = new Vector2(w,h);
            label.color = color;
            return label;
        }

        Button Control(Transform parent, string name, string caption, int x, int y, int w, Action click, int h = 46)
        {
            var button = Choice(parent,caption,x,y,w,click,h,fontHeight:22);
            button.name = name;
            return button;
        }

        void Build()
        {
            frame = Rect(transform,"Profile window",0,0,1368,798);
            MenuFrame.Mount(frame);
            Print(frame,Text("Captain ","Капитан ") + profile.CaptainName,-437,327,378,30,Amber,true);
            status = Print(frame,"",65,327,610,20,Silver);
            error = Print(frame,"",65,311,610,16,Warning);
            Control(frame,"Close profile",Text("Close","Закрыть"),536,327,180,Close);
            BuildStores(frame);
            Tint(Rect(frame,"Divider",-297,-86,2,508),Edge);
            const int left = -473;
            string[] ids = { "Profile log","Artifacts","Cargo","Roster","Flagship","Visited worlds" };
            string[] labels = { WithUnread(LogTitle), Text("Artifacts","Артефакты"), Text("Cargo","Груз"), Text("Roster","Состав флота"),
                Text("Flagship stats","Характеристики флагмана"), Text("Worlds visited","Посещённые миры") };
            for (int i = 0; i < labels.Length; ++i)
            {
                var view = (Section)i;
                sections[i] = Control(frame,ids[i],labels[i],left,124-i*82,300,() => Show(view),60);
            }
            logCaption = sections[(int)Section.Log].GetComponent<MenuButton>().caption;
            highlight = Rect(frame,"Active section",left-147,0,6,60);
            Tint(highlight,Cyan);

            right = Rect(frame,"Records",176,0,Width,740);
            title = Print(right,"",-140,136,620,28,Amber,true);
            back = Control(right,"Back to worlds",Text("< All worlds","< Все миры"),330,136,240,() => Show(Section.Worlds));
            recoveries = Control(right,"Recoveries",Text("Recovery history","Все находки"),330,136,240,() => Show(Section.Recoveries));
            summary = Print(right,"",0,90,Width,19,Muted,true);
            BuildTable(right);
            BuildFlagship(right);
            log = CaptainLogPanel.Create(right,Font,profile.Log);
            Tint(Rect(right,"Rule",0,-293,Width,2),Edge);
            pager = Rect(right,"Pages",0,-328,Width,48);
            previous = Control(pager,"Previous",Text("< Previous","< Назад"),-345,0,210,() => Page(-1));
            next = Control(pager,"Next",Text("Next >","Далее >"),345,0,210,() => Page(1));
            range = Print(pager,"",0,0,450,20,Silver);
        }

        void BuildStores(Transform parent)
        {
            string[] labels = { Text("Fuel","Топливо"), Text("Crew","Экипаж"), Text("Landers","Модули"),
                Text("Bio data","Биоданные"), Text("Cargo hold","Трюм"), Text("Mineral value","Цена минералов"),
                Text("Available RU","Баланс РЕ"), "CR" };
            for (int i = 0; i < stores.Length; i++)
            {
                var slot = Rect(parent,labels[i],(2*i-7)*79,246,152,86);
                Tint(slot,Graphite);
                Print(slot,labels[i],0,19,144,18,Cyan);
                stores[i] = Print(slot,"",0,-12,144,23,i == 5 ? Amber : Color.white);
                if (i != 4) continue;
                Tint(Rect(slot,"Capacity",0,-33,128,4),Ink);
                fill = Rect(slot,"Mineral load",-64,-33,0,4);
                fill.pivot = new Vector2(0,.5f);
                Tint(fill,SurfaceView.Beam[0]);
            }
        }

        void BuildTable(Transform parent)
        {
            table = Rect(parent,"Manifest",0,0,Width,740);
            empty = Print(parent,"",0,-90,Width,24,Muted);
            for (int j = 0; j < headings.Length; ++j)
                headings[j] = Print(table,"",0,49,1,17,Cyan,j == 0);
            for (int i = 0; i < Rows; i++)
            {
                int y = 8-i*39;
                int index = i;
                worlds[i] = Choice(table,"",0,y,Width,() => Show(Section.Recoveries,WorldAt(index)),35);
                worlds[i].name = "World " + i;
                var row = rows[i] = Rect(table,"Row " + i,0,y,Width,35);
                stripes[i] = Tint(Rect(row,"Channel",-447,0,6,35),Amber);
                for (int j = 0; j < headings.Length; ++j)
                    cells[i,j] = Print(row,"",0,0,1,20,Silver,j == 0);
                // Keep the non-interactive row background behind its text.
                Tint(row,Graphite);
            }
        }

        void Columns(params (string name,int width)[] columns)
        {
            int x = -430;
            for (int j = 0; j < headings.Length; ++j)
            {
                bool visible = j < columns.Length;
                headings[j].gameObject.SetActive(visible);
                int w = visible ? columns[j].width : 0;
                if (visible)
                {
                    headings[j].Text = columns[j].name;
                    headings[j].rectTransform.sizeDelta = new Vector2(w-12,17);
                    headings[j].rectTransform.anchoredPosition = new Vector2(x+w/2,49);
                }
                for (int i = 0; i < Rows; ++i)
                {
                    var label = cells[i,j];
                    label.gameObject.SetActive(visible);
                    if (!visible) continue;
                    label.rectTransform.sizeDelta = new Vector2(w-12,20);
                    label.rectTransform.anchoredPosition = new Vector2(x+w/2,0);
                    label.color = j == columns.Length-1 ? Amber : Silver;
                }
                x += w;
            }
        }

        // The four weapon arcs and performance figures follow DrawFlagshipStats in sis.c.
        void BuildFlagship(Transform parent)
        {
            flagship = Rect(parent,"Ship details",0,0,Width,740);
            Print(flagship,Text("WEAPONS","ОРУЖИЕ"),-220,49,402,18,Cyan,true);
            Print(flagship,Text("PERFORMANCE","ХАРАКТЕРИСТИКИ"),230,49,402,18,Cyan,true);
            string[] labels = { Text("Nose","Нос"), Text("Forward spread","Веерный залп"), Text("Sides","Борта"),
                Text("Aft","Корма"), Text("Tracking systems","Наведение"), Text("Maximum velocity","Макс. скорость"),
                Text("Turning rate","Манёвренность"), Text("Combat energy / 10 s","Энергия за 10 с"),
                Text("Fuel capacity","Запас топлива"), Text("Point defense","Защита") };
            for (int i = 0; i < labels.Length; ++i)
            {
                var row = Rect(flagship,labels[i],i < 5 ? -230 : 230,-1-(i%5)*58,440,50);
                Tint(row,Graphite);
                Print(row,labels[i],-74,0,254,20,Silver,true);
                stats[i] = Print(row,"",132,0,138,22,Amber);
            }
            drive = Print(flagship,"",0,-328,Width,21,Silver);
        }

        void ShipDetails()
        {
            var ship = profile.Ship;
            string Weapon(int slot) => ship.ModuleSlots[slot] switch {
                Module.Gun => Text("Gun","Пушка"), Module.Blaster => Text("Blaster","Бластер"),
                Module.Cannon => Text("Cannon","Орудие"), _ => Text("None","Нет")
            };
            summary.Text = ship.ShipName;
            stats[0].Text = Weapon(15);
            stats[1].Text = Weapon(14);
            stats[2].Text = Weapon(13);
            stats[3].Text = Weapon(0);
            stats[4].Text = ship.Trackers.ToString();
            stats[5].Text = ship.MaxVelocity.ToString();
            stats[6].Text = ship.TurningRate.ToString();
            stats[7].Text = ship.CombatEnergy.ToString("0.0");
            stats[8].Text = (ship.FuelCapacity / 100).ToString();
            stats[9].Text = ship.Defense.ToString();
            drive.Text = Text("Drive pairs  ","Пары двигателей  ") + ship.DrivePairs +
                Text("     Steering pairs  ","     Маневровые пары  ") + ship.SteeringPairs;
        }

        void UseArtifact(string flag)
        {
            if (section != Section.Artifacts || !CanEditShip) return;
            if (profile.Quests.Ultron.TryFit(flag))
            {
                changed = true;
                artifacts.Refresh(profile);
                Page(0);
            }
            else if (flag == "TALKING_PET" && profile.Transit.Active && profile.Quests.Pet.Aboard &&
                DialogueScene.Open(profile,new DialogueRequest("talkingpet",EncounterContext.Space,
                    Vector2Int.RoundToInt(profile.Transit.Position)))) Close();
            else if (flag == "UTWIG_BOMB" && CanDetonate) ConfirmBomb();
        }

        bool CanDetonate => profile.Quests.Bomb.CheckDetonation();

        // devices.c ends the campaign if the raw bomb is used. Require an
        // explicit second click, with Cancel selected for keyboard navigation.
        void ConfirmBomb()
        {
            frame.gameObject.SetActive(false);
            if (!bombPrompt)
            {
                bombPrompt = Rect(transform,"Utwig bomb confirmation",0,0,930,286);
                MenuFrame.Mount(bombPrompt);
                Print(bombPrompt,Text("Detonate the Utwig Bomb?","Взорвать бомбу утвигов?"),0,79,830,30,Warning);
                Print(bombPrompt,Text("This destroys the flagship and ends the current game.",
                    "Флагман будет уничтожен. Игра завершится."),0,29,830,22,Silver);
                Print(bombPrompt,Text("Your saves will be unchanged.","Сохранения останутся без изменений."),0,-9,830,22,Silver);
                Control(bombPrompt,"Cancel detonation",Text("Cancel","Отмена"),-185,-76,306,() => {
                    bombPrompt.gameObject.SetActive(false);
                    frame.gameObject.SetActive(true);
                    MenuEntrance.Play(frame);
                });
                Control(bombPrompt,"Confirm detonation",Text("Detonate","Взорвать"),185,-76,306,() => {
                    if (!CanDetonate || SceneFade.Busy || PauseMenu.Blocked) return;
                    SceneFade.Load("MainMenu");
                }).GetComponent<MenuButton>().caption.color = Warning;
            }
            bombPrompt.gameObject.SetActive(true);
            bombPrompt.GetComponentInChildren<Button>().Select();
            MenuEntrance.Play(bombPrompt);
        }

        WorldRecord WorldAt(int row) => profile.Worlds[profile.Worlds.Count - 1 - worldPage * Rows - row];
        static string Star(WorldRecord world) => world.Star == "Sol" ? Text("Sol","Солнце") : world.Star;
        static string Name(WorldRecord world) => NavigationHud.Name(new World { name = world.World });

        void Show(Section view, WorldRecord world = null, int startPage = 0)
        {
            if (view == Section.Log)
            {
                if (section == Section.Log) return;
                beforeLog = (section,selected,page);
            }
            else LeaveLog();
            var previousView = section;
            SetSection(view,world,startPage);
            if (view != previousView && frame.GetComponent<CanvasGroup>().blocksRaycasts)
                MenuEntrance.Play(right,MenuEntrance.Kind.Popup);
        }

        void SetSection(Section view, WorldRecord world, int startPage)
        {
            selected = world;
            section = view;
            page = view == Section.Worlds ? worldPage : startPage;
            var tab = view == Section.Recoveries ? (world == null ? Section.Cargo : Section.Worlds) : view;
            var button = sections[(int)tab];
            highlight.anchoredPosition = new Vector2(-620,((RectTransform)button.transform).anchoredPosition.y);
            title.rectTransform.anchoredPosition = new Vector2(-140,view == Section.Log ? 166 : 136);
            title.Text = view == Section.Log ? LogTitle : button.GetComponent<MenuButton>().caption.Text;
            back.gameObject.SetActive(world != null);
            recoveries.gameObject.SetActive(view == Section.Cargo);
            summary.gameObject.SetActive(view != Section.Log);
            empty.gameObject.SetActive(false);
            table.gameObject.SetActive(view is not (Section.Flagship or Section.Log or Section.Artifacts));
            if (artifacts) artifacts.gameObject.SetActive(view == Section.Artifacts);
            flagship.gameObject.SetActive(view == Section.Flagship);
            switch (view)
            {
                case Section.Log:
                    pager.gameObject.SetActive(false);
                    log.Open();
                    UpdateUnread();
                    return;
                case Section.Flagship:
                    pager.gameObject.SetActive(false);
                    ShipDetails();
                    return;
                case Section.Artifacts:
                    if (!artifacts) artifacts = ArtifactGallery.Create(right,Rows,UseArtifact);
                    artifacts.Refresh(profile);
                    summary.Text = Text("Devices and mission items aboard the flagship","Устройства и предметы на борту флагмана");
                    empty.Text = Text("No artifacts aboard","Нет артефактов на борту");
                    break;
                case Section.Cargo:
                    summary.Text = Text("Mineral prices at the Earth starbase","Цены на минералы на земной базе");
                    Columns((Text("MINERAL CATEGORY","КАТЕГОРИЯ МИНЕРАЛОВ"),340),(Text("RU / UNIT","РЕ ЗА ЕД."),170),
                        (Text("IN HOLD","В ТРЮМЕ"),170),(Text("VALUE (RU)","СУММА (РЕ)"),180));
                    break;
                case Section.Roster:
                    Columns((Text("SHIP","КОРАБЛЬ"),332),(Text("COMMAND","КОМАНДОВАНИЕ"),200),
                        (Text("CREW","ЭКИПАЖ"),148),(Text("TRANSFER","ПЕРЕВОД"),180));
                    break;
                case Section.Worlds:
                    summary.Text = Text("Select a world to review recovered resources","Выберите мир для просмотра собранных ресурсов");
                    empty.Text = Text("No worlds visited","Нет посещённых миров");
                    Columns((Text("SYSTEM","СИСТЕМА"),256),(Text("WORLD","МИР"),198),
                        (Text("LANDINGS","ПОСАДКИ"),136),(Text("MINERALS","МИНЕРАЛЫ"),154),(Text("BIO","БИО"),116));
                    break;
                case Section.Recoveries:
                    Columns((Text("RESOURCE","РЕСУРС"),380),(Text("CATEGORY","КАТЕГОРИЯ"),300),(Text("AMOUNT","КОЛИЧЕСТВО"),180));
                    title.Text = world == null ? Text("Recovery history","Все находки") : Star(world) + "  /  " + Name(world);
                    empty.Text = Text("No resources recovered","Нет собранных ресурсов");
                    if (world == null)
                    {
                        summary.Text = Text("All successful expeditions, including cargo already sold",
                            "Все успешные экспедиции, включая уже проданный груз");
                        break;
                    }
                    int scans = 0;
                    for (int i = 0; i < 3; i++) scans += (world.Scans >> i) & 1;
                    summary.Text = Text("Scans ","Сканы ") + scans + "/3" +
                        Text("    Landings ","    Посадок ") + world.Landings +
                        Text("    Fuel used ","    Расход топлива ") + $"{world.FuelCost / 100f:0.00}" +
                        Text("    Crew lost ","    Погибло ") + world.Casualties +
                        Text("    Landers lost ","    Модулей потеряно ") + world.Losses;
                    break;
            }
            Page(0);
        }

        public void OnScroll(PointerEventData eventData)
        {
            if (frame.gameObject.activeSelf && section != Section.Log && eventData.scrollDelta.y != 0)
                Page(eventData.scrollDelta.y > 0 ? -1 : 1);
        }

        string CrewHint()
        {
            var ship = profile.Ship;
            if (ship.Fleet.Length == 0) return Text("No escorts to transfer crew to.","Нет кораблей для перевода экипажа.");
            if (!CanEditShip) return Text("Transfer crew in flight or orbit","Перевод экипажа доступен в полёте или на орбите");
            if (ship.Crew == ship.CrewCapacity && Array.TrueForAll(ship.Fleet,e => e.Crew >= e.Stats.Crew))
                return Text("All ships are fully crewed.","Все корабли полностью укомплектованы.");
            return Text("-1  To flagship       +1  From flagship","-1  На флагман       +1  С флагмана");
        }

        void TransferCrew(int row, int delta)
        {
            if (section != Section.Roster || !CanEditShip ||
                !profile.Ship.TryTransferCrew(page * Rows + row - 1,delta)) return;
            changed = true;
            RefreshShip();
            Page(0);
        }

        void CrewButtons(int row, int index)
        {
            bool visible = section == Section.Roster && index > 0 && CanEditShip;
            if (!toEscort[row])
            {
                if (!visible) return;
                var cell = cells[row,3].transform;
                toFlagship[row] = Control(cell,"To flagship","-1",-44,0,80,() => TransferCrew(row,-1),33);
                toEscort[row] = Control(cell,"From flagship","+1",44,0,80,() => TransferCrew(row,1),33);
            }
            toFlagship[row].gameObject.SetActive(visible);
            toEscort[row].gameObject.SetActive(visible);
            if (!visible) return;
            toFlagship[row].interactable = profile.Ship.CanTransferCrew(index-1,-1);
            toEscort[row].interactable = profile.Ship.CanTransferCrew(index-1,1);
        }

        void Page(int change)
        {
            var ship = profile.Ship;
            var resources = selected == null ? profile.Inventory : selected.Gathered;
            int count = section switch {
                Section.Cargo => ship.ByCategory.Length,
                Section.Artifacts => artifacts.Count,
                Section.Roster => ship.Fleet.Length + 1,
                Section.Worlds => profile.Worlds.Count,
                Section.Recoveries => resources.Count,
                _ => 0
            };
            if (section == Section.Flagship) return;
            if (section == Section.Roster)
                summary.Text = Text("Escorts  ","Кораблей сопровождения  ") + ship.Fleet.Length + " / 12       " + CrewHint();
            page = Mathf.Clamp(page + change,0,(count - 1) / Rows);
            if (section == Section.Worlds) worldPage = page;
            int start = page * Rows;
            pager.gameObject.SetActive(true);
            previous.gameObject.SetActive(count > Rows);
            next.gameObject.SetActive(count > Rows);
            previous.interactable = start > 0;
            next.interactable = start + Rows < count;
            range.Text = section == Section.Cargo ? Text("Mineral value   ","Цена минералов   ") +
                ship.MineralValue + Text(" RU"," РЕ") :
                count == 0 ? "" : $"{start + 1} - {Mathf.Min(start + Rows,count)}  /  {count}";
            empty.gameObject.SetActive(count == 0);
            if (section == Section.Artifacts)
            {
                artifacts.ShowPage(start,profile,CanEditShip);
                return;
            }
            for (int i = 0; i < Rows; i++)
            {
                int index = start + i;
                bool world = section == Section.Worlds;
                rows[i].gameObject.SetActive(index < count);
                worlds[i].gameObject.SetActive(index < count && world);
                if (index >= count) continue;
                CrewButtons(i,index);
                rows[i].GetComponent<Image>().enabled = !world;
                stripes[i].color = Cyan;
                switch (section)
                {
                    case Section.Cargo:
                        stripes[i].color = MapOverlay.MineralColor(index);
                        cells[i,0].Text = Minerals.Name(index);
                        cells[i,1].Text = Minerals.Price(index).ToString();
                        cells[i,2].Text = ship.ByCategory[index].ToString();
                        cells[i,3].Text = (ship.ByCategory[index] * Minerals.Price(index)).ToString();
                        break;
                    case Section.Roster:
                        var escort = index == 0 ? null : ship.Fleet[index-1];
                        cells[i,0].Text = escort == null ? ship.ShipName : ShipLabels.Name(escort.Stats);
                        cells[i,1].Text = escort == null ? profile.CaptainName : escort.Fwiffo ?
                            Text("Fwiffo","Фвиффо") : Text("Escort ","Эскорт ") + index.ToString("00");
                        cells[i,2].Text = escort == null ? $"{ship.Crew} / {ship.CrewCapacity}" :
                            escort.Crew > escort.Stats.Crew ? escort.Crew.ToString() :
                            $"{escort.Crew} / {escort.Stats.Crew}";
                        cells[i,2].color = Amber;
                        cells[i,3].Text = escort == null ? Text("Flagship","Флагман") : "";
                        break;
                    case Section.Worlds:
                        var record = WorldAt(i);
                        cells[i,0].Text = Star(record);
                        cells[i,1].Text = Name(record);
                        cells[i,2].Text = record.Landings.ToString();
                        cells[i,3].Text = record.Minerals.ToString();
                        cells[i,4].Text = record.Bio.ToString();
                        break;
                    case Section.Recoveries:
                        var item = resources[index];
                        stripes[i].color = cells[i,2].color = SurfaceView.Beam[item.Kind];
                        cells[i,0].Text = DiscoveryText.Name(item.Name);
                        cells[i,1].Text = item.Kind switch {
                            0 => Minerals.Name(item.Category), 1 => Text("Discovery","Находка"), _ => Text("Bio data","Биоданные")
                        };
                        cells[i,2].Text = item.Amount.ToString();
                        break;
                }
            }
        }
    }
}
