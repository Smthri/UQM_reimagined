using UQM.Campaign;
using UQM.PlanetSurface;
using UQM.Title;
using UnityEngine;
using UnityEngine.UI;
using Hull = UQM.Melee.Hull;
using static UQM.Title.GameLanguage;

namespace UQM.SolarSystem
{
    // The original SIS groups escorts around a top-down view of the fitted
    // hull. Use the same assembled models as flight and Super Melee.
    public sealed class FlagshipStatus : TitlePanel
    {
        const int Width = 258, Height = 192;
        static readonly Color Fuel = new Color32(255, 127, 105, 255);
        static readonly Color Crew = new Color32(107, 229, 142, 255);
        static readonly Color Cargo = new Color32(110, 214, 255, 255);

        Texture2D font;
        protected override Texture2D Font => font;
        PlayerProfile profile;
        Supplies ship;
        RenderTexture portrait;
        Material flight;
        SetupText landers, balance, credits, escorts;
        readonly SetupText[] values = new SetupText[3];
        readonly RectTransform[] levels = new RectTransform[3];
        int displayedFuel, displayedCrew;

        public static FlagshipStatus Create(Transform rail, Texture2D type, PlayerProfile profile)
        {
            var area = Rect(rail, "Flagship status", 0, 0, Width, 810);
            var status = area.gameObject.AddComponent<FlagshipStatus>();
            status.font = type;
            status.profile = profile;
            status.ship = profile.Ship;
            status.Build(profile.CaptainName);
            return status;
        }

        SetupText Caption(string value, int x, int y, int w, int h, Color color)
        {
            var label = Label(transform, value, x, y, w);
            label.rectTransform.sizeDelta = new Vector2(w, h);
            label.color = color;
            return label;
        }

        void Build(string captain)
        {
            Tint(Rect(transform, "Bridge", 0, 381, Width, 28), Graphite);
            Caption(Text("Captain ", "Капитан ") + captain, 0, 381, 248, 20, Cargo);
            Caption(ship.ShipName, 0, 350, Width, 28, Amber);

            portrait = new RenderTexture(Width * 2, Height * 2, 24, RenderTextureFormat.ARGB32) {
                name = "Flagship and escorts", wrapMode = TextureWrapMode.Clamp
            };
            flight = new Material(Resources.Load<Shader>("FleetFlight"));
            var image = Rect(transform, "Fleet", 0, 237, Width, Height).gameObject.AddComponent<RawImage>();
            image.texture = portrait;
            image.material = flight;
            image.raycastTarget = false;
            escorts = Caption("", 0, 127, Width, 17, Silver);

            Gauge(0, Text("FUEL", "ТОПЛИВО"), Fuel);
            Gauge(1, Text("CREW", "ЭКИПАЖ"), Crew);
            Gauge(2, Text("CARGO", "ГРУЗ"), Cargo);
            landers = Caption("", -88, 39, 82, 17, Silver);
            balance = Caption("", 3, 39, 92, 17, Silver);
            credits = Caption("", 91, 39, 76, 17, Cargo);
            RefreshStores();
        }

        string FleetSummary()
        {
            if (ship.Fleet.Length == 0) return Text("No escorts", "Без сопровождения");
            if (ship.Fleet.Length == 1)
            {
                var escort = ship.Fleet[0];
                return $"{ShipLabels.Name(escort.Stats)}   {escort.Crew}/{escort.Stats.MaxCrew}";
            }
            int crew = 0;
            foreach (var escort in ship.Fleet) crew += escort.Crew;
            return Text($"Escorts  {ship.Fleet.Length}     Crew  {crew}",
                $"Эскорт  {ship.Fleet.Length}     Экипаж  {crew}");
        }

        void Gauge(int index, string name, Color color)
        {
            int x = (index - 1) * 88;
            Caption(name, x, 101, 82, 16, color);
            values[index] = Caption("", x, 79, 82, 19, Color.white);
            var track = Rect(transform, name, x, 61, 80, 6);
            Tint(track, Graphite);
            var fill = levels[index] = Rect(track, "Level", 0, 0, 0, 6);
            fill.anchorMin = fill.anchorMax = fill.pivot = new Vector2(0, .5f);
            Tint(fill, color);
        }

        void SetGauge(int index, float amount, int capacity, string value)
        {
            values[index].Text = value;
            float fraction = capacity > 0 ? amount / capacity : 0;
            levels[index].sizeDelta = new Vector2(80 * Mathf.Clamp01(fraction), 6);
        }

        void RefreshFuel()
        {
            displayedFuel = ship.Fuel;
            int capacity = ship.FuelCapacity;
            SetGauge(0, displayedFuel, capacity, $"{displayedFuel / 100f:0.##}/{capacity / 100}");
        }

        internal void ShowCargo(float mass, int ru)
        {
            int capacity = ship.Capacity;
            SetGauge(2, mass, capacity, $"{Mathf.CeilToInt(mass)}/{capacity}");
            balance.Text = Text("RU  ", "РЕ  ") + ru;
        }

        internal void ShowTrade(Supplies preview, int amount)
        {
            ship = preview;
            credits.Text = $"CR  {amount}";
        }

        void RefreshCrew()
        {
            displayedCrew = ship.Crew;
            SetGauge(1, displayedCrew, ship.CrewCapacity, $"{displayedCrew}/{ship.CrewCapacity}");
            escorts.Text = FleetSummary();
        }

        void RefreshStores()
        {
            RefreshFuel();
            RefreshCrew();
            ShowCargo(ship.Minerals, ship.ResourceUnits);
            landers.Text = Text("Landers ", "Модули ") + ship.Landers;
            credits.Text = $"CR  {profile.Story.Credits}";
        }

