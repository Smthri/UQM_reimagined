using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UQM.Melee;
using UQM.PlanetSurface;
using UQM.SolarSystem;
using UQM.Starbase;
using static UQM.Title.GameLanguage;

namespace UQM.Title
{
    // The picker and combat sidebar share these names. Keep the simulation keys stable.
    static class ShipLabels
    {
        public static string Name(in ShipStats stats) => GameLanguage.Russian ? Russian(stats).name : stats.Name;

        public static (string race, string name, string primary, string secondary) Russian(in ShipStats stats) =>
            stats.Key switch
            {
                "flagship" when stats.Name == Fleet.FlagshipName => ("Предтечи", "Флагман Предтеч", "Орудия", "Точечная оборона"),
                "samatra" => ("Предтечи", "Са-Матра", "Огненные шары", "Часовые"),
                "guardian" => ("Андросинты", "Страж андросинтов", "Кислотные пузыри", "Режим кометы"),
                "skiff" => ("Арилоу", "Скиф арилоу", "Автолазер", "Телепортация"),
                "broodhome" => ("Ченджесу", "Гнездо ченджесу", "Кристалл", "Запуск ДОГИ"),
                "avatar" => ("Чммр", "Аватар чммр", "Тяжёлый лазер", "Тяговый луч"),
                "mauler" => ("Друуджи", "Крушитель друуджей", "Пушка с отдачей", "Сжечь члена экипажа"),
                "cruiser" => ("Земляне", "Крейсер землян", "Ядерная ракета", "Точечная оборона"),
                "avenger" => ("Илвраты", "Мститель илвратов", "Огнемёт", "Маскировка"),
                "marauder" => ("Кор-Ах", "Мародёр кор-ахов", "Режущий диск", "Огненное кольцо"),
                "trader" => ("Мелнормы", "Торговец мелнормов", "Зарядный выстрел", "Луч дезориентации"),
                "xform" => ("Ммрнмхрм", "X-корабль ммрнмхрм", "Лазеры / ракеты", "Трансформация"),
                "ywing" => ("Ммрнмхрм", "Y-корабль ммрнмхрм", "Управляемые ракеты", "Трансформация"),
                "podship" => ("Майконы", "Спора майконов", "Плазмоид", "Рост экипажа"),
                "nemesis" => ("Орзы", "Немезида орзов", "Гаубица", "Высадка десанта"),
                "fury" => ("Пкунки", "Фурия пкунков", "Тройная пушка", "Оскорбление"),
                "scout" => ("Шофиксти", "Разведчик шофиксти", "Энергодротик", "Самоподрыв"),
                "probe" => ("Слайлендро", "Зонд слайлендро", "Молния", "Поглотить астероид"),
                "eluder" => ("Спати", "Неуловимый спати", "Носовая пушка", "Кормовые ракеты"),
                "blade" => ("Супоксы", "Клинок супоксов", "Сгустки слизи", "Боковой ход"),
                "penetrator" => ("Сирены", "Пронзатель сирен", "Стилет", "Зов сирен"),
                "torch" => ("Траддаши", "Факел траддашей", "Бластер", "Форсаж"),
                "drone" => ("Умга", "Трутень умга", "Конус антиматерии", "Скачок назад"),
                "dreadnought" => ("Ур-Кван", "Дредноут ур-кванов", "Термоядерный залп", "Выпуск истребителей"),
                "jugger" => ("Утвиги", "Джаггер утвигов", "Шестистволка", "Поглощающий щит"),
                "intruder" => ("ВУКС", "Захватчик ВУКС", "Гигаваттный лазер", "Мины-липучки"),
                "terminator" => ("Йехаты", "Терминатор йехатов", "Спаренные пушки", "Силовой щит"),
                "stinger" => ("Зок-Фот-Пик", "Жало зок-фот-пиков", "Струя антиматерии", "Язык"),
                _ => (stats.Name.Split(' ')[0], stats.Name, stats.Primary, stats.Secondary)
            };
    }

    // Each portrait explicitly selects the side edited by the shared roster.
    public sealed class MeleePicker : TitlePanel, IScrollHandler
    {
        const int PageHeight = 648;
        static readonly Color Cyan = new Color32(98, 222, 255, 255);
        static readonly Color Orange = new Color32(255, 147, 78, 255);

        sealed class Side
        {
            public Button heading, flagship, random;
            public Image header;
            public RawImage portrait;
            public RenderTexture fitted;
            public bool redraw;
            public SetupText role, unknown, name, crew, energy, points, action;
            public SetupText primaryKey, primary, secondaryKey, secondary;
        }

