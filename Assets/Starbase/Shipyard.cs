using System;
using System.Collections.Generic;
using UQM.Campaign;
using UQM.Melee;
using UQM.PlanetSurface;
using UQM.SolarSystem;
using UQM.Title;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static UQM.Title.GameLanguage;

namespace UQM.Starbase
{
    public sealed class Shipyard : StationPanel, IScrollHandler
    {
        const int Panel = -522, Hangar = 174;
        const int PageSize = 4, RowHeight = 62, RowInset = 3;
        static readonly Color Green = new Color32(121,239,176,255);
        static readonly Color Red = new Color32(255,135,106,255);
        protected override string Service => Text("Shipyard","Верфь");
        protected override string Hint => Text("Click a door to build or a ship to manage its crew.",
            "Выберите док для постройки или корабль для управления экипажем.");
        readonly Escort[] bays = new Escort[12];
        readonly Button[] buttons = new Button[12];
        readonly SetupText[] levels = new SetupText[12];
        readonly RawImage[] hulls = new RawImage[12];
        readonly ShipyardDoors[] doors = new ShipyardDoors[12];
        readonly Dictionary<int,RenderTexture> models = new();
        readonly List<int> designs = new();
        readonly List<(Button button, RawImage icon, SetupText name, SetupText cost)> choices = new();
        readonly RawImage[] samples = new RawImage[PageSize];
        SetupText flagshipCrew, title, nameplate, complement, price, hint, hangar, heading, summary;
        Button flagshipButton, build, hire, dismiss, fill, empty, scrap, previous, next;
        RawImage portrait;
        RectTransform highlight, power, inventory, catalogue, header, rows, viewport;
        ScrollWindow fighterList;
        bool free;
        int bay = -1, design, firstRow, lastRow;
        int Rows => Mathf.Min(PageSize, designs.Count);
        int ListTop => -196 + Rows*RowHeight;
        Escort Selected => bay < 0 ? null : bays[bay];
        CampaignState Story => Profile.Story;
        static string RU => Text("RU","РЕ");

        protected override void Build()
        {
            // Reserve saved berths before seating new arrivals or legacy escorts.
            foreach (var ship in Ship.Fleet)
                if (ship.Bay >= 1 && ship.Bay <= bays.Length && bays[ship.Bay-1] == null)
                    bays[ship.Bay-1] = ship;
                else ship.Bay = 0;
            foreach (var ship in Ship.Fleet)
                if (ship.Bay == 0)
                {
                    ship.Bay = Array.IndexOf(bays,null)+1;
                    bays[ship.Bay-1] = ship;
                }

            highlight = Rect(transform,"Selected berth",0,0,0,0);
            Tint(highlight, Amber);
            flagshipButton = Command("Flagship crew","",Hangar,214,1010,182,() => SelectBay(-1));
            // A side elevation of the actual fitted flagship, as in DrawBluePrint.
            var plan = Picture("Flagship plan",-58,214,432,172);
            plan.texture = Model(-2);
            plan.color = new Color(.49f,.82f,1);
            Caption(Text("FLAGSHIP","ФЛАГМАН"),410,264,404,20,Ice,true);
            Caption(Ship.ShipName,410,218,404,33,Color.white,true);
            flagshipCrew = Caption("",410,167,404,23,Green,true);
            Caption(Text("ESCORT HANGAR","АНГАР ЭСКОРТА"),-175,92,312,22,Ice,true);
            hangar = Caption("",631,92,96,22,Silver);
            Tint(Rect(transform,"Power conduit",Hangar,-115,1004,4),Edge);
            power = Rect(transform,"Power pulse",Hangar,-115,32,4);
            Tint(power,Ice);
            for (int i=0; i<bays.Length; ++i)
            {
                int index = i, x = X(i), y = Y(i);
                buttons[i] = Command($"Bay {i+1:00}","",x,y,152,166,() => SelectBay(index));
                Caption($"{i+1:00}", x,y+65,70,18,Silver);
                hulls[i] = Picture("Docked ship",x,y,98,98);
                doors[i] = Rect(transform,"Hangar",x,y,96,96).gameObject.AddComponent<ShipyardDoors>();
                doors[i].raycastTarget = false;
                levels[i] = Caption("",x,y-65,114,19,Green);
            }

            MenuFrame.Mount(Rect(transform,"Yard control",Panel,0,344,642),slim:true);
            title = Caption("",Panel,284,300,22,Ice);
            portrait = Picture("Vessel",Panel,172,166,166);
            nameplate = Caption("",Panel,64,300,26,Color.white);
            complement = Caption("",Panel,29,300,21,Green);
            price = Caption("",Panel,-2,300,20,Silver);
            hire = Command("Hire crew",Text("Hire +1","Нанять +1"),Panel-77,-50,146,46,() => Crew(1),20);
            dismiss = Command("Dismiss crew",Text("Release -1","Снять -1"),Panel+77,-50,146,46,() => Crew(-1),20);
            fill = Command("Fill crew",Text("Fill","Заполнить"),Panel-77,-104,146,46,() => Crew(Capacity),20);
            empty = Command("Release crew",Text("Release all","Снять всех"),Panel+77,-104,146,46,() => Crew(-Count),20);
            scrap = Command("Scrap escort",Text("Scrap ship","Разобрать корабль"),Panel,-158,300,46,Scrap,21);
            build = Command("Build escort",Text("Build ship","Построить корабль"),Panel,-236,300,52,BuildEscort,22);
            hint = Caption("",Panel,-204,306,19,Amber);
            BuildCatalogue();
            RefreshDesigns();
        }