        // The flight canvas is re-enabled on returning from a surface visit.
        void OnEnable()
        {
            if (ship == null) return;
            RefreshStores();
            if (portrait) portrait.Release();
        }

        void LateUpdate()
        {
            if (PauseMenu.Blocked) return;
            // The numeric gauge tracks hundredths. Avoid rebuilding the fleet
            // portrait until a tank's visible level has changed.
            bool redraw = FlagshipModel.GaugeUnits(displayedFuel) != FlagshipModel.GaugeUnits(ship.Fuel);
            if (displayedFuel != ship.Fuel) RefreshFuel();
            if (displayedCrew != ship.Crew) RefreshCrew();
            if (redraw || !portrait.IsCreated()) Render(portrait, PlaceFleet, transparent: true);
        }

        void PlaceFleet(GameObject stage)
        {
            const float length = 166;
            var flagship = FlagshipModel.Create(stage.transform, ship).transform;
            flagship.localScale *= length;
            flagship.localPosition = Vector3.up * 8;
            // XY is the nozzle centre in panel pixels, Z the half-spacing
            // between twin outlets, W the plume length. Empty slots stay zero.
            var drives = new Vector4[13];
            drives[0] = new Vector4(0, 8 - .498f * length, .039f * length, 19);
            for (int i = 0; i < ship.Fleet.Length; ++i)
            {
                var escort = ship.Fleet[i];
                var model = Melee.Models.Create(escort.Stats.Key, stage.transform);
                var parts = model.GetComponentsInChildren<Renderer>();
                var bounds = parts[0].bounds;
                foreach (var part in parts) bounds.Encapsulate(part.bounds);
                float scale = 26 / Mathf.Max(bounds.size.x, bounds.size.y);
                // sis.h SUPPORT_SHIP_PTS alternates sides, working outwards.
                // The shader indexes the six 32px rows from bottom to top.
                int side = i % 2, row = i % 4 < 2 ? 3 + i / 4 : 2 - i / 4;
                var centre = new Vector3(side == 0 ? -99 : 99, row * 32 - 78.5f, 0);
                var origin = centre - (bounds.center - stage.transform.position) * scale;
                model.transform.localScale *= scale;
                model.transform.localPosition = origin;

                // Recessed and paired nozzles from melee/<race>/geometry.py,
                // measured in combat pixels relative to the FBX hotspot.
                Vector4 Jets(float x, float y, float spread = 0) =>
                    new(origin.x + x * scale, origin.y + y * scale, spread * scale, 3.9f);
                drives[1 + row * 2 + side] = (Hull)escort.Type switch {
                    Hull.Guardian => Jets(-.5f, -6.28f, 3.06f),
                    Hull.Broodhome => Jets(.5f, -20.43f, 2.26f),
                    Hull.Avatar => Jets(0, -12.22f),
                    Hull.Mauler => Jets(.5f, -11.46f),
                    Hull.Cruiser => Jets(-1, -15.5f, 5.52f),
                    Hull.Avenger => Jets(.5f, -8.1f, 6),
                    Hull.Marauder => Jets(-.5f, -12.23f, 6.96f),
                    Hull.Trader => Jets(1, -13.41f, 3),
                    Hull.XForm => Jets(.5f, -3.96f, .85f),
                    Hull.Nemesis => Jets(0, -7.59f, 3),
                    Hull.Blade => Jets(0, -14.6f, 1.45f),
                    Hull.Penetrator => Jets(0, -11.37f, 7.9f),
                    Hull.Torch => Jets(0, -8.87f),
                    Hull.Drone => Jets(0, -4.61f, 4.24f),
                    Hull.Intruder => Jets(0, -3.53f),
                    Hull.Terminator => Jets(0, -3.63f, .91f),
                    _ => new Vector4(centre.x, centre.y - bounds.extents.y * scale, 0, 3.9f)
                };
            }
            flight.SetVectorArray("_Drives", drives);
        }

        // Combat cards keep their original full-size, stationary portraits.
        internal static void Draw(Supplies ship, RenderTexture portrait) =>
            Render(portrait, stage => FlagshipModel.Create(stage.transform, ship).transform.localScale *= Height - 8);

        internal static Camera PortraitCamera(Transform stage, RenderTexture portrait, float height, bool transparent)
        {
            var camera = new GameObject("Portrait camera").AddComponent<Camera>();
            camera.enabled = false;
            camera.transform.SetParent(stage, false);
            camera.transform.localPosition = Vector3.back * 200;
            camera.orthographic = true;
            camera.orthographicSize = height / 2;
            camera.farClipPlane = 350;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = transparent ? Color.clear : (Color)new Color32(3, 7, 19, 255);
            if (transparent) camera.allowHDR = false;
            camera.targetTexture = portrait;
            camera.aspect = (float)portrait.width / portrait.height;
            return camera;
        }

        internal static void Render(RenderTexture portrait, System.Action<GameObject> place,
            float height = Height, bool transparent = false)
        {
            var stage = new GameObject("Fleet portrait");
            try
            {
                // Behind the flight camera. One unit corresponds to one HUD pixel.
                stage.transform.position = new Vector3(0, 0, -600);
                place(stage);
                var camera = PortraitCamera(stage.transform, portrait, height, transparent);
                camera.Render();
                camera.targetTexture = null;
            }
            finally
            {
                // A second card can render another model immediately. Destroy
                // is deferred until the end of this frame, so hide this one now.
                stage.SetActive(false);
                Destroy(stage);
            }
        }

        void OnDestroy()
        {
            if (portrait) Destroy(portrait);
            if (flight) Destroy(flight);
        }
    }
}