        readonly Button[] ships = new Button[Fleet.Stats.Length];
        readonly SetupText[] raceLabels = new SetupText[Fleet.Stats.Length];
        Side player, computer;
        ScrollWindow scroll;
        CanvasGroup panel;
        CanvasGroup roster, workshop;
        FlagshipOutfitter outfitter;
        Button back;
        RawImage title;
        SetupText russianTitle, instruction, movement, editingSide;
        bool choosingCPU, editing, editorRussian;
        int ChoiceIndex => choosingCPU ? Fleet.Opponent : Fleet.Player;
        Side Current => choosingCPU ? computer : player;
        Button Focus => editing ? outfitter.Selected : ChoiceIndex == (int)Hull.Flagship ? Current.flagship :
            ChoiceIndex < 0 ? Current.random : ships[ChoiceIndex];

        public static MeleePicker Create(TitleMenu owner)
        {
            var panel = Rect(owner.transform, "Melee picker", 0, 0, 1576, 888);
            panel.SetSiblingIndex(owner.blackout.transform.GetSiblingIndex());
            MenuFrame.Mount(panel).raycastTarget = true;

            var picker = panel.gameObject.AddComponent<MeleePicker>();
            picker.panel = panel.gameObject.AddComponent<CanvasGroup>();
            picker.menu = owner;
            picker.Build();
            return picker;
        }

        public Button Open(bool returningFromSetup = false)
        {
            RefreshCaptions();
            title.enabled = !Russian;
            russianTitle.enabled = Russian;
            var controls = TitleSettings.Current.combat;
            string Key(int i) => CombatBindings.Label(controls[i]);
            movement.Text = Russian
                ? $"{Key(0)}  Тяга     {Key(1)} / {Key(2)}  Поворот     Мышь  Башня орзов"
                : $"{Key(0)}  Thrust     {Key(1)} / {Key(2)}  Turn     Mouse  Orz turret";
            player.primaryKey.Text = Text("Primary", "Огонь") + "   /   " + Key(3);
            player.secondaryKey.Text = Text("Secondary", "Спецприём") + "   /   " + Key(4);
            if (outfitter && editorRussian != Russian)
            {
                outfitter.gameObject.SetActive(false);
                Destroy(outfitter.gameObject);
                outfitter = null;
            }
            Refresh(returningFromSetup && choosingCPU);
            ShowWorkshop(returningFromSetup && editing, true);
            return Focus;
        }

        void Update()
        {
            scroll.Tick();
            if (!panel.blocksRaycasts) return;
            if (!editing && (LostPortrait(player) || LostPortrait(computer))) Refresh(choosingCPU);
            if (menu.input.cancel.action.WasPressedThisFrame() ||
                editing && Keyboard.current?.backspaceKey.wasPressedThisFrame == true)
            {
                if (editing) ShowWorkshop(false);
                else menu.CloseMelee();
            }
            else if (MenuBindings.Page != 0) Step(MenuBindings.Page);
        }

        static bool LostPortrait(Side side) =>
            side.fitted && side.portrait.enabled && side.portrait.texture == side.fitted && !side.fitted.IsCreated();

        public void OnScroll(PointerEventData e)
        {
            if (e.scrollDelta.y != 0) Step(e.scrollDelta.y > 0 ? -1 : 1);
        }

        void Step(int direction)
        {
            if (ChoiceIndex == (int)Hull.Flagship && editing != (direction > 0))
                ShowWorkshop(direction > 0);
        }

        CanvasGroup Page(string name, int index)
        {
            var rect = Rect(scroll.Content,name,0,-PageHeight*index-PageHeight/2,1392,PageHeight);
            rect.anchorMin = rect.anchorMax = new Vector2(.5f,1);
            return rect.gameObject.AddComponent<CanvasGroup>();
        }

