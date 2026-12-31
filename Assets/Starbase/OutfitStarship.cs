using System;
using System.Collections.Generic;
using UQM.PlanetSurface;
using UQM.SolarSystem;
using UQM.Title;
using UnityEngine;
using UnityEngine.UI;
using static UQM.Title.GameLanguage;

namespace UQM.Starbase
{
    public sealed class OutfitStarship : StationPanel
    {
        [SerializeField] AudioClip spark;
        FlagshipOutfitter outfitter;
        protected override string Service => Text("Outfit Starship","Оснастить флагман");
        protected override string Hint => Text("Left-drag up or down to tilt. Choose a mount, then a part.",
            "Наклон — ЛКМ вверх или вниз. Выберите гнездо, затем модуль.");
        internal int Price(int id) => Profile.Story.prices[id] * 50;
        internal void Weld() => Sounds.PlayOneShot(spark,.72f);

        protected override void Build()
        {
            // DoOutfit rounds hundredths remaining from lander trips once on entry.
            Ship.Fuel = ((Ship.Fuel + 50) / 100) * 100;
            outfitter = gameObject.AddComponent<FlagshipOutfitter>();
            outfitter.BuildStation(this, Ship, Font);
        }

        protected override void Refresh() => outfitter.Refresh();
    }

    // The two hosts share the same sockets, compatibility checks and model.
    // Only the station host can enter, buy equipment for or save a campaign.
    internal sealed partial class FlagshipOutfitter
    {
        enum Rack { Module, Drive, Jet }
        const int Left = -341, Right = 480, TableY = 70, TableWidth = 710;
        static readonly Color Red = new Color32(255,135,106,255), Green = new Color32(105,230,160,255);
        static readonly Color Ice = new Color32(112,222,255,255);
        bool Bomb => Ship.BombInstalled;
        static string RU => Text("RU","РЕ");
        readonly Button[] items = new Button[14];
        readonly SetupText[] costs = new SetupText[14], names = new SetupText[14], secondLines = new SetupText[14];
        readonly RawImage[] pictures = new RawImage[14];
        readonly List<int> choices = new();
        readonly List<(LanderUpgrade upgrade, SetupText state)> upgrades = new();
        Button buyFuel, sellFuel, fill, addLander, sellLander, remove;
        SetupText fuel, landers, socket, fitted, equipment, stats, weapons, limit;
        RenderTexture catalogue, tankPreview;
        ShipPreview preview;
        Transform flagship;
        RectTransform sockets;
        readonly RectTransform[] rows = new RectTransform[5];
        Button reset;
        const float Length = 750, InitialBank = 24, MaxBank = 38;
        float bank = InitialBank, railDepth, spineDepth;
        int tankAmount = -1, tankType;
        RawImage installed;
        readonly RectTransform[] markers = new RectTransform[2];
        Button selected;
        Rack rack;
        int slot;
        bool free;

        // A zero campaign price means an unknown design. Keep those unlocks
        // intact while overriding both purchases and refunds in developer mode.
        bool Available(int id) => free || station.Price(id) > 0;
        int Price(int id) => free ? 0 : station.Price(id);
        int FuelPrice => free ? 0 : 20;
        bool CanPay(int cost) => free || cost <= Ship.ResourceUnits;
        string DisplayCost(int cost) => free ? Text("Free","Бесплатно") :
            (cost < 0 ? "+" : "") + $"{Math.Abs(cost)} {RU}";
        int Installed => rack switch {
            Rack.Drive => Ship.DriveSlots[slot] ? 1 : 0,
            Rack.Jet => Ship.JetSlots[slot] ? 2 : 0,
            _ => (int)Ship.ModuleSlots[slot]
        };
        static bool Weapon(int index) => index == 0 || index >= 13;
        bool Compatible(int id)
        {
            if (!Available(id)) return false;
            if (rack != Rack.Module) return id == (int)rack;
            if (id < 3 || slot < Ship.FixedModuleCount || (Bomb && id == (int)Module.StorageBay)) return false;
            return id < (int)Module.Gun || id > (int)Module.Cannon || Weapon(slot);
        }