        static int X(int i) => Hangar + (2*(i%6)-5)*84 + (i%6 < 3 ? -6 : 6);
        static int Y(int i) => i < 6 ? -16 : -214;
        void LateUpdate()
        {
            if (!PauseMenu.Paused && free != TitleSettings.DeveloperMode)
            {
                RefreshDesigns();
                Refresh();
                (bay < 0 ? flagshipButton : buttons[bay]).Select();
            }
            power.anchoredPosition = new Vector2(Hangar + Mathf.PingPong(Time.time*250,972)-486,-115);
            if (!catalogue.gameObject.activeSelf) return;
            if (rows.sizeDelta.y < Rows*RowHeight)
                rows.sizeDelta = new Vector2(300, Mathf.Min(Rows*RowHeight,
                    rows.sizeDelta.y + GameplayTime.Delta * Rows*RowHeight * 6));
            int page = MenuBindings.Page;
            if (!Busy && page != 0) ScrollDesigns(page*PageSize);
            if (fighterList.Tick()) ShowRows();
        }

        void SelectBay(int index)
        {
            bay = index;
            Notice("");
            Refresh();
        }

        void BuildCatalogue()
        {
            // The strip shows the available hulls even while managing crew.
            // Choosing a closed door expands it into a priced list for that bay.
            inventory = Rect(transform,"Available fighters",Panel,-266,300,82);
            Tint(Rect(inventory,"Divider",0,41,300,2),Edge);
            summary = Label(inventory,"",-91,0,118,true);
            summary.rectTransform.sizeDelta = new Vector2(118,20);
            summary.color = Ice;
            for (int i=0; i<PageSize; ++i)
                samples[i] = Picture("Available fighter",0,0,40,40,inventory);

            catalogue = Rect(transform,"Fighter catalogue",0,0,0,0);
            catalogue.gameObject.SetActive(false);
            header = Rect(catalogue,"Page controls",Panel,0,300,42);
            Tint(header,Color.clear).raycastTarget = true;
            Tint(Rect(header,"Divider",0,21,300,2),Edge);
            heading = Label(header,"",0,0,200);
            heading.rectTransform.sizeDelta = new Vector2(200,19);
            heading.color = Ice;
            previous = Command("Previous fighters","<",-128,0,44,34,() => ScrollDesigns(-PageSize),21);
            next = Command("Next fighters",">",128,0,44,34,() => ScrollDesigns(PageSize),21);
            previous.transform.SetParent(header,false);
            next.transform.SetParent(header,false);

            // Clip from the bottom so the rows unfold without scaling the art.
            rows = Rect(catalogue,"Fighter choices",Panel,-196,300,0);
            rows.pivot = new Vector2(.5f,0);
            rows.gameObject.AddComponent<RectMask2D>();
            viewport = Rect(rows,"Fighter viewport",0,0,300,0);
            viewport.anchorMin = viewport.anchorMax = viewport.pivot = new Vector2(.5f,0);
            fighterList = ScrollWindow.Create(viewport,"Fighter list",DragDesigns);
        }

