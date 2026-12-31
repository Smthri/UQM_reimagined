using System;
using System.Collections.Generic;
using UQM.Campaign;
using UQM.SolarSystem;
using UQM.Title;
using UnityEngine;
using UnityEngine.UI;
using static UQM.Title.GameLanguage;

namespace UQM.Hyperspace
{
    public sealed class HyperspaceHud : FlightHud
    {
        const int Rows = 6;
        HyperspaceScene game;
        readonly int[] nearest = new int[Rows];
        readonly Button[] rows = new Button[Rows];
        readonly SetupText[] names = new SetupText[Rows], costs = new SetupText[Rows];
        readonly Image[] colors = new Image[Rows];
        readonly List<SetupText> labels = new();
        Button stop, spawner;
        bool quasi;
        RectTransform chart;
        float nextUpdate;
        int course, fuel;
        bool gate;

        public static HyperspaceHud Create(HyperspaceScene scene)
        {
            var hud = CreateCanvas<HyperspaceHud>();
            hud.game = scene;
            hud.quasi = scene.Flight.Quasi;
            hud.Build(scene.type, scene.Profile, () => scene.Profile.Save(), scene.Profile.SaveManual);
            return hud;
        }

        protected override void OpenMap() => ShowMap(game.Flight.Position, game.Flight.Course, game.Engage);

        internal void ShowLabels(bool show) => chart.gameObject.SetActive(show);

        protected override void BuildControls()
        {
            chart = Rect(transform, "Local stars", -Width / 2, 0, -Width, 0);
            chart.anchorMin = Vector2.zero;
            chart.anchorMax = Vector2.one;
            chart.SetAsFirstSibling();
            star.Text = quasi ? Text("QuasiSpace", "Квазипространство") : Text("HyperSpace", "Гиперпространство");
            if (quasi) star.color = StarChart.Green;
            Caption(rail, quasi ? Text("COURSES","МАРШРУТЫ") : Text("NEARBY", "БЛИЖАЙШИЕ"), -45, 2, 166, 16, Cyan, true);
            Caption(rail, quasi ? Text("DIST.","ДИСТ.") : Text("FUEL", "ТОПЛИВО"), 85, 2, 80, 16, Muted);
            for (int i = 0; i < Rows; ++i)
            {
                int index = i;
                var row = rows[i] = Choice(rail, "", 0, -25 - 32 * i, 258, () => game.Engage(nearest[index]), 29);
                colors[i] = Tint(Rect(row.transform, "Color", -125, 0, 7, 29), Cyan);
                names[i] = Caption(row.transform, "", -34, 0, 151, 19, Silver, true);
                costs[i] = Caption(row.transform, "", 79, 0, 63, 17, Muted);
            }
            if (!quasi)
            {
                spawner = MenuButton.Create(rail, "Open portal", 0, -185, 258, 30,
                    Text("Open portal   10 fuel","Открыть портал   10 топлива"), game.UseSpawner, 18);
            }
            Choice(rail, "Star map", 0, -224, 258, OpenMap, 39, "Карта звёзд", 22);
            stop = Choice(rail, "Stop", 0, -266, 258, game.Stop, 36, "Остановиться", 19);
        }

        static string Name(int id) => id switch {
            HyperFlight.Gate => StarCatalog.PortalName,
            _ when QuasiSpace.Contains(id) => QuasiSpace.Name(id),
            82 => Text("Sol", "Солнце"),
            _ => StarCatalog.Find(id).name
        };

        internal (string name, Color tint) FleetLabel(HyperEncounters.Group group)
        {
            bool known = group.Trader || group.Fleet.Known(game.Profile);
            string name = known ? group.Fleet.Name : Text("Unknown","Неизвестно");
            if (group.Ships > 1) name += " x" + group.Ships;
            return (name, known ? group.Fleet.Color : Amber);
        }