        static string Part(int id) => id switch {
            1 => Text("Fusion thrusters","Термоядерные двигатели"),
            2 => Text("Turning jets","Маневровые двигатели"),
            3 => Text("Crew pod","Жилой отсек"),
            4 => Text("Storage bay","Грузовой отсек"),
            5 => Text("Fuel tank","Топливный бак"),
            6 => Text("High-efficiency tank","Улучшенный бак"),
            7 => Text("Dynamo unit","Генератор"),
            8 => Text("Shiva furnace","Реактор «Шива»"),
            9 => Text("Ion bolt gun","Ионная пушка"),
            10 => Text("Fusion blaster","Термоядерный бластер"),
            11 => Text("Hellbore cannon","Пушка «Хеллбор»"),
            12 => Text("Tracking system","Система наведения"),
            13 => Text("Point defense","Точечная оборона"),
            _ => Text("Empty","Пусто")
        };

        void Build()
        {
            Tint(Rect(transform,"Flagship stats",0,304,1392,36),Graphite);
            equipment = station ? Caption("",-505,304,356,19,Ice) : Caption("",-582,304,208,22,Ice);
            stats = station ? Caption("",-71,304,470,19,Color.white) : Caption("",-156,304,602,22,Color.white);
            weapons = station ? Caption("",435,304,492,19,Silver) : Caption("",426,304,518,22,Silver);

            Tint(Rect(transform,"Assembly table",Left,TableY,TableWidth,396),Ink);
            Color grid = new Color32(28,34,36,255);
            for (int i=-8; i<=8; ++i) Tint(Rect(transform,"Grid",Left+40*i,TableY,1,396),grid);
            for (int i=-4; i<=4; ++i) Tint(Rect(transform,"Grid",Left,TableY+40*i,TableWidth,1),grid);
            var image = Rect(transform,"Fitted flagship",Left,TableY,TableWidth,396).gameObject.AddComponent<RawImage>();
            image.gameObject.AddComponent<RectMask2D>();
            preview = image.gameObject.AddComponent<ShipPreview>();
            preview.Initialize(TableWidth,396,Tilt);
            var templates = FlagshipModel.Templates;
            railDepth = templates.Find("drive0").localPosition.z;
            spineDepth = templates.Find("module0").localPosition.z;
            sockets = Rect(image.transform,"Sockets",0,0,0,0);
            for (int i=0; i<rows.Length; ++i) rows[i] = Rect(sockets,"Mount row",0,0,0,0);
            tankPreview = new RenderTexture(256,256,24) { name="Fitted fuel tank" };
            catalogue = new RenderTexture(1024,1024,24) { name="Flagship equipment" };
            Mounts(Rack.Module,Ship.ModuleSlots.Length);
            Mounts(Rack.Drive,Ship.DriveSlots.Length);
            Mounts(Rack.Jet,Ship.JetSlots.Length);
            for (int i=0; i<markers.Length; ++i)
            {
                var marker = markers[i] = Rect(sockets,"Selected socket",0,0,32,0);
                foreach (int side in new[]{-1,1})
                {
                    var bar = Rect(marker,"Locator",0,0,32,4);
                    bar.anchorMin = bar.anchorMax = new Vector2(.5f,side == 1 ? 1 : 0);
                    Tint(bar,Amber);
                    foreach (int end in new[]{-1,1}) Tint(Rect(bar,"Corner",end*15,-5*side,3,11),Amber);
                }
            }

            reset = Command("Reset view",Text("Reset view","Сброс вида"),Left+276,TableY+174,138,32,() => {
                bank = InitialBank;
                Pose();
                selected.Select();
            },18);
            RebuildShip();
            if (station) BuildUpgrades();
            else BuildCrew();
            MenuFrame.Mount(Rect(transform,"Parts store",Right,72,436,408),slim:true);
            socket = Caption("",Right,244,380,23,Amber);
            installed = Picture(transform,0,Right-144,181,98);
            fitted = Caption("",Right+49,201,278,23,Color.white);
            remove = Command(station ? "Sell equipment" : "Remove equipment","Remove",Right+49,157,276,42,() => Change(0),station ? 21 : 22);
            limit = Caption("",Right,115,385,station ? 18 : 21,Red);
            Tint(Rect(transform,"Supply divider",Right,94,384,2),Edge);
            fuel = Caption("",Right,71,382,station ? 20 : 23,Ice);
            if (station)
            {
                sellFuel = Command("Sell fuel","-1",Right-138,29,94,42,() => Fuel(-1));
                buyFuel = Command("Buy fuel","+1",Right-35,29,94,42,() => Fuel(1));
                fill = Command("Fill tanks",Text("Fill tanks","Заправить"),Right+104,29,163,42,() => Fuel(FuelAvailable),21);
            }
            else
            {
                sellFuel = Command("Remove fuel","-1",Right-162,29,58,42,() => Fuel(-1));
                buyFuel = Command("Add fuel","+1",Right-96,29,58,42,() => Fuel(1));
                fill = Command("Fill tanks",Text("Fill","Залить"),Right+2,29,122,42,() => Fuel(FuelAvailable),22);
                drain = Command("Drain tanks",Text("Drain","Слить"),Right+131,29,120,42,() => Fuel(-Ship.Fuel/100),22);
            }
            Tint(Rect(transform,"Hangar divider",Right,-11,384,2),Edge);
            var lander = Picture(transform,0,Right-155,-69,82);
            landers = Caption("",Right+41,-40,300,station ? 20 : 22,Ice);
            sellLander = Command(station ? "Sell lander" : "Remove lander","-1",Right-38,-86,146,48,() => Lander(-1),station ? 19 : 22);
            addLander = Command(station ? "Buy lander" : "Add lander","+1",Right+118,-86,146,48,() => Lander(1),station ? 19 : 22);

            for (int id=1; id<items.Length; ++id)
            {
                int part = id;
                var card = items[id] = Command("Fit "+id,"",0,0,220,174,() => Change(part));
                pictures[id] = Picture(card.transform,id,0,26,110);
                names[id] = Label(card.transform,Part(id),0,-43,206);
                secondLines[id] = Label(card.transform,"",0,0,120);
                if (station || id < (int)Module.CrewPod) costs[id] = Label(card.transform,"",0,-69,196);
            }
            BuildHints(lander);
        }

