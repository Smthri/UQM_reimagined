using System.Collections;
using UQM.Dialogue;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace UQM.Title
{
    // Runs on the black transmission curtain. Keep the caller suspended and
    // the finished encounter out of the pause menu for the entire ending.
    public sealed class OutroPanel : TitlePanel, IPointerClickHandler
    {
        [SerializeField] TextAsset script, credits;
        [SerializeField] AudioClip score, creditsMusic;
        [SerializeField] SaMatraDocking docking;
        [SerializeField] Texture2D stars;
        [SerializeField] Texture2D[] illustrations;

        protected override Texture2D Font => font;
        Texture2D font;
        CanvasGroup skip;
        InputSystemUIInputModule input;
        Vector2 previousPointer;
        float visibleFor = 3;
        bool advance, finished;
        SaMatraDocking flight;

        public void OnPointerClick(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left) advance = true;
        }

        void ReadControls()
        {
            if (input.cancel.action.WasPressedThisFrame()) finished = true;
            var move = input.move.action;
            advance |= input.submit.action.WasPressedThisFrame() ||
                move.WasPressedThisFrame() && move.ReadValue<Vector2>().x > .5f;
            var pointer = input.point.action.ReadValue<Vector2>();
            if (pointer != previousPointer || RectTransformUtility.RectangleContainsScreenPoint(
                    (RectTransform)skip.transform, pointer))
                visibleFor = 3;
            else visibleFor -= SceneFade.FrameTime;
            previousPointer = pointer;
            skip.alpha = Mathf.Clamp01(visibleFor * 3);
            skip.blocksRaycasts = skip.alpha > 0;
        }

        internal IEnumerator Play(DialogueScene scene)
        {
            font = scene.type;
            input = FindAnyObjectByType<InputSystemUIInputModule>();
            var scaler = transform.parent.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600,1000);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            Tint((RectTransform)transform,Color.black).raycastTarget = true;
            var stage = Rect(transform,"Victory",0,0,1600,1000);
            stage.gameObject.AddComponent<RectMask2D>();
            var opacity = stage.gameObject.AddComponent<CanvasGroup>();
            var film = JsonUtility.FromJson<OutroFilm>(script.text);
            flight = Instantiate(docking);
            var screen = Rect(stage,"Artwork",0,0,1600,1000).gameObject.AddComponent<RawImage>();
            screen.texture = flight.Begin(scene.Session.Profile.Ship);
            screen.raycastTarget = false;
            var captions = new SetupText[3];
            for (int i=0; i<captions.Length; ++i)
            {
                var label = captions[i] = Label(stage,"",0,439-i*59,1480);
                label.rectTransform.sizeDelta = new Vector2(1480,54);
                var outline = label.gameObject.AddComponent<Outline>();
                outline.effectColor = Color.black;
                outline.effectDistance = new Vector2(3,-3);
            }
            var fade = Tint(Rect(stage,"Fade",0,0,1600,1000),Color.clear);
            var button = Choice(transform,"Skip ending",-173,55,286,() => finished = true,56,"Пропустить",28);
            var rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = Vector2.right;
            skip = button.gameObject.AddComponent<CanvasGroup>();

            var music = gameObject.AddComponent<AudioSource>();
            music.clip = score;
            music.volume = TitleSettings.Current.MusicVolume;
            music.Play();
            for (float time=0; !finished && time<film.End;)
            {
                if (time < film.story)
                    fade.color = new Color(0,0,0,flight.Show(film,time));
                else
                {
                    film.ShowEpilogue(time,screen,illustrations,captions,fade);
                    if (flight) CloseFlight();
                }
                yield return null;
                ReadControls();
                time = advance ? film.Next(time) : time + SceneFade.FrameTime;
                if (advance && time < score.length) music.time = time;
                advance = false;
            }
            if (!finished)
            {
                foreach (var label in captions) Destroy(label.gameObject);
                Destroy(fade.gameObject);
                screen.enabled = true;
                screen.texture = stars;
                var roll = stage.gameObject.AddComponent<OutroCredits>();
                roll.Begin(scene,credits.text);
                music.clip = creditsMusic;
                music.loop = true;
                music.Play();
                while (!finished && roll.Tick(SceneFade.FrameTime,advance))
                {
                    advance = false;
                    yield return null;
                    ReadControls();
                }
            }
            skip.gameObject.SetActive(false);
            for (float t=1; t>0; t-=SceneFade.FrameTime*2)
            {
                opacity.alpha = t;
                music.volume = TitleSettings.Current.MusicVolume*t;
                yield return null;
            }
            music.Stop();
            opacity.alpha = 0;
        }

        void CloseFlight()
        {
            flight.gameObject.SetActive(false);
            Destroy(flight.gameObject);
            flight = null;
        }

        void OnDestroy()
        {
            if (flight) CloseFlight();
        }
    }
}
