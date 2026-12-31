using System;
using System.Collections.Generic;
using UQM.Campaign;
using UQM.Dialogue;
using UQM.Melee;
using UQM.PlanetSurface;
using UQM.SolarSystem;
using UQM.Title;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static UQM.Title.GameLanguage;

namespace UQM
{
    // Read Escape before the EventSystem and any scene-local shortcuts. Keep
    // this object outside the roots suspended for a landing, hail or duel.
    [DefaultExecutionOrder(-10000)]
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class PauseMenu : TitlePanel
    {
        static PauseMenu instance;
        public static bool Paused => instance && instance.overlay;
        public static bool Blocked => Paused || instance && Time.frameCount == instance.closedFrame;

        int closedFrame = -1;
        bool pending, listenerPaused, navigation;
        float timeScale;
        EventSystem events;
        GameObject focus;
        readonly List<(Selectable control, Navigation navigation)> suspended = new();
        RectTransform overlay, window;
        SetupText status;
        Texture2D font;
        protected override Texture2D Font => font;
        MeleeBattle battle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            var host = new GameObject("Global pause");
            DontDestroyOnLoad(host);
            instance = host.AddComponent<PauseMenu>();
        }

        public static void Open()
        {
            if (instance && !Blocked && SceneManager.GetActiveScene().name != "MainMenu")
                instance.pending = true;
            if (instance) instance.TryOpen();
        }

        void Update()
        {
            bool escape = Keyboard.current?.escapeKey.wasPressedThisFrame == true;
            if (overlay)
            {
                // Load and Settings handle their own Cancel while staying paused.
                if (escape && window.gameObject.activeSelf) Resume();
                return;
            }
            if (!escape && !pending) return;
            if (SceneManager.GetActiveScene().name == "MainMenu")
            {
                pending = false;
                return;
            }
            if (escape) pending = true;
            if (pending) TryOpen();
        }