        void BuildUpgrades()
        {
            const int x = 138;
            Tint(Rect(transform,"Lander upgrades",x,TableY,224,396),Ink);
            Tint(Rect(transform,"Upgrades header",x,246,224,44),Graphite);
            Caption(Text("Lander upgrades","Улучшения катера"),x,246,208,21,Ice);
            void Row(LanderUpgrade upgrade, string name)
            {
                int y = 198 - upgrades.Count*50;
                Tint(Rect(transform,"Divider",x,y+25,198,1),Edge);
                Caption(name,x,y+10,208,19,Color.white);
                upgrades.Add((upgrade,Caption("",x,y-11,208,16,Silver)));
            }
            Row(LanderUpgrade.Speed,Text("Speed","Скорость"));
            Row(LanderUpgrade.Cargo,Text("Cargo capacity","Вместимость трюма"));
            Row(LanderUpgrade.Shot,Text("Fire rate","Скорострельность"));
            Row(LanderUpgrade.Biological,Text("Biological shield","Биозащита"));
            Row(LanderUpgrade.Earthquake,Text("Earthquake shield","Сейсмозащита"));
            Row(LanderUpgrade.Lightning,Text("Lightning shield","Защита от молний"));
            Row(LanderUpgrade.Lava,Text("Lava shield","Защита от лавы"));
        }

        RawImage Picture(Transform parent,int id,int x,int y,int size)
        {
            var image = Rect(parent,"Equipment",x,y,size,size).gameObject.AddComponent<RawImage>();
            image.texture = catalogue;
            image.uvRect = OutfitArt.Tile(id);
            image.raycastTarget = false;
            return image;
        }

