using System;
using UQM.Campaign;
using UQM.Dialogue;
using UQM.PlanetSurface;
using UQM.Title;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.UI;
using static UQM.Title.GameLanguage;

namespace UQM.Starbase
{
    // Each station scene owns its camera, controls and music. Only the
    // selected captain and the saved approach survive the scene changes.
    [RequireComponent(typeof(RectTransform))]
    public abstract class StationPanel : TitlePanel
    {
        [SerializeField] Texture2D type;
        [SerializeField] AudioClip music, select;
        protected override Texture2D Font => type;
        protected PlayerProfile Profile { get; private set; }
        protected Supplies Ship => Profile.Ship;
        internal static bool Busy => PauseMenu.Blocked || SceneFade.Busy || DialogueScene.Busy;
        protected static readonly Color Ice = new Color32(112,222,255,255);
        protected virtual string Service => null;
        protected virtual string Hint => "";
        protected abstract void Build();
        protected virtual void Refresh() { }
        protected virtual void OnDestroy() { }

        SetupText balance, feedback;
        protected AudioSource Sounds { get; private set; }
        InputSystemUIInputModule input;
        Button initial;

        protected void Start()
        {
            Profile = PlayerProfile.EnterStation();
            var settings = TitleSettings.Current;
            settings.ApplyGraphics(Camera.main, FindAnyObjectByType<Volume>());
            gameObject.AddComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1440,810);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            gameObject.AddComponent<GraphicRaycaster>();
            input = new GameObject("Station input", typeof(EventSystem), typeof(InputSystemUIInputModule))
                .GetComponent<InputSystemUIInputModule>();
            MenuBindings.Apply(input, settings.keys);
            var player = gameObject.AddComponent<AudioSource>();
            player.clip = music;
            player.volume = settings.MusicVolume;
            player.loop = true;
            player.Play();
            Sounds = gameObject.AddComponent<AudioSource>();
            Sounds.playOnAwake = false;
            Sounds.volume = settings.EffectsVolume;
            if (Service != null)
            {
                Tint(Rect(transform,"Header",0,363,1392,64),Ink);
                Tint(Rect(transform,"Divider",0,330,1392,2),Edge);
                Caption(Service,-425,364,500,32,Amber,true);
                Caption(Ship.ShipName,0,364,340,26,Silver);
                balance = Caption("",460,364,440,28,Ice);
                Tint(Rect(transform,"Footer",0,-362,1392,62),Ink);
                Tint(Rect(transform,"Divider",0,-330,1392,2),Edge);
            }
            Build();
            feedback = Caption(Hint,Service == null ? 0 : 265,-362,Service == null ? 780 : 830,21,Silver);
            if (Service != null)
            {
                Command("Back to starbase",Text("Starbase","Звёздная база"),-551,-362,272,48,Back);
                // Switch directly between hardware and crew when a pod is full.
                bool yard = this is Shipyard;
                string scene = yard ? "Outfit Starship" : "Shipyard";
                Command(scene, yard ? Text("Modules & landers","Модули и катера") : Text("Shipyard","Верфь"),
                    -284,-362,240,48,() => Leave(scene),21);
            }
            UpdateBalance();
            Refresh();
            if (!initial || !initial.IsInteractable())
                initial = Array.Find(GetComponentsInChildren<Button>(), b => b.IsInteractable());
            if (initial) initial.Select();
        }

        protected SetupText Caption(string text,int x,int y,int width,int height,Color color,bool left=false)
        {
            var label = Label(transform,text,x,y,width,left);
            label.rectTransform.sizeDelta = new Vector2(width,height);
            label.color = color;
            return label;
        }

        protected internal Button Command(string name,string text,int x,int y,int width,int height,Action action,int fontHeight=24)
        {
            var button = MenuButton.Create(transform,name,x,y,width,height,text,() => {
                if (Busy) return;
                Sounds.PlayOneShot(select);
                action();
            },fontHeight);
            if (!initial) initial = button;
            return button;
        }

        void UpdateBalance()
        {
            if (!balance) return;
            string ru = Profile.Quests.Assault.Refitted
                ? Text("UNLIMITED RU","РЕ БЕЗ ЛИМИТА") : Ship.ResourceUnits + Text(" RU"," РЕ");
            balance.Text = $"{ru}     {Profile.Story.Credits} CR";
        }

        protected internal void Notice(string message)
        {
            bool hint = string.IsNullOrEmpty(message);
            feedback.color = hint ? Silver : Amber;
            feedback.Text = hint ? Hint : message;
        }

        protected internal void RefreshAfterChange(string message = "")
        {
            UpdateBalance();
            Refresh();
            Notice(message);
        }

        protected void SaveFailed() => Notice(Text("Could not save. ","Не удалось сохранить. ") + Profile.Error);

        protected virtual void Back()
        {
            if (Service != null) Leave("Starbase Menu");
        }

        // Checkpoint only on an explicit menu exit. Pause -> Load must be
        // able to discard all changes made during this visit to a service.
        protected void Leave(string scene)
        {
            if (Profile.Save()) SceneFade.Load(scene);
            else SaveFailed();
        }

        protected virtual void Update()
        {
            if (!Busy && (Keyboard.current?.backspaceKey.wasPressedThisFrame == true ||
                input.cancel.action.WasPressedThisFrame())) Back();
        }
    }
}