        void TryOpen()
        {
            // Honour presses during a scene handover as soon as the new
            // scene owns its input and its campaign state is consistent.
            if (!pending || SceneFade.Busy && !SceneFade.Departing ||
                DialogueScene.Busy && !DialogueTransition.Interactive) return;
            pending = false;
            timeScale = Time.timeScale;
            listenerPaused = AudioListener.pause;
            Time.timeScale = 0;
            AudioListener.pause = true;
            events = EventSystem.current;
            if (!events)
                events = new GameObject("Pause input", typeof(EventSystem), typeof(InputSystemUIInputModule))
                    .GetComponent<EventSystem>();
            focus = events.currentSelectedGameObject;
            navigation = events.sendNavigationEvents;
            events.sendNavigationEvents = true;
            // Automatic uGUI navigation searches every canvas. Keep the
            // keyboard inside the modal, even over a second open dialog.
            foreach (var control in Selectable.allSelectablesArray)
            {
                suspended.Add((control,control.navigation));
                control.navigation = new Navigation { mode = Navigation.Mode.None };
            }

            overlay = Rect(transform,"Pause menu",0,0,0,0);
            var canvas = overlay.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32500;
            var scaler = overlay.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1440,810);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            overlay.gameObject.AddComponent<GraphicRaycaster>();
            Tint(overlay,new Color(0,0,0,.72f)).raycastTarget = true;
            font = Resources.Load<GameObject>("Controls/Menu Button").GetComponent<MenuButton>().caption.atlas;
            battle = FindAnyObjectByType<MeleeBattle>();
            Build();
        }

        void Build()
        {
            var commands = new List<(string en,string ru,Action click)> {
                ("Resume","Продолжить",Resume),
                ("Save game","Сохранить игру",Save),
                ("Load game","Загрузить игру",Load)
            };
            if (battle)
            {
                if (battle.Duel == null)
                {
                    commands.Add(("Rematch","Реванш",() => { Resume(); battle.Restart(); }));
                    commands.Add(("Choose ships","Выбрать корабли",() => { Resume(); battle.ChooseShips(); }));
                }
                else if (!battle.Match.Finished && (battle.Duel.CanWithdraw || battle.Duel.Target != null))
                {
                    bool fortress = battle.Duel.Target != null;
                    commands.Add((fortress ? "Switch fighter" : "Withdraw", fortress ? "Сменить корабль" : "Отступить",
                        () => { Resume(); battle.ReturnToFleet(); }));
                }
            }
            commands.Add(("Settings","Настройки",Settings));
            commands.Add(("Main menu","Главное меню",() => Leave("MainMenu")));
            commands.Add(("Exit to Windows","Выйти из игры",Quit));

            int top = 80 + commands.Count * 30;
            window = Rect(overlay,"Pause controls",0,0,600,2*top+58);
            MenuFrame.Mount(window, slim: true);
            var title = Label(window,Text("PAUSED","ПАУЗА"),0,top-46,460);
            title.color = Amber;
            title.rectTransform.sizeDelta = new Vector2(460,40);
            status = Label(window,"",0,42-top,490);
            status.rectTransform.sizeDelta = new Vector2(490,22);
            if (PlayerProfile.Current != null)
                status.Text = PlayerProfile.Current.CaptainName + "    /    " + PlayerProfile.Current.Clock.Date.ToString("dd.MM.yyyy");
            else if (battle) status.Text = Text("Super Melee","Супербой");

            for (int i = 0; i < commands.Count; ++i)
            {
                var command = commands[i];
                var button = MenuButton.Create(window,command.en,0,top-110-i*60,458,51,
                    Text(command.en,command.ru),command.click,27);
                if (i == 0) button.Select();
                if (i == 1) button.interactable = PlayerProfile.Current?.Story.CampaignLost == false || battle && battle.Duel == null;
            }
            if (battle)
            {
                var hint = Rect(window,"Tactical hint",0,-top-58,1272,38);
                Tint(hint,Ink);
                var tip = Label(hint,battle.Tip,0,0,1240);
                tip.rectTransform.sizeDelta = new Vector2(1240,23);
            }
            MenuEntrance.Play(window);
        }

        void Save()
        {
            var flight = FindAnyObjectByType<SolarSystemScene>();
            var surface = FindAnyObjectByType<PlanetSurfaceScene>();
            // Warp has already committed the HyperSpace destination.
            bool saved = SceneFade.Departing ? PlayerProfile.Current.SaveManual() :
                DialogueScene.Busy ? DialogueTransition.SaveManual() : battle ? battle.SaveGame() :
                surface ? surface.SaveManual() : flight ? flight.SaveGame() : PlayerProfile.Current.SaveManual();
            status.Text = !saved ? Text("Could not save game","Не удалось сохранить игру") :
                Text("Game saved","Игра сохранена");
            status.color = saved ? Silver : Amber;
        }

        void Load()
        {
            window.gameObject.SetActive(false);
            LoadProfilePanel.Show(overlay,Font,() => ReturnToMenu("Load game"),() => Leave(LoadProfilePanel.ResumeScene));
        }

        void Settings()
        {
            window.gameObject.SetActive(false);
            var before = TitleSettings.Current;
            var panel = SetupPanel.CreateInGame(overlay,Font,events.GetComponent<InputSystemUIInputModule>(),
                PreviewSettings,saved => {
                    PreviewSettings(saved);
                    if (!battle && (before.MusicVolume != saved.MusicVolume || before.EffectsVolume != saved.EffectsVolume))
                        ApplyAudio(saved);
                    var settings = overlay.GetComponentInChildren<SetupPanel>();
                    settings.gameObject.SetActive(false);
                    Destroy(settings.gameObject);
                    ReturnToMenu("Settings");
                });
            panel.gameObject.SetActive(true);
            panel.Open();
            panel.First.Select();
            MenuEntrance.Play((RectTransform)panel.transform);
        }

        void PreviewSettings(TitleSettings options)
        {
            if (battle) battle.ApplySettings(options);
            else options.ApplyGraphics(Camera.main,FindAnyObjectByType<Volume>());
        }

        // Audio is frozen until Resume. The lander's engine and the dialogue
        // music have their own gains. Flight and station loops are music.
        static void ApplyAudio(TitleSettings options)
        {
            var surface = FindAnyObjectByType<PlanetSurfaceScene>();
            if (surface)
            {
                surface.ApplyAudio(options);
                return;
            }
            foreach (var source in FindObjectsByType<AudioSource>())
                source.volume = source.loop ? options.MusicVolume : options.EffectsVolume;
            var dialogue = FindAnyObjectByType<DialogueScene>();
            if (dialogue) dialogue.Mix(1);
            var encounter = FindAnyObjectByType<PlanetEncounterScene>();
            if (encounter) encounter.Mix(1);
        }

        void ReturnToMenu(string command)
        {
            window.gameObject.SetActive(true);
            window.Find(command).GetComponent<Button>().Select();
            MenuEntrance.Play(window);
        }

        void Resume()
        {
            if (!overlay) return;
            closedFrame = Time.frameCount;
            Time.timeScale = timeScale;
            AudioListener.pause = listenerPaused;
            overlay.gameObject.SetActive(false);
            Destroy(overlay.gameObject);
            overlay = null;
            foreach (var (control,original) in suspended)
                if (control) control.navigation = original;
            suspended.Clear();
            if (events)
            {
                events.sendNavigationEvents = navigation;
                events.SetSelectedGameObject(focus && focus.activeInHierarchy ? focus : null);
            }
            focus = null;
        }

        void Leave(string scene)
        {
            Resume();
            SceneFade.CancelDeparture();
            DialogueTransition.Abandon();
            Fleet.Selecting = false;
            SceneFade.Load(scene,fromBlack:true);
        }

        void Quit()
        {
            Resume();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void OnDestroy()
        {
            if (instance != this) return;
            if (overlay) Resume();
            instance = null;
        }
    }
}