        // The button centres follow the FBX sockets rather than a second
        // numbered control panel. Both halves of a nozzle pair are clickable.
        void Mounts(Rack row,int count)
        {
            var model = FlagshipModel.Templates;
            for (int i=0; i<count; ++i)
            {
                var node = model.Find(row.ToString().ToLowerInvariant()+i);
                int x = Mathf.RoundToInt(Length*node.localPosition.y);
                for (int side=0; side<(row == Rack.Module ? 1 : 2); ++side)
                {
                    int index = i;
                    bool locked = row == Rack.Module && i < Ship.FixedModuleCount;
                    Button button = null;
                    button = Command($"Mount {row} {i} {side}","",x,0,
                        row == Rack.Module ? 31 : 34,row == Rack.Module ? 98 : 42,() => {
                            rack = row;
                            slot = index;
                            selected = button;
                            if (station) station.Notice("");
                            Refresh();
                        },18);
                    button.transform.SetParent(Row(row,side),false);
                    button.interactable = !locked;
                    if (locked)
                    {
                        // Keep the row indices stable for the fitting markers,
                        // but let the captain see and drag the entire refit.
                        button.GetComponent<Image>().enabled = false;
                        continue;
                    }
                    if (!selected) { selected = button; slot = index; }
                    button.GetComponent<Image>().color = Color.white;
                    var palette = button.colors;
                    palette.normalColor = Color.clear;
                    palette.highlightedColor = palette.selectedColor = new Color(1,.7f,.25f,.25f);
                    palette.pressedColor = new Color(1,.7f,.25f,.6f);
                    button.colors = palette;
                }
            }
        }

        RectTransform Row(Rack row,int side) => rows[row == Rack.Module ? 0 : (int)row*2-1+side];

        void Tilt(float delta)
        {
            // Keep the two rails clear of the spine while tilting through top view.
            bank = Mathf.Clamp(bank + delta,-MaxBank,MaxBank);
            Pose();
        }

        void RebuildShip()
        {
            if (flagship)
            {
                flagship.gameObject.SetActive(false);
                Destroy(flagship.gameObject);
            }
            flagship = FlagshipModel.Create(preview.Pivot,Ship).transform;
            Pose();
        }

        void Pose()
        {
            // Rotate about the sleds' centre line. The 3D pivot and the
            // interactive overlay use identical orthographic projections.
            float sin = Mathf.Sin(bank*Mathf.Deg2Rad), cos = Mathf.Cos(bank*Mathf.Deg2Rad);
            float height = .3f*cos + .018f*Mathf.Abs(sin);
            float length = Mathf.Min(TableWidth-20,188/height);
            preview.Pivot.localScale = Vector3.one * (length/4);
            flagship.localPosition = Vector3.up * (railDepth*sin);
            flagship.localRotation = Quaternion.AngleAxis(-90,Vector3.forward) * Quaternion.AngleAxis(bank,Vector3.up);
            sockets.localScale = Vector3.one * (length/Length);
            rows[0].anchoredPosition = Vector2.up * ((railDepth-spineDepth)*sin*Length);
            for (int side=0; side<2; ++side)
            {
                Vector2 offset = Vector2.up * ((side == 0 ? 1 : -1)*cos*Length);
                Row(Rack.Drive,side).anchoredPosition = offset*.278f;
                Row(Rack.Jet,side).anchoredPosition = offset*.191f;
            }
            PositionMarkers();
            reset.gameObject.SetActive(bank != InitialBank);
            preview.Render();
        }

        void PositionMarkers()
        {
            var button = (RectTransform)selected.transform;
            markers[1].gameObject.SetActive(rack != Rack.Module);
            for (int side=0; side<markers.Length; ++side)
            {
                markers[side].sizeDelta = button.sizeDelta;
                markers[side].anchoredPosition = button.anchoredPosition + Row(rack,side).anchoredPosition;
            }
        }

        void Installation(bool added)
        {
            // Attach to the fitted socket, so selecting a different one
            // before the sparks die out never moves the burst.
            for (int side=0; side<(rack == Rack.Module ? 1 : 2); ++side)
            {
                var mount = (RectTransform)Row(rack,side).GetChild(slot);
                var burst = mount.GetComponentInChildren<OutfitSparks>();
                if (burst) Destroy(burst.gameObject);
                if (!added) continue;
                var flash = Rect(mount,"Welding sparks",0,0,mount.rect.width,mount.rect.height);
                flash.gameObject.AddComponent<OutfitSparks>().raycastTarget = false;
            }
            if (added)
            {
                if (station) station.Weld();
                else menu.sounds.PlayOneShot(spark,.72f);
            }
        }

