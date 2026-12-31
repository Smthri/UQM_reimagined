using System;
using UQM.Hyperspace;
using UQM.Campaign;
using UQM.Title;
using UQM.PlanetSurface;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using static UQM.Title.GameLanguage;

namespace UQM.SolarSystem
{
    public abstract class FlightHud : TitlePanel
    {
        protected internal const int Width = 294;
        protected static readonly Color Cyan = new Color32(112, 222, 255, 255);
        protected static readonly Color Muted = new Color32(142, 167, 207, 255);
        static readonly Vector2 Reference = new Vector2(1440, 810);
        PlayerProfile captain;
        Texture2D font;
        Func<bool> manualSave;
        StarMap map;
        protected abstract void BuildControls();
        protected abstract void OpenMap();
        protected virtual void HideScan() { }

        protected RectTransform contact;
        Button initiate;
        SetupText contactName, contactRange;
        Camera contactView;
        Func<Vector2> contactPosition;
        Func<bool> contactAvailable, contactInRange;
        Action initiateContact;
        internal bool ContactOpen => contact && contact.gameObject.activeSelf;

        ProfilePanel profile;
        protected override Texture2D Font => font;
        protected RectTransform rail;
        protected SetupText saved, date;
        int day = -1;
        protected float savedUntil;
        bool loading;
        protected int closedFrame = -1;
        protected SetupText star, coordinates, classification, destination, details, satellites;
        public static UnityEngine.Rect Viewport()
        {
            float scale = Mathf.Min(Screen.width / Reference.x, Screen.height / Reference.y);
            return new UnityEngine.Rect(0, 0, 1 - Width * scale / Screen.width, 1);
        }