        void Build()
        {
            title = Rect(transform, "Super Melee!", 0, 358, 320, 62).gameObject.AddComponent<RawImage>();
            title.texture = menu.meleeButton.transform.Find("Label").GetComponent<RawImage>().texture;
            title.color = Amber;
            title.raycastTarget = false;
            russianTitle = Label(title.transform, "Супербой!", 0, 0, 320);
            russianTitle.color = Amber;
            russianTitle.rectTransform.sizeDelta = new Vector2(320, 62);

            // Keep the battle and navigation controls fixed while the roster
            // scrolls to the full-size fitting table beneath it.
            var view = Rect(transform,"Ship selection",0,0,1392+2*ScrollWindow.Gutter,PageHeight);
            scroll = ScrollWindow.Create(view,"Ships and equipment","ships",Step);
            scroll.Layout(PageHeight);
            roster = Page("Roster",0);
            workshop = Page("Flagship workshop",1);
            var body = roster.transform;
            instruction = Label(body, "", 0, 294, 672);
            for (int i = 0; i < ships.Length; i++)
            {
                int index = i;
                var ship = Choice(body, "", (i%5-2)*136, 212-i/5*107, 130, () => Pick(choosingCPU, index), 101);
                ship.name = Fleet.Names[i];
                var picture = Portrait(ship.transform, 11, 80);
                picture.uvRect = Tile(i);
                var race = Fleet.Names[i].Split(' ')[0];
                raceLabels[i] = SmallText(ship.transform, race, 0, -36, 124, ShipLabels.Russian(Fleet.Stats[i]).race);
                ships[i] = ship;
            }

            player = MakeSide(body, false);
            computer = MakeSide(body, true);
            movement = SmallText(body, "", 0, -295, 676);
            back = Choice(transform,"Choose ships",-524,359,344,() => ShowWorkshop(false),54,"Выбор кораблей",28);
            editingSide = Label(transform,"",480,359,424);

            var footer = Rect(transform, "Actions", 0, -359, 1392, 54);
            Choice(footer, "Main menu", -525, 0, 342, menu.CloseMelee, 54, "Главное меню");
            Choice(footer, "Exit to Windows", -175, 0, 342, menu.QuitFromMelee, 54, "Выйти из игры");
            Choice(footer, "Settings", 175, 0, 342, menu.SetupFromMelee, 54, "Настройки");
            var battle = Choice(footer, "Battle!", 525, 0, 342, menu.LaunchMelee, 54, "В бой!");
            AccentCaption(battle).color = Amber;
        }

        // These captions already have a team or action colour. Keep them
        // bright at rest and let the two animated pointers show focus.
        static SetupText AccentCaption(Button button)
        {
            var colors = button.colors;
            colors.normalColor = Color.white;
            button.colors = colors;
            return button.GetComponent<MenuButton>().caption;
        }

        Side MakeSide(Transform body, bool cpu)
        {
            int x = cpu ? 524 : -524;
            var side = new Side();
            side.heading = Choice(transform,"",x,359,344,() => Edit(cpu),54);
            side.heading.name = cpu ? "Computer" : "Player";
            side.header = Tint(Rect(side.heading.transform,"Heading",0,0,344,54),Graphite);
            side.header.transform.SetAsFirstSibling();
            side.role = Label(side.heading.transform,side.heading.name,0,0,280,russian: cpu ? "Компьютер" : "Игрок");
            var card = Choice(body, "", x, 64, 344, () => Edit(cpu), 512);
            card.name = cpu ? "Computer ship" : "Player ship";
            var parent = card.transform;
            side.portrait = Portrait(parent, 134, 232);
            side.unknown = Label(parent, "?", 0, 134, 200);
            side.unknown.rectTransform.sizeDelta = new Vector2(200, 140);
            side.name = Label(parent, "", 0, -16, 300);
            side.name.color = Color.white;
            side.crew = SmallText(parent, "", -82, -54, 156);
            side.energy = SmallText(parent, "", 82, -54, 156);
            side.points = SmallText(parent, "", 0, -84, 320);
            side.primaryKey = SmallText(parent, "Primary", 0, -128, 306, "Огонь");
            side.primary = Label(parent, "", 0, -161, 320);
            side.secondaryKey = SmallText(parent, "Secondary", 0, -201, 306, "Спецприём");
            side.secondary = Label(parent, "", 0, -233, 320);
            side.primaryKey.color = side.secondaryKey.color = cpu ? Orange : Cyan;

            side.flagship = Choice(body,"Flagship",x,-229,344,() => Outfit(cpu),56,fontHeight:28);
            side.flagship.name = cpu ? "Computer flagship" : "Player flagship";
            side.action = AccentCaption(side.flagship);
            side.random = Choice(body, "Random", x, -292, 344, () => Pick(cpu, -1), 54, "Случайный",28);
            return side;
        }

        SetupText SmallText(Transform parent, string text, int x, int y, int width, string russian = null)
        {
            var label = Label(parent, text, x, y, width, russian: russian);
            label.rectTransform.sizeDelta = new Vector2(width, 23);
            return label;
        }

        RawImage Portrait(Transform parent, int y, int size)
        {
            var picture = Rect(parent, "Portrait", 0, y, size, size).gameObject.AddComponent<RawImage>();
            picture.texture = menu.roster;
            picture.raycastTarget = false;
            return picture;
        }

        static UnityEngine.Rect Tile(int index) =>
            new UnityEngine.Rect(index%5 * .2f, index/5 * .2f, .2f, .2f);

        void Edit(bool cpu)
        {
            Refresh(cpu);
            Focus.Select();
        }

        void Outfit(bool cpu)
        {
            choosingCPU = cpu;
            Pick(cpu,(int)Hull.Flagship);
            ShowWorkshop(true);
        }