        void LateUpdate()
        {
            // Settings can change while paused. Wait for navigation to resume
            // before hiding cards or returning focus to the selected socket.
            if (station && !PauseMenu.Paused && free != TitleSettings.DeveloperMode)
            {
                Refresh();
                catalogue.Release();
                selected.Select();
            }
            // Recover lost render targets after a resolution or focus change.
            if (installed.texture == tankPreview && !tankPreview.IsCreated())
                OutfitArt.DrawTank(tankPreview,Ship,slot);
            if (!catalogue.IsCreated()) OutfitArt.DrawParts(catalogue,Ship.EffectiveUpgrades,Bomb);
        }

        internal void Refresh()
        {
            free = !station || TitleSettings.DeveloperMode;
            PositionMarkers();
            var fittedUpgrades = Ship.EffectiveUpgrades;
            foreach (var (upgrade,state) in upgrades)
            {
                bool unlocked = (fittedUpgrades & upgrade) != 0;
                state.Text = unlocked ? Text("Unlocked","Открыто") : Text("Locked","Закрыто");
                state.color = unlocked ? Green : Silver;
            }
            equipment.Text = station ? Text($"Crew  {Ship.Crew}/{Ship.CrewCapacity}     Cargo  {Ship.Minerals}/{Ship.Capacity}",
                $"Экипаж  {Ship.Crew}/{Ship.CrewCapacity}     Груз  {Ship.Minerals}/{Ship.Capacity}") :
                Text($"Cargo  {Ship.Capacity}",$"Трюм  {Ship.Capacity}");
            stats.Text = Text($"Speed  {Ship.MaxVelocity}     Turn  {Ship.TurningRate}     Energy / 10 s  {Ship.CombatEnergy:0.0}",
                $"Скорость  {Ship.MaxVelocity}     Поворот  {Ship.TurningRate}     Энергия за 10 с  {Ship.CombatEnergy:0.0}");
            string volley = station ? Text("Shot cost","Залп") : Text("Shot energy","Энергия залпа");
            int shot = station || Ship.HasGuns ? Ship.WeaponCost : 0;
            weapons.Text = $"{volley}  {shot}" + Text($"     Tracking  {Ship.Trackers}     Defense  {Ship.Defense}",
                $"     Наведение  {Ship.Trackers}     Защита  {Ship.Defense}");
            socket.Text = rack switch {
                Rack.Drive => Text("OUTER DRIVE PAIR","ПАРА ВНЕШНИХ ДВИГАТЕЛЕЙ"),
                Rack.Jet => Text("INNER STEERING PAIR","ПАРА МАНЕВРОВЫХ ДВИГАТЕЛЕЙ"),
                _ => slot switch {
                    0 => Text("AFT MOUNT","КОРМОВОЕ ГНЕЗДО"),
                    13 => Text("BROADSIDE MOUNT","БОРТОВОЕ ГНЕЗДО"),
                    14 => Text("FORWARD SPREAD MOUNT","ВЕЕРНЫЙ ЗАЛП"),
                    15 => Text("FORWARD MOUNT","НОСОВОЕ ГНЕЗДО"),
                    _ => Text("UTILITY MOUNT","ГНЕЗДО ОБОРУДОВАНИЯ")
                }
            };
            int old = Installed;
            installed.enabled = old != 0;
            bool tank = Tank(old) > 0;
            installed.texture = tank ? tankPreview : catalogue;
            installed.uvRect = tank ? new Rect(0,0,1,1) : OutfitArt.Tile(old);
            fitted.Text = Part(old);
            if (tank)
            {
                int amount = Ship.FuelInTank(slot);
                if (tankType != old || amount != tankAmount || !tankPreview.IsCreated())
                {
                    OutfitArt.DrawTank(tankPreview,Ship,slot);
                    tankType = old;
                    tankAmount = amount;
                }
                if (station) fitted.Text += $"   {amount/100}/{Tank(old)/100}";
            }
            fitted.rectTransform.anchoredPosition = old == 0 ? new Vector2(Right,177) : new Vector2(Right+49,201);
            remove.gameObject.SetActive(old != 0);
            remove.GetComponent<MenuButton>().caption.Text = Price(old) == 0 ? Text("Remove","Снять") :
                Text("Sell","Продать") + $"   +{Price(old)} {RU}";
            string reason = RemovalLimit(0);
            remove.interactable = old != 0 && reason == "";
            limit.color = reason != "" ? Red : Silver;
            limit.Text = reason != "" ? reason :
                rack != Rack.Module ? Text("Installed in pairs","Устанавливаются парами") :
                old != 0 && Price(old) > 0 ? Text("Trade-in included in prices below","Цены внизу учитывают обмен") :
                Weapon(slot) ? Text("Weapons or utility modules","Оружие или оборудование") :
                Text("Utility modules only","Только оборудование");
            if (!station && tank)
                limit.Text = (reason != "" ? reason : Text("In tank","В баке")) + $"   {tankAmount/100}/{Tank(old)/100}";
            RefreshCards();
            RefreshHints(old);

            fuel.Text = Text("Fuel","Топливо") + $"   {Ship.Fuel/100} / {Ship.FuelCapacity/100}" +
                (station ? "     " + DisplayCost(FuelPrice) : "");
            sellFuel.interactable = Ship.Fuel >= 100;
            buyFuel.interactable = fill.interactable = FuelAvailable > 0;
            landers.Text = Bomb ? Text("Utwig Bomb installed","Бомба утвигов установлена") :
                Text("Landers","Посадочные модули") + $"   {Ship.Landers} / 10" +
                (station ? "     " + DisplayCost(Price(0)) : "");
            addLander.GetComponent<MenuButton>().caption.Text = free ? Text("Add","Добавить") : Text("Buy lander","Купить");
            sellLander.GetComponent<MenuButton>().caption.Text = free ? Text("Remove","Убрать") : Text("Sell lander","Продать");
            addLander.interactable = !Bomb && Available(0) && Ship.Landers < 10 && CanPay(Price(0));
            sellLander.interactable = !Bomb && Available(0) && Ship.Landers > 0;
            if (!station) RefreshCrew();
        }