        internal void Refresh(IEnumerable<int> visible, Vector2 center, float dt)
        {
            RefreshStatus();
            Vector2 pos = game.Flight.Position;
            nextUpdate -= dt;
            if (nextUpdate <= 0 || course != game.Flight.Course || gate != game.PortalOpen ||
                fuel != game.Profile.Ship.Fuel)
            {
                if (nextUpdate <= 0) nextUpdate = .15f + nextUpdate % .15f;
                course = game.Flight.Course;
                fuel = game.Profile.Ship.Fuel;
                gate = game.PortalOpen;
                coordinates.Text = FormattableString.Invariant($"{pos.x / 10:0.0} : {pos.y / 10:0.0}");
                if (quasi) QuasiCourse();
                else HyperCourse(pos);
                Nearby(pos);
            }

            // Labels follow their stars without obscuring the cockpit or
            // overlapping one another in the dense groups near the core.
            float scale = chart.rect.height / (game.View.orthographicSize * 2);
            int used = 0;
            foreach (var group in game.Profile.Encounters.Groups)
            {
                if (group.Reform > 0) continue;
                Vector2 point = (group.Position - center) * scale;
                point.y += Mathf.Sign(point.y) * (24 * scale + 12);
                var label = FleetLabel(group);
                Place(point, label.name, label.tint);
            }
            foreach (int id in visible)
            {
                Vector2 point = (HyperFlight.Target(id) - center) * scale;
                float offset = HyperView.Size(id) * (id == course ? .85f : .5f) * scale + 17;
                point.y += point.y > 0 ? offset : -offset;
                Place(point,Name(id),id == course || id == QuasiSpace.Home ? Amber :
                    id == game.Flight.NaturalGate ? Cyan : Silver);
            }
            for (int i = used; i < labels.Count; ++i) labels[i].gameObject.SetActive(false);

            void Place(Vector2 point, string text, Color color)
            {
                if (Mathf.Abs(point.x) > chart.rect.width / 2 - 75 ||
                    Mathf.Abs(point.y) > chart.rect.height / 2 - 85 ||
                    (Mathf.Abs(point.x) < 90 && Mathf.Abs(point.y) < 62)) return;
                // A label should disappear as a whole when the menu covers it.
                if (ContactOpen)
                {
                    Vector2 offset = point + chart.rect.size / 2 - contact.anchoredPosition;
                    if (Mathf.Abs(offset.x) < contact.rect.width / 2 + 74 &&
                        Mathf.Abs(offset.y) < contact.rect.height / 2 + 11) return;
                }
                for (int i = 0; i < used; ++i)
                {
                    Vector2 gap = point - labels[i].rectTransform.anchoredPosition;
                    if (Mathf.Abs(gap.x) < 145 && Mathf.Abs(gap.y) < 21) return;
                }
                if (used == labels.Count)
                {
                    var title = Caption(chart, "", 0, 0, 144, 17, Silver);
                    title.gameObject.AddComponent<Shadow>().effectColor = Color.black;
                    labels.Add(title);
                }
                var label = labels[used++];
                label.gameObject.SetActive(true);
                label.rectTransform.anchoredPosition = point;
                if (label.Text != text) label.Text = text;
                label.color = color;
            }
        }

        void QuasiCourse()
        {
            classification.Text = Text("No fuel required", "Топливо не расходуется");
            bool automatic = course != HyperFlight.Manual;
            destination.Text = automatic ? Name(course) : Text("Manual flight", "Ручное управление");
            details.Text = !automatic ? Text("Select a portal or world", "Выберите портал или мир") :
                course == QuasiSpace.Home ? Text("Arilou homeworld", "Родной мир арилоу") : Text("Exit to HyperSpace", "Выход в гиперпространство");
            if (automatic && course != QuasiSpace.Home)
            {
                var exit = QuasiSpace.Exit(course);
                satellites.Text = FormattableString.Invariant($"{exit.x / 10:0.0} : {exit.y / 10:0.0}");
            }
            else satellites.Text = Text("M   Star map", "M   Карта звёзд");
        }