        void ShowWorkshop(bool show, bool immediate = false)
        {
            editing = show;
            if (show)
            {
                if (!outfitter)
                {
                    var area = Rect(workshop.transform,"Outfit flagship",0,0,1392,PageHeight);
                    outfitter = area.gameObject.AddComponent<FlagshipOutfitter>();
                    editorRussian = Russian;
                }
                outfitter.ShowMelee(menu,Fleet.Loadout(choosingCPU));
                Current.redraw = true;
                editingSide.Text = choosingCPU ? Text("Computer flagship","Флагман компьютера") :
                    Text("Player flagship","Флагман игрока");
                editingSide.color = choosingCPU ? Orange : Cyan;
            }
            else if (!immediate) Refresh(choosingCPU);

            // Keep keyboard navigation and mouse clicks on the visible page.
            roster.interactable = roster.blocksRaycasts = !show;
            workshop.interactable = workshop.blocksRaycasts = show;
            player.heading.gameObject.SetActive(!show);
            computer.heading.gameObject.SetActive(!show);
            back.gameObject.SetActive(show);
            editingSide.enabled = show;
            scroll.ScrollTo(show ? PageHeight : 0,immediate);
            if (!immediate) Focus.Select();
        }

        void Pick(bool cpu, int index)
        {
            if (cpu) Fleet.Opponent = index;
            else Fleet.Player = index;
            Refresh(choosingCPU);
        }

        void Refresh(bool cpu)
        {
            choosingCPU = cpu;
            instruction.Text = cpu ? Text("Choose the computer's ship", "Выберите корабль компьютера")
                                   : Text("Choose your ship", "Выберите свой корабль");
            instruction.color = cpu ? Orange : Cyan;
            Show(player, Fleet.Player, Cyan, !cpu, Fleet.Loadout(false));
            Show(computer, Fleet.Opponent, Orange, cpu, Fleet.Loadout(true));
            int height = ChoiceIndex == (int)Hull.Flagship ? PageHeight*2 : PageHeight;
            if (scroll.Limit != height-PageHeight) scroll.Layout(height);
            for (int i = 0; i < raceLabels.Length; i++)
                raceLabels[i].color = i == ChoiceIndex ? instruction.color : Silver;
        }

        void Show(Side side, int index, Color accent, bool active, Supplies ship)
        {
            side.header.color = active ? accent : Graphite;
            side.role.color = active ? Graphite : accent;
            side.action.Text = ship != null ? Text("Outfit flagship","Оснастить флагман") : Text("Select flagship","Выбрать флагман");
            side.action.color = ship != null ? accent : Amber;
            side.portrait.enabled = index >= 0;
            side.unknown.enabled = index < 0;
            if (index < 0)
            {
                side.name.Text = Text("Random ship", "Случайный корабль");
                side.crew.Text = side.energy.Text = "";
                side.points.Text = Text("Chosen at launch", "Выбор в начале боя");
                side.primary.Text = side.secondary.Text = "?";
                return;
            }
            var stats = ship?.BattleStats ?? Fleet.Stats[index];
            if (ship != null)
            {
                if (!side.fitted) side.fitted = new RenderTexture(464,464,24) { name = side.flagship.name };
                if (side.redraw || !side.fitted.IsCreated())
                {
                    FlagshipStatus.Render(side.fitted,stage => {
                        var model = FlagshipModel.Create(stage.transform,ship).transform;
                        model.localScale *= 224;
                        model.localRotation = Quaternion.Euler(0,18,-25);
                    },232,transparent:true);
                    side.redraw = false;
                }
                side.portrait.texture = side.fitted;
                side.portrait.uvRect = new Rect(0,0,1,1);
            }
            else
            {
                side.portrait.texture = menu.roster;
                side.portrait.uvRect = Tile(index);
            }
            var ru = ShipLabels.Russian(stats);
            side.name.Text = Text(stats.Name, ru.name);
            side.crew.Text = Text("Crew ", "Экипаж ") + stats.Crew;
            side.energy.Text = Text("Energy ", "Энергия ") + stats.Energy;
            side.points.Text = ship == null ? Text($"{stats.Cost} points", $"Цена в очках — {stats.Cost}") :
                Text($"Speed  {ship.MaxVelocity}    Turn  {ship.TurningRate}",$"Скорость  {ship.MaxVelocity}    Поворот  {ship.TurningRate}");
            side.primary.Text = ship?.HasGuns == false ? Text("No guns","Нет орудий") : Text(stats.Primary, ru.primary);
            side.secondary.Text = ship?.Defense == 0 ? Text("None fitted","Не установлена") : Text(stats.Secondary, ru.secondary);
        }

        void OnDestroy()
        {
            if (player?.fitted) Destroy(player.fitted);
            if (computer?.fitted) Destroy(computer.fitted);
        }
    }
}