        static void Place(RectTransform rect,int x,int y,int width,int height)
        {
            rect.anchoredPosition = new Vector2(x,y);
            rect.sizeDelta = new Vector2(width,height);
        }

        void RefreshCards()
        {
            choices.Clear();
            for (int id=1; id<items.Length; ++id)
            {
                bool show = Compatible(id);
                items[id].gameObject.SetActive(show);
                if (show) choices.Add(id);
            }
            if (choices.Count == 0)
            {
                limit.Text = Text("No compatible parts available","Нет подходящих модулей");
                return;
            }

            // Once the Melnorme unlock more designs, use two rows so all
            // compatible parts stay visible, including the most expensive.
            bool compact = choices.Count > 6;
            int columns = compact ? (choices.Count+1)/2 : choices.Count;
            int pitch = Mathf.Min(306,1392/columns);
            for (int i=0; i<choices.Count; ++i)
            {
                int id = choices[i];
                var button = items[id];
                bool current = id == Installed;
                if (Tank(id) > 0)
                {
                    pictures[id].texture = current ? installed.texture : catalogue;
                    pictures[id].uvRect = current ? installed.uvRect : OutfitArt.Tile(id);
                }
                int cost = Cost(id);
                bool legal = RemovalLimit(id) == "";
                button.interactable = !current && legal && CanPay(cost);
                var title = names[id];
                title.color = secondLines[id].color = current ? Green : button.interactable ? Color.white : Silver;
                if (!station && rack == Rack.Module)
                {
                    LayoutMeleeModule(id);
                    continue;
                }

                int x = (2*(i%columns) + 1 - columns) * pitch / 2;
                int y = compact ? -181 - (i/columns)*92 : -227;
                Place((RectTransform)button.transform,x,y,pitch-10,compact ? 82 : 174);
                var picture = pictures[id].rectTransform;
                int width = pitch - (compact ? 118 : 40);
                string name = Part(id);
                int split = compact && SetupText.Wrap(name,width,19).Count > 1 ? name.IndexOf(' ') : -1;
                title.Text = split < 0 ? name : name[..split];
                secondLines[id].Text = split < 0 ? "" : name[(split+1)..];
                if (compact)
                {
                    Place(picture,63-pitch/2,-4,68,68);
                    Place(title.rectTransform,46,split < 0 ? 14 : 23,width,19);
                    Place(secondLines[id].rectTransform,46,3,width,19);
                    Place(costs[id].rectTransform,46,-23,width,18);
                }
                else
                {
                    Place(picture,0,31,108,108);
                    Place(title.rectTransform,0,-39,width,22);
                    Place(costs[id].rectTransform,0,-67,width,20);
                }

                costs[id].Text = current ? Text("Installed","Установлено") : !legal ? Text("In use","Занято") :
                    station ? DisplayCost(cost) : "";
                costs[id].color = current || (legal && cost < 0) ? Green : button.interactable ? Ice : Red;
            }
        }