        void HyperCourse(Vector2 pos)
        {
            AlienRegion local = null;
            foreach (var region in AlienRegion.All)
            {
                if (!region.Known(game.Profile)) continue;
                float radius = region.Radius(game.Profile);
                if (radius < AlienRegion.Infinite && (pos - region.Center(game.Profile)).sqrMagnitude < radius * radius)
                    local = region;
            }
            classification.Text = local?.Name ?? Text("Interstellar flight", "Межзвёздный полёт");
            classification.color = local?.Color ?? Silver;
            bool automatic = course != HyperFlight.Manual;
            destination.Text = automatic ? Name(course) : fuel == 0 ? Text("Out of fuel", "Нет топлива") :
                Text("Manual flight", "Ручное управление");
            details.Text = game.Profile.Encounters.Trader != null ? Text("Melnorme inbound", "Мелнормы на подходе") :
                fuel == 0 ? HyperEncounters.CanCall(game.Profile) ? Text("Awaiting rescue", "Ожидание помощи") :
                    Text("No response", "Нет ответа") :
                game.CanBroadcast ? Text("Click flagship to broadcast", "Нажмите на флагман для вызова") :
                automatic ? Text("Autopilot", "Автопилот") : Text("Click a star to travel", "Выберите звезду");
            satellites.Text = automatic ? Text("Fuel required  ", "Расход топлива  ") +
                $"{HyperFlight.FuelCost(pos, course) / 100f:0.00}" : Text("M   Star map", "M   Карта звёзд");
            stop.gameObject.SetActive(fuel > 0);
            spawner.gameObject.SetActive(game.HasSpawner);
            spawner.interactable = fuel >= QuasiSpace.SpawnerCost;
            rows[^1].gameObject.SetActive(!game.HasSpawner);
        }

        void Nearby(Vector2 pos)
        {
            Array.Fill(nearest, HyperFlight.Manual);
            void Consider(int id)
            {
                float distance = (HyperFlight.Target(id) - pos).sqrMagnitude;
                for (int i = 0; i < Rows; ++i)
                {
                    if (nearest[i] != HyperFlight.Manual &&
                        (HyperFlight.Target(nearest[i]) - pos).sqrMagnitude <= distance) continue;
                    for (int j = Rows - 1; j > i; --j) nearest[j] = nearest[j-1];
                    nearest[i] = id;
                    break;
                }
            }
            if (quasi)
            {
                for (int id = QuasiSpace.First; id < QuasiSpace.Home; ++id) Consider(id);
            }
            else foreach (var s in StarCatalog.All) Consider(s.id);
            if (gate) Consider(game.Flight.NaturalGate);
            if (quasi) nearest[^1] = QuasiSpace.Home;
            for (int i = 0; i < Rows; ++i)
            {
                int id = nearest[i], cost = HyperFlight.FuelCost(pos, id);
                rows[i].name = id == game.Flight.NaturalGate ? "Course portal" :
                    quasi ? "Course " + id : "Course " + StarCatalog.Find(id).name;
                rows[i].interactable = fuel >= cost;
                colors[i].color = id == game.Flight.NaturalGate ? Cyan : id == QuasiSpace.Home ? Amber :
                    quasi ? StarChart.Green : StarChart.SpectralColor(StarCatalog.Find(id));
                names[i].Text = Name(id);
                names[i].color = id == course ? Amber : fuel >= cost ? Silver : Muted;
                costs[i].Text = game.Flight.InRange(id) ? Text("Enter", "Войти") :
                    quasi ? $"{Vector2.Distance(pos, HyperFlight.Target(id)) / 10:0.0}" : $"{cost / 100f:0.00}";
                costs[i].color = fuel >= cost ? Cyan : Muted;
            }
        }
    }
}