        void AddChoice(int index)
        {
            var button = Command("Fighter","",0,0,300,RowHeight-2*RowInset,() => Choose(index));
            var rect = (RectTransform)button.transform;
            rect.SetParent(fighterList.Content,false);
            rect.anchorMin = rect.anchorMax = new Vector2(.5f,1);
            rect.anchoredPosition = Vector2.down * (index*RowHeight + RowHeight/2);
            var icon = Picture("Hull",-99,0,48,48,rect);
            var name = Label(rect,"",27,11,192,true);
            name.rectTransform.sizeDelta = new Vector2(192,19);
            var cost = Label(rect,"",27,-12,192,true);
            cost.rectTransform.sizeDelta = new Vector2(192,17);
            button.gameObject.SetActive(false);
            choices.Add((button,icon,name,cost));
        }

        public void OnScroll(PointerEventData e)
        {
            if (Busy || !catalogue.gameObject.activeSelf || e.scrollDelta.y == 0) return;
            if (RectTransformUtility.RectangleContainsScreenPoint(rows,e.position,e.enterEventCamera) ||
                RectTransformUtility.RectangleContainsScreenPoint(header,e.position,e.enterEventCamera))
                ScrollDesigns(e.scrollDelta.y > 0 ? -1 : 1);
        }

        void ScrollDesigns(int step) => fighterList.ScrollTo(fighterList.Target + step*RowHeight);

        void DragDesigns(int top, bool released)
        {
            if (Busy) return;
            fighterList.DragRows(top,released,RowHeight);
            ShowRows();
        }

        void RefreshDesigns()
        {
            int selected = designs.Count == 0 ? -1 : designs[design];
            designs.Clear();
            free = TitleSettings.DeveloperMode;
            // Some playable hulls have no surviving fleet in the campaign.
            // Use the complete melee roster without changing any alliances.
            if (free)
            {
                for (int i=0; i<Fleet.Stats.Length; ++i) designs.Add(i);
            }
            else
            {
                // shipyard.c lists allied designs in campaign race order.
                foreach (var fleet in AlienRegion.All)
                    if (Story.Allied(fleet.Race) && !designs.Contains((int)fleet.Hull)) designs.Add((int)fleet.Hull);
            }

            design = Mathf.Max(0,designs.IndexOf(selected));
            summary.Text = Text("Fighters","Корабли") + $"  {designs.Count}";
            header.anchoredPosition = new Vector2(Panel,ListTop+21);
            previous.gameObject.SetActive(designs.Count > Rows);
            next.gameObject.SetActive(designs.Count > Rows);
            rows.sizeDelta = viewport.sizeDelta = new Vector2(300,Rows*RowHeight);
            fighterList.Layout(designs.Count*RowHeight,design*RowHeight);
            while (choices.Count < designs.Count) AddChoice(choices.Count);
            for (int i=0; i<PageSize; ++i)
            {
                samples[i].gameObject.SetActive(i < Rows);
                if (i >= Rows) continue;
                samples[i].rectTransform.anchoredPosition = Vector2.right * (130-(Rows-1-i)*44);
                samples[i].texture = Model(designs[i]);
            }
        }

        void Choose(int index)
        {
            design = index;
            Notice("");
            Refresh();
        }