        protected static T CreateCanvas<T>() where T : FlightHud
        {
            var ui = new GameObject("Navigation", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            ui.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = ui.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = Reference;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            new GameObject("Flight input", typeof(EventSystem), typeof(InputSystemUIInputModule))
                .GetComponent<EventSystem>().sendNavigationEvents = false;
            return ui.AddComponent<T>();
        }

        protected SetupText Caption(Transform parent, string text, int x, int y, int width, int height, Color color, bool left = false)
        {
            var label = Label(parent, text, x, y, width, left);
            label.rectTransform.sizeDelta = new Vector2(width, height);
            label.color = color;
            return label;
        }

        protected void Build(Texture2D type, PlayerProfile player, Action checkpoint, Func<bool> save)
        {
            captain = player;
            font = type;
            manualSave = save;
            var panel = Rect(transform, "Interplanetary", -Width / 2, 0, Width, 0);
            panel.anchorMin = Vector2.right;
            panel.anchorMax = Vector2.one;
            MenuFrame.Mount(panel, slim: true);
            rail = Rect(panel, "System", 2, 0, Width - 4, 810);
            FlagshipStatus.Create(rail, Font, captain);
            Tint(Rect(rail, "Divider", 0, 21, 258, 2), Edge);
            Tint(Rect(rail, "Divider", 0, -289, 258, 2), Edge);
            Choice(rail, "Save game", -66, -319, 128, SaveGame, 43, "Сохранить", 20);
            Choice(rail, "Load game", 66, -319, 128, LoadGame, 43, "Загрузить", 20);
            var profileButton = Choice(rail, "Profile", -66, -369, 128, () => OpenProfile(), 43, "Профиль", 20);
            Choice(rail, "Main menu", 66, -369, 128,
                () => SceneFade.Load("MainMenu"), 43, "Главное меню", 20);

            // Like the SIS title and message fields, keep navigation over the chart
            // while the flagship, escorts and gauges stay in the status strip.
            var header = Rect(transform, "System and course", -Width / 2, -37, -Width, 74);
            header.anchorMin = Vector2.up;
            header.anchorMax = Vector2.one;
            Tint(header, Ink);
            var location = Rect(header, "Location", 210, 0, 380, 74);
            location.anchorMin = location.anchorMax = new Vector2(0, .5f);
            star = Caption(location, "", -69, 12, 238, 28, Amber, true);
            classification = Caption(location, "", -69, -15, 238, 18, Silver, true);
            coordinates = Caption(location, "", 124, 0, 132, 19, Muted);
            var course = Rect(header, "Autopilot", -282, 0, 524, 74);
            course.anchorMin = course.anchorMax = new Vector2(1, .5f);
            destination = Caption(course, "", -143, 0, 238, 22, Amber);
            details = Caption(course, "", 125, 12, 266, 19, Silver);
            satellites = Caption(course, "", 125, -13, 266, 17, Muted);
            date = Caption(header, "", -55, 0, 166, 19, Cyan);
            saved = Caption(header, Text("Game saved", "Игра сохранена"), -55, 0, 166, 21, Cyan);
            saved.gameObject.SetActive(false);

            var controls = Rect(transform,"Flight controls",-Width/2,30,816,36);
            controls.anchorMin = controls.anchorMax = new Vector2(.5f, 0);
            Tint(controls, Ink);
            Caption(controls, Text("W   Thrust      A / D   Turn      S   Reverse      Space   Brake",
                "W   Тяга      A / D   Поворот      S   Реверс      Пробел   Тормоз"), 0, 0, 796, 18, Silver);
            BuildControls();
            BuildContact();
            profile = ProfilePanel.Create(transform,Font,captain,profileButton,checkpoint);
            if (!string.IsNullOrEmpty(captain.Error)) profile.Open();
        }

        void BuildContact()
        {
            contact = Rect(transform,"Ship contact",0,0,282,128);
            contact.anchorMin = contact.anchorMax = Vector2.zero;
            MenuFrame.Mount(contact,slim:true).raycastTarget = true;
            contactName = Caption(contact,"",0,33,246,22,Cyan);
            contactRange = Caption(contact,"",0,7,246,17,Muted);
            initiate = Choice(contact,"Initiate dialogue",0,-28,242,() => {
                // A ship can move or leave the system between press and release.
                if (!ContactOpen || PauseMenu.Blocked || SceneFade.Busy || Dialogue.DialogueScene.Busy ||
                    !contactAvailable() || !contactInRange()) return;
                var hail = initiateContact;
                CloseContact();
                hail();
            },38,"Начать диалог",21);
            var colors = initiate.colors;
            colors.normalColor = Color.white;
            colors.fadeDuration = 0;
            initiate.colors = colors;
            contact.gameObject.SetActive(false);
        }

        internal void OpenContact(Camera view, string name, Func<Vector2> position,
            Func<bool> available, Func<bool> inRange, Action hail)
        {
            HideScan();
            contactView = view;
            contactName.Text = name;
            contactPosition = position;
            contactAvailable = available;
            contactInRange = inRange;
            initiateContact = hail;
            contact.gameObject.SetActive(true);
            PositionContact();
            if (ContactOpen) MenuEntrance.Play(contact,MenuEntrance.Kind.Popup);
        }

        internal void CloseContact()
        {
            if (!ContactOpen) return;
            contact.gameObject.SetActive(false);
            contactView = null;
            contactPosition = null;
            contactAvailable = contactInRange = null;
            initiateContact = null;
        }

        internal bool OverContact(Vector2 screen) => ContactOpen &&
            RectTransformUtility.RectangleContainsScreenPoint(contact,screen);

        public void PositionContact(bool keepUnderPointer = false)
        {
            if (!ContactOpen) return;
            if (!contactAvailable())
            {
                CloseContact();
                return;
            }
            bool ready = contactInRange();
            string status = ready ? Text("In range","В зоне связи") : Text("Out of range","Вне зоны связи");
            if (contactRange.Text != status)
            {
                contactRange.Text = status;
                contactRange.color = ready ? Silver : Amber;
                initiate.GetComponent<Image>().color = ready ? new Color32(54,79,79,255) : Graphite;
                initiate.interactable = ready;
            }

            var size = ((RectTransform)transform).rect.size;
            Vector2 point = (Vector2)contactView.WorldToScreenPoint(contactPosition()) *
                (size.y / contactView.pixelHeight);
            // Keep the button still while the player is aiming at it. Range
            // continues to update even if the ship moves away under the pointer.
            if (keepUnderPointer && Mouse.current != null && OverContact(Mouse.current.position.ReadValue())) return;
            float y = point.y + 114;
            if (y > size.y - 140 || (point.y < size.y / 2 && point.y > 230)) y = point.y - 114;
            contact.anchoredPosition = new Vector2(Mathf.Clamp(point.x,145,size.x - Width - 145),
                Mathf.Clamp(y,116,size.y - 140));
        }

        public static string StarClass(StarHeader s)
        {
            if (!Russian) return s.starColor + " " + s.starSize;
            string color = s.starColor switch {
                "Blue" => "Голубой", "Green" => "Зелёный", "Orange" => "Оранжевый",
                "Red" => "Красный", "White" => "Белый", _ => "Жёлтый"
            };
            return color + (s.starSize switch { "Dwarf" => " карлик", "Giant" => " гигант", _ => " сверхгигант" });
        }

        protected void ShowMap(Vector2 origin, int selected, Action<int> engage)
        {
            CloseContact();
            HideScan();
            map = StarMap.Show(transform, Font, captain, origin, selected, engage, InstantTravel, () => {
                map = null;
                closedFrame = Time.frameCount;
            });
        }

        void InstantTravel(int id)
        {
            if (!TitleSettings.DeveloperMode || PauseMenu.Blocked || SceneFade.Busy || Dialogue.DialogueScene.Busy ||
                id == captain.CurrentStar || StarCatalog.Find(id) == null) return;

            // Use normal arrival and checkpoint handling from either flight scene.
            // No HyperSpace steps run, so discard pursuers now outside scan range.
            bool fromHyperspace = captain.Transit.Active;
            if (!captain.ChangeSpace(default, id))
            {
                SaveFailed();
                return;
            }
            Vector2 arrival = HyperFlight.Target(id);
            captain.Encounters.Groups.RemoveAll(g => g.Outside(arrival));
            if (fromHyperspace) SceneFade.Travel(captain.ResumeScene, Camera.main, null);
            else SceneFade.Load(captain.ResumeScene);
        }

        protected void RefreshStatus()
        {
            if (ContactOpen)
            {
                if (SceneFade.Busy || Dialogue.DialogueScene.Busy) CloseContact();
                else PositionContact(keepUnderPointer:true);
            }
            if (day != captain.Clock.Days)
            {
                day = captain.Clock.Days;
                date.Text = captain.Clock.Date.ToString(Text("yyyy-MM-dd","dd.MM.yyyy"));
            }
        }

        internal void SaveFailed()
        {
            saved.gameObject.SetActive(false);
            date.gameObject.SetActive(true);
            OpenProfile();
        }

        void OpenProfile(bool journal = false)
        {
            CloseContact();
            HideScan();
            if (journal) profile.OpenLog();
            else profile.Open();
        }

        void SaveGame()
        {
            HideScan();
            if (!manualSave())
            {
                SaveFailed();
                return;
            }
            savedUntil = Time.time + 2.5f;
            saved.Text = Text("Game saved", "Игра сохранена");
            date.gameObject.SetActive(false);
            saved.gameObject.SetActive(true);
        }

        void LoadGame()
        {
            CloseContact();
            HideScan();
            loading = true;
            LoadProfilePanel.Show(transform, Font, () => {
                loading = false;
                closedFrame = Time.frameCount;
            });
        }

        public bool HandleMenu()
        {
            if (saved.gameObject.activeSelf && Time.time >= savedUntil)
            {
                saved.gameObject.SetActive(false);
                date.gameObject.SetActive(true);
            }
            if (map || loading || closedFrame == Time.frameCount || profile.HandleInput()) return true;
            var mouse = Mouse.current;
            if (ContactOpen && mouse != null && (mouse.rightButton.wasPressedThisFrame ||
                mouse.leftButton.wasPressedThisFrame && !OverContact(mouse.position.ReadValue()))) CloseContact();
            var keys = Keyboard.current;
            if (keys?.pKey.wasPressedThisFrame == true) OpenProfile();
            else if (keys?.mKey.wasPressedThisFrame == true) OpenMap();
            else if (keys?.lKey.wasPressedThisFrame == true) OpenProfile(journal:true);
            else if (keys?.f5Key.wasPressedThisFrame == true) SaveGame();
            else if (keys?.f9Key.wasPressedThisFrame == true) LoadGame();
            else return false;
            return true;
        }
    }
}
