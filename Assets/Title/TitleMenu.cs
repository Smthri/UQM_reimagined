using System.Collections;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using UQM.AnimatedImages;
using UQM.Campaign;
using UQM.Melee;
using UQM.PlanetSurface;

namespace UQM.Title
{
    public sealed class TitleMenu : MonoBehaviour
    {
        public CanvasGroup menu;
        [SerializeField] Material buttonScanlines;
        public Button newGameButton, meleeButton, setupButton, quitButton;
        public AudioClip introMusic;
        public TextAsset introScript;
        public Texture2D[] introSlides;
        [Tooltip("Optional story prefabs after the two title cards. Empty slots use the static slides.")]
        public AnimatedImage[] introIllustrations = System.Array.Empty<AnimatedImage>();
        public GameObject logo;
        public Texture2D roster;
        public SetupPanel setup;
        public InputSystemUIInputModule input;
        public AudioSource music, sounds;
        public AudioClip moveClip, selectClip;
        public Image blackout;

        bool transitioning, fromPicker;
        enum Destination { Quit, Melee, Intro, Resume }
        MeleePicker picker;
        LanguageSelector language;
        EventSystem Events => input.GetComponent<EventSystem>();

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        // Keep the product name stable for existing save folders and PlayerPrefs.
        [DllImport("user32.dll")]
        static extern System.IntPtr GetActiveWindow();

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern bool SetWindowText(System.IntPtr window, string text);

        void OnApplicationFocus(bool focused)
        {
            if (focused && !Application.isBatchMode)
                SetWindowText(GetActiveWindow(), "2155: A space exploration game");
        }
#endif

        void Awake()
        {
            PlayerProfile.ClearSelection();
            setup.Initialize(this);
            language = LanguageSelector.Create(this);
            // Both languages and the selection pointers are now in place.
            ApplyScanlines(menu);
            ApplyScanlines(language);
            newGameButton.onClick.AddListener(NewGame);
            if (PlayerProfile.Exists || System.IO.File.Exists(MeleeSave.FileName))
            {
                var load = menu.transform.Find("Load Game").GetComponent<Button>();
                load.interactable = true;
                var up = newGameButton.navigation;
                var down = meleeButton.navigation;
                load.navigation = new Navigation { mode = Navigation.Mode.Explicit,
                    selectOnUp = newGameButton, selectOnDown = meleeButton, selectOnRight = up.selectOnRight };
                up.selectOnDown = down.selectOnUp = load;
                newGameButton.navigation = up;
                meleeButton.navigation = down;
                load.onClick.AddListener(() => {
                    if (transitioning) return;
                    ShowMenu(false);
                    logo.SetActive(false);
                    LoadProfilePanel.Show(transform, setup.type, () => {
                        logo.SetActive(true);
                        ShowMenu(true);
                        load.Select();
                    }, () => {
                        SelectSound();
                        StartCoroutine(FadeOut(menu,Destination.Resume));
                    });
                });
            }
            meleeButton.onClick.AddListener(OpenMelee);
            setupButton.onClick.AddListener(OpenSetup);
            quitButton.onClick.AddListener(Quit);
        }

        void ApplyScanlines(Component panel)
        {
            foreach (var graphic in panel.GetComponentsInChildren<Graphic>(true))
                graphic.material = buttonScanlines;
        }

        void Start()
        {
            if (Fleet.Selecting) OpenMelee();
            else StartCoroutine(Enter(menu, newGameButton));
        }

        public void MoveSound()
        {
            if (!transitioning) sounds.PlayOneShot(moveClip);
        }

        public void SelectSound() => sounds.PlayOneShot(selectClip);

        internal void ShowMenu(bool visible)
        {
            menu.gameObject.SetActive(visible);
            language.gameObject.SetActive(visible);
        }

        void NewGame()
        {
            if (transitioning) return;
            NewProfilePrompt.Show(this);
        }

        internal void StartIntro()
        {
            SelectSound();
            StartCoroutine(FadeOut(menu, Destination.Intro));
        }

        void OpenMelee()
        {
            if (transitioning) return;
            if (!Fleet.Selecting) SelectSound();
            Fleet.Selecting = false;
            ShowMenu(false);
            logo.SetActive(false);
            if (!picker) picker = MeleePicker.Create(this);
            picker.gameObject.SetActive(true);
            StartCoroutine(Enter(picker.GetComponent<CanvasGroup>(), picker.Open()));
        }

        public void CloseMelee()
        {
            picker.gameObject.SetActive(false);
            logo.SetActive(true);
            ShowMenu(true);
            StartCoroutine(Enter(menu, meleeButton));
        }

        public void LaunchMelee()
        {
            if (!transitioning) StartCoroutine(FadeOut(picker.GetComponent<CanvasGroup>(), Destination.Melee));
        }

        public void QuitFromMelee()
        {
            if (!transitioning) StartCoroutine(FadeOut(picker.GetComponent<CanvasGroup>()));
        }

        public void SetupFromMelee()
        {
            if (transitioning) return;
            fromPicker = true;
            picker.gameObject.SetActive(false);
            logo.SetActive(true);
            ShowSetup();
        }

        void OpenSetup()
        {
            if (transitioning) return;
            SelectSound();
            ShowMenu(false);
            ShowSetup();
        }

        void ShowSetup()
        {
            setup.gameObject.SetActive(true);
            setup.Open();
            StartCoroutine(Enter(setup.GetComponent<CanvasGroup>(), setup.First));
        }

        public void CloseSetup()
        {
            setup.gameObject.SetActive(false);
            if (fromPicker)
            {
                fromPicker = false;
                logo.SetActive(false);
                picker.gameObject.SetActive(true);
                StartCoroutine(Enter(picker.GetComponent<CanvasGroup>(), picker.Open(true)));
                return;
            }
            ShowMenu(true);
            StartCoroutine(Enter(menu, setupButton));
        }

        // Restore navigation once the menu is fully visible.
        IEnumerator Enter(CanvasGroup panel, Button focus)
        {
            transitioning = true;
            Events.sendNavigationEvents = false;
            Events.SetSelectedGameObject(null);
            yield return MenuEntrance.Play((RectTransform)panel.transform,MenuEntrance.Kind.Title);
            Events.sendNavigationEvents = true;
            focus.Select();
            transitioning = false;
        }

        void Quit()
        {
            if (transitioning) return;
            SelectSound();
            StartCoroutine(FadeOut(menu));
        }

        IEnumerator FadeOut(CanvasGroup panel, Destination destination = Destination.Quit)
        {
            transitioning = true;
            panel.blocksRaycasts = Events.sendNavigationEvents = false;
            Events.SetSelectedGameObject(null);
            float volume = music.volume;
            blackout.enabled = true;
            yield return SceneFade.Fade(blackout, true, gain => music.volume = volume * gain, .5f);
            music.Stop();
            if (destination == Destination.Intro)
            {
                ShowMenu(false);
                logo.SetActive(false);
                var intro = IntroPanel.Create(this);
                yield return intro.Play(volume);
                Destroy(intro.gameObject);
            }
            if (destination != Destination.Quit)
            {
                SceneFade.Load(destination == Destination.Melee ? "Melee" : LoadProfilePanel.ResumeScene, fromBlack: true);
                yield break;
            }
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