        void ShowCatalogue(bool show)
        {
            bool opening = !catalogue.gameObject.activeSelf;
            inventory.gameObject.SetActive(!show);
            catalogue.gameObject.SetActive(show);
            if (!show) rows.sizeDelta = new Vector2(300,0);
            int nameY = show ? ListTop + (Rows > 2 ? 94 : 120) : 64;
            int size = show ? Mathf.Min(224,250-nameY) : 180;
            portrait.rectTransform.sizeDelta = new Vector2(size,size);
            portrait.rectTransform.anchoredPosition = new Vector2(Panel,show ? 266-size/2 : 172);
            nameplate.rectTransform.anchoredPosition = new Vector2(Panel,nameY);
            complement.rectTransform.anchoredPosition = new Vector2(Panel,nameY-33);
            hint.rectTransform.anchoredPosition = new Vector2(Panel,show ? -286 : -204);
            if (!show) return;

            // Keep a chosen hull in view when returning from crew management
            // or clicking a partially visible row during a scroll.
            int top = Mathf.Clamp(fighterList.Target,(design+1-Rows)*RowHeight,design*RowHeight);
            fighterList.ScrollTo(top,opening);
            ShowRows(true);
        }

        void ShowRows(bool refresh = false)
        {
            int first = Mathf.FloorToInt((fighterList.Position+RowInset)/RowHeight);
            int last = Mathf.CeilToInt((fighterList.Position-RowInset)/RowHeight) + Rows;
            if (!refresh && first == firstRow && last == lastRow) return;
            firstRow = first;
            lastRow = last;
            heading.Text = Text("FIGHTERS","КОРАБЛИ") +
                (fighterList.Limit > 0 ? $"   {first+1}–{first+Rows} / {designs.Count}" : "");
            // Keep keyboard focus in the list when its button scrolls away
            // or a page control becomes disabled. Only a click or submit picks a hull.
            var focus = EventSystem.current.currentSelectedGameObject;
            previous.interactable = last > Rows;
            next.interactable = first+Rows < designs.Count;
            int refocus = (focus == previous.gameObject && !previous.interactable) ||
                (focus == next.gameObject && !next.interactable) ? first : -1;
            for (int i=0; i<choices.Count; ++i)
            {
                var row = choices[i];
                bool visible = i >= first && i < last;
                if (!refresh && visible == row.button.gameObject.activeSelf) continue;
                row.button.gameObject.SetActive(visible);
                if (!visible)
                {
                    if (focus == row.button.gameObject) refocus = Mathf.Clamp(i,first,last-1);
                    continue;
                }
                int type = designs[i];
                var stats = Fleet.Stats[type];
                row.button.name = "Choose " + stats.Key;
                row.icon.texture = Model(type);
                row.name.Text = ShipLabels.Name(stats);
                row.name.color = design == i ? Amber : Color.white;
                int cost = HullCost(type);
                row.cost.Text = free ? Text("Free","Бесплатно") : $"{cost} {RU}";
                row.cost.color = Ship.ResourceUnits >= cost ? Ice : Red;
            }
            if (refocus >= 0) choices[refocus].button.Select();
        }