        // Selling and installing can be a single transaction. Validate the
        // final capacity so a full tank can be upgraded without dumping fuel.
        int Cost(int next) => (next == 0 ? 0 : Price(next)) - (Installed == 0 ? 0 : Price(Installed));
        static int Tank(int id) => Supplies.TankCapacity((Module)id);

        string RemovalLimit(int next) => (Module)Installed switch {
            Module.CrewPod when Ship.Crew > Ship.CrewCapacity - 50 => Text("Crew still aboard","В отсеке есть экипаж"),
            Module.StorageBay when Ship.Minerals > Ship.Capacity - 500 => Text("Cargo still aboard","В отсеке есть груз"),
            Module.FuelTank or Module.HighEfficiencyFuel when Ship.Fuel > Ship.FuelCapacity - Tank(Installed) + Tank(next)
                => Text("Tank still needed","Бак ещё нужен"),
            _ => ""
        };

        void Change(int id)
        {
            int old = Installed;
            if (id == old || (id != 0 && !Compatible(id)) || RemovalLimit(id) != "") return;
            int cost = Cost(id);
            if (!CanPay(cost)) return;
            switch (rack)
            {
                case Rack.Drive: Ship.DriveSlots[slot] = id != 0; break;
                case Rack.Jet: Ship.JetSlots[slot] = id != 0; break;
                default: Ship.ModuleSlots[slot] = (Module)id; break;
            }
            if (!free) Ship.ResourceUnits -= cost;
            RebuildShip();
            Installation(id != 0);
            string action = id != 0 ? Text(" installed"," установлено") :
                cost == 0 ? Text(" removed"," снято") : Text(" sold"," продано");
            RefreshAfterChange(Part(id == 0 ? old : id) + action);
            selected.Select();
        }

        int FuelAvailable
        {
            get
            {
                int room = (Ship.FuelCapacity - Ship.Fuel)/100;
                return free ? room : Math.Min(room, Ship.ResourceUnits/FuelPrice);
            }
        }

        void Fuel(int units)
        {
            if (units == 0 || units > FuelAvailable || Ship.Fuel + units*100 < 0) return;
            if (!free) Ship.ResourceUnits -= units * FuelPrice;
            Ship.Fuel += units * 100;
            FlagshipModel.RefreshFuel(flagship,Ship);
            preview.Render();
            RefreshAfterChange();
        }

        void Lander(int delta)
        {
            if (Bomb || !Available(0) || Ship.Landers + delta is < 0 or > 10 || !CanPay(delta*Price(0))) return;
            if (!free) Ship.ResourceUnits -= delta*Price(0);
            Ship.Landers += delta;
            RefreshAfterChange();
        }

        void OnDestroy()
        {
            if (tankPreview) Destroy(tankPreview);
            if (catalogue) Destroy(catalogue);
        }
    }
}