        protected override void Refresh()
        {
            bool flagship = bay < 0;
            highlight.anchoredPosition = flagship ? new Vector2(Hangar,214) : new Vector2(X(bay),Y(bay));
            highlight.sizeDelta = flagship ? new Vector2(1016,188) : new Vector2(158,172);
            flagshipCrew.Text = Text("Crew   ","Экипаж   ") + $"{Ship.Crew} / {Ship.CrewCapacity}";
            hangar.Text = $"{Ship.Fleet.Length} / 12";
            for (int i=0; i<bays.Length; ++i)
            {
                var ship = bays[i];
                doors[i].Open = hulls[i].enabled = ship != null;
                if (ship != null) hulls[i].texture = Model(ship.Type);
                levels[i].Text = ship == null ? Text("Build","Построить") : $"{ship.Crew}/{ship.Stats.Crew}";
                levels[i].color = ship == null ? Ice : Green;
            }

            bool order = !flagship && Selected == null;
            ShowCatalogue(order && designs.Count > 0);
            build.gameObject.SetActive(order && designs.Count > 0);
            hire.gameObject.SetActive(!order);
            fill.gameObject.SetActive(!order);
            dismiss.gameObject.SetActive(!order);
            empty.gameObject.SetActive(!order);
            scrap.gameObject.SetActive(!order && !flagship);
            price.enabled = !order;
            portrait.enabled = !order || designs.Count > 0;
            title.Text = flagship ? Text("FLAGSHIP","ФЛАГМАН") : Text($"BAY {bay+1:00}",$"ДОК {bay+1:00}");
            hint.Text = "";
            if (order)
            {
                if (designs.Count == 0)
                {
                    nameplate.Text = Text("No allied ships","Нет союзных кораблей");
                    price.Text = complement.Text = "";
                    return;
                }
                int type = designs[design];
                var stats = Fleet.Stats[type];
                portrait.texture = Model(type);
                nameplate.Text = ShipLabels.Name(stats);
                int cost = HullCost(type);
                complement.Text = Text($"Crew   1 / {stats.Crew}",$"Экипаж   1 / {stats.Crew}") +
                    (!free && fighterList.Limit > 0 ? $"    {cost} {RU}" : "");
                build.interactable = Ship.ResourceUnits >= cost;
                hint.Text = free ? Text("Free with one pilot","Бесплатно, с пилотом") :
                    build.interactable ? Text("Pilot included","Пилот входит в стоимость") :
                    Text($"Need {cost-Ship.ResourceUnits} more RU",$"Не хватает {cost-Ship.ResourceUnits} РЕ");
                return;
            }

            portrait.texture = Model(Selected?.Type ?? -1);
            nameplate.Text = flagship ? Ship.ShipName : ShipLabels.Name(Selected.Stats);
            if (Selected?.Fwiffo == true) title.Text += Text("   FWIFFO","   ФВИФФО");
            complement.Text = Text("Crew   ","Экипаж   ") + $"{Count} / {Capacity}";
            price.Text = free ? Text("Free crew","Бесплатный наём") :
                Text($"Hire   {HireCost} RU", $"Наём   {HireCost} РЕ");
            hire.interactable = fill.interactable = Count < Capacity && Ship.ResourceUnits >= HireCost;
            dismiss.interactable = empty.interactable = Count > Minimum;
            empty.GetComponent<MenuButton>().caption.Text = flagship ?
                Text("Release all","Снять всех") : Text("Pilot only","До пилота");
            scrap.interactable = !flagship && Count <= 1;
            if (!flagship)
                hint.Text = Count > 1 ? Text("Release crew to scrap ship","Снимите экипаж для разборки") :
                    Text($"Scrap value   {ScrapValue} RU", $"За разборку   {ScrapValue} РЕ");
            else if (Count == Capacity) hint.Text = Text("No free berths","Свободных мест нет");
            else if (Ship.ResourceUnits < HireCost) hint.Text = Text("Not enough RU","Не хватает РЕ");
        }

        int Count => Selected?.Crew ?? Ship.Crew;
        int Minimum => bay < 0 ? 0 : 1;
        // The Syreen's 42 places include captured crew. The yard only hires
        // up to the template complement (12), as in DoModifyShips.
        int Capacity => Selected?.Stats.Crew ?? Ship.CrewCapacity;
        int HullCost(int type) => free ? 0 : Fleet.CostRU((Hull)type);
        int HireCost => free ? 0 : Selected?.Crew == 0 ? HullCost(Selected.Type) : Story.crewCost;
        int ScrapValue => Selected.Crew > 0 ? HullCost(Selected.Type) : 0;

        void BuildEscort()
        {
            if (bay < 0 || Selected != null || designs.Count == 0) return;
            int type = designs[design];
            int cost = HullCost(type);
            if (Ship.ResourceUnits < cost) return;
            Ship.ResourceUnits -= cost;
            // shipyard.c clones ships with a pilot included in the hull
            // price. Only dismissing that pilot calls CrewTransaction.
            bays[bay] = new Escort { Type = type, Crew = 1, Bay = bay+1 };
            Ship.Fleet = Array.FindAll(bays, e => e != null);
            RefreshAfterChange();
            buttons[bay].Select();
        }

        void Scrap()
        {
            if (Selected == null || Count > 1) return;
            Ship.ResourceUnits += ScrapValue;
            if (Count == 1) TrackHires(-1);
            bays[bay] = null;
            bay = -1;
            Ship.Fleet = Array.FindAll(bays, e => e != null);
            RefreshAfterChange();
            flagshipButton.Select();
        }

        int Purchased => Story["CREW_PURCHASED0"] | Story["CREW_PURCHASED1"] << 8;
        const int Threshold = 1000; // sis.h CREW_EXPENSE_THRESHOLD

        void Crew(int amount)
        {
            int delta = Math.Sign(amount);
            int initial = Count;
            for (int i=0; i<Math.Abs(amount); ++i)
            {
                if (delta > 0 ? Count >= Capacity : Count <= Minimum) break;
                int cost = HireCost;
                if (!free && delta < 0 && Purchased == Threshold) cost -= 2;
                if (delta > 0 && Ship.ResourceUnits < cost) break;
                Ship.ResourceUnits -= cost*delta;
                if (Selected == null) Ship.Crew += delta;
                else Selected.Crew += delta;
                TrackHires(delta);
            }
            if (Count != initial) RefreshAfterChange();
        }

        // shipyard.c CrewTransaction. Crossing the threshold affects only
        // subsequent hires. The Shofixti return event resets and freezes it.
        void TrackHires(int delta)
        {
            if (free || Story.Allied(FleetId.Shofixti)) return;
            int before = Purchased, after = Mathf.Clamp(before+delta,0,32767);
            if ((before >= Threshold) != (after >= Threshold)) Story.crewCost += 2*delta;
            Story["CREW_PURCHASED0"] = after & 255;
            Story["CREW_PURCHASED1"] = after >> 8;
        }

        RawImage Picture(string name, int x, int y, int w, int h, Transform parent = null)
        {
            var image = Rect(parent ? parent : transform,name,x,y,w,h).gameObject.AddComponent<RawImage>();
            image.raycastTarget = false;
            return image;
        }

        static Bounds BoundsOf(Renderer[] parts)
        {
            var bounds = parts[0].bounds;
            foreach (var part in parts) bounds.Encapsulate(part.bounds);
            return bounds;
        }

        // The selected vessel, bay icons and catalogue share a fixed top view.
        RenderTexture Model(int type)
        {
            if (models.TryGetValue(type,out var texture) && texture.IsCreated()) return texture;
            bool plan = type == -2;
            if (!texture)
                texture = models[type] = new RenderTexture(plan ? 864 : 364,plan ? 344 : 364,24);
            FlagshipStatus.Render(texture, stage => {
                if (plan)
                {
                    var flagship = FlagshipModel.Create(stage.transform,Ship).transform;
                    flagship.localScale *= 414;
                    flagship.localPosition = Vector3.up * 11;
                    flagship.localRotation = Quaternion.AngleAxis(-90,Vector3.forward) *
                        Quaternion.AngleAxis(66,Vector3.up);
                    return;
                }
                var model = type == -1 ? FlagshipModel.Create(stage.transform,Ship) :
                    Models.Create(Fleet.Stats[type].Key,stage.transform);
                var bounds = BoundsOf(model.GetComponentsInChildren<Renderer>());
                float scale = 166 / Mathf.Max(bounds.size.x,bounds.size.y);
                model.transform.localScale *= scale;
                model.transform.localPosition -= (bounds.center-stage.transform.position)*scale;
            },plan ? 172 : 182,transparent:true);
            return texture;
        }

        protected override void OnDestroy()
        {
            foreach (var texture in models.Values) Destroy(texture);
            base.OnDestroy();
        }
    }
}
