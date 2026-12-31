using System.Collections;
using UQM.AnimatedImages;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace UQM.Title
{
    public sealed class IntroPanel : TitlePanel, IPointerClickHandler
    {
        // Seconds relative to MUSIC / RESYNC in base/cutscene/intro/intro.txt.
        // The IFL card precedes the score. Both languages share the same clock.
        [System.Serializable]
        class Script { public Slide[] slides; }

        [System.Serializable]
        class Slide
        {
            public float start, fadeIn, fadeOut, end;
            public string tint;
            public Cue[] cues;
        }

        [System.Serializable]
        class Cue
        {
            public float start, fadeOut;
            public string en, ru;
        }

        const float TextFade = 31f / 60f;
        readonly SetupText[] lines = new SetupText[3];
        Slide[] slides;
        int index = -1;
        Cue caption;
        Color tint;
        RawImage picture;
        AnimatedImage illustration;
        GameObject presents, suffix;
        CanvasGroup subtitles, skip;
        Image fade;
        bool advance, finished;
        Camera view;
        UniversalAdditionalCameraData pipeline;
        bool hdr, postProcessing;

        // The menu's 3D camera also renders its canvas. Keep bloom and edge
        // smoothing from changing the finished Blender pixels during the intro.
        void PrepareAnimation()
        {
            pipeline = view.GetUniversalAdditionalCameraData();
            hdr = view.allowHDR;
            postProcessing = pipeline.renderPostProcessing;
            view.allowHDR = false;
            pipeline.renderPostProcessing = false;
        }

        void OnDisable()
        {
            if (!pipeline) return;
            if (view) view.allowHDR = hdr;
            pipeline.renderPostProcessing = postProcessing;
        }

        public static IntroPanel Create(TitleMenu owner)
        {
            var root = Rect(owner.transform, "New Game intro", 0, 0, 0, 0);
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            Tint(root, Color.black).raycastTarget = true;
            var panel = root.gameObject.AddComponent<IntroPanel>();
            panel.menu = owner;
            panel.Build();
            return panel;
        }

        void Build()
        {
            view = GetComponentInParent<Canvas>().worldCamera;
            if (System.Array.Exists(menu.introIllustrations, prefab => prefab)) PrepareAnimation();
            slides = JsonUtility.FromJson<Script>(menu.introScript.text).slides;
            var art = Rect(transform, "Artwork", 0, 0, 0, 0);
            var fit = art.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = 320f / 200;
            picture = art.gameObject.AddComponent<RawImage>();
            picture.raycastTarget = false;
            suffix = UnitySuffix(art, menu.unitySuffix, new Vector2(.845f, .434f), new Vector2(.995f, .524f));

            // The word PRESENTS is baked into title-001 below the IFL logo.
            if (GameLanguage.Russian)
            {
                var mask = Rect(art, "Presents", 0, 0, 0, 0);
                mask.anchorMin = new Vector2(.2f, .18f);
                mask.anchorMax = new Vector2(.8f, .32f);
                Tint(mask, Color.black);
                var label = Label(mask, "ПРЕДСТАВЛЯЕТ", 0, 0, 700);
                label.rectTransform.sizeDelta = new Vector2(700, 58);
                label.color = Color.white;
                presents = mask.gameObject;
            }

            var text = Rect(art, "Captions", 0, 0, 0, 0);
            text.anchorMin = Vector2.zero;
            text.anchorMax = Vector2.one;
            subtitles = text.gameObject.AddComponent<CanvasGroup>();
            for (int i = 0; i < lines.Length; i++)
            {
                lines[i] = Label(text, "", 0, 0, 1350);
                var outline = lines[i].gameObject.AddComponent<Outline>();
                outline.effectColor = Color.black;
                outline.effectDistance = new Vector2(3, -3);
            }

            // Fade the composite so the mask over PRESENTS stays opaque throughout.
            var overlay = Rect(art, "Fade", 0, 0, 0, 0);
            overlay.anchorMin = Vector2.zero;
            overlay.anchorMax = Vector2.one;
            fade = Tint(overlay, Color.black);

            var button = Choice(transform, "Skip", -126, 48, 200, () => finished = true, russian: "Пропустить");
            var rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = Vector2.right;
            skip = button.gameObject.AddComponent<CanvasGroup>();
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left) advance = true;
        }

        float Next(float time)
        {
            foreach (var cue in slides[index].cues)
                if (cue.start > time) return cue.start;
            return index + 1 < slides.Length ? slides[index + 1].start : menu.introMusic.length;
        }

        public IEnumerator Play(float volume)
        {
            var score = gameObject.AddComponent<AudioSource>();
            score.clip = menu.introMusic;
            score.volume = volume;
            var input = menu.input;
            float time = -6.3f;
            float hideAt = Time.unscaledTime + 3;
            bool started = false;
            Show(time);
            while (!finished)
            {
                yield return null;
                if (finished || input.cancel.action.WasPressedThisFrame()) break;
                var move = input.move.action;
                bool seek = advance || input.submit.action.WasPressedThisFrame() ||
                    (move.WasPressedThisFrame() && move.ReadValue<Vector2>().x > .5f);
                time = seek ? Next(time) : time + Time.unscaledDeltaTime;
                advance = false;
                if (time >= score.clip.length) break;

                if (time >= 0 && (!started || seek))
                {
                    score.time = time;
                    if (!started) score.Play();
                    started = true;
                }
                // Seeking a caption should not jump the motion within the same shot.
                if (illustration) illustration.Advance(Time.unscaledDeltaTime);
                Show(time);

                var pointer = input.point.action;
                if (pointer.WasPerformedThisFrame() || RectTransformUtility.RectangleContainsScreenPoint(
                        (RectTransform)skip.transform, pointer.ReadValue<Vector2>(), view))
                    hideAt = Time.unscaledTime + 3;
                skip.alpha = Mathf.Clamp01((hideAt - Time.unscaledTime) * 3);
                skip.blocksRaycasts = skip.alpha > 0;
            }

            skip.gameObject.SetActive(false);
            float opacity = 1 - fade.color.a;
            for (float t = 1; t > 0 && (opacity > 0 || score.isPlaying); t -= Time.unscaledDeltaTime * 2)
            {
                fade.color = new Color(0, 0, 0, 1 - opacity * t);
                score.volume = volume * t;
                if (illustration) illustration.Advance(Time.unscaledDeltaTime);
                yield return null;
            }
            score.Stop();
        }

        void ChangeArt()
        {
            if (illustration)
            {
                illustration.gameObject.SetActive(false);
                Destroy(illustration.gameObject);
                illustration = null;
            }

            int shot = index - 2; // IFL and the title precede the story.
            var clips = menu.introIllustrations;
            var prefab = shot >= 0 && shot < clips.Length ? clips[shot] : null;
            picture.enabled = !prefab;
            picture.texture = prefab ? null : menu.introSlides[index];
            if (!prefab) return;

            illustration = Instantiate(prefab, picture.transform, false);
            illustration.transform.SetAsFirstSibling();
            illustration.Automatic = false;
        }

        void Show(float time)
        {
            // Use absolute cue times so low frame rates never accumulate wait errors.
            while (index < 0 || (index + 1 < slides.Length && time >= slides[index + 1].start))
            {
                ++index;
                ChangeArt();
                suffix.SetActive(index == 1);
                ColorUtility.TryParseHtmlString(slides[index].tint, out tint);
                if (presents) presents.SetActive(index == 0);
                caption = null;
            }
            var slide = slides[index];
            float black = Mathf.Max(Mathf.InverseLerp(slide.start + slide.fadeIn, slide.start, time),
                                    Mathf.InverseLerp(slide.fadeOut, slide.end, time));
            fade.color = new Color(0, 0, 0, black);
            foreach (var cue in slide.cues)
            {
                if (time < cue.start || time >= cue.fadeOut + TextFade) continue;
                if (caption != cue)
                {
                    caption = cue;
                    SetLines(GameLanguage.Text(cue.en, cue.ru), index == 1);
                }
                float fade = Mathf.Clamp01(Mathf.Min(time - cue.start, cue.fadeOut + TextFade - time) / TextFade);
                subtitles.alpha = fade;
                foreach (var line in lines) line.color = Color.Lerp(tint, Color.white, fade);
                return;
            }
            subtitles.alpha = 0;
        }

        void SetLines(string text, bool credits)
        {
            var rows = text.Split('\n');
            int height = credits ? 38 : 51;
            for (int i = 0; i < lines.Length; i++)
            {
                var line = lines[i];
                line.enabled = i < rows.Length;
                if (!line.enabled) continue;
                line.Text = rows[i];
                var rect = line.rectTransform;
                rect.sizeDelta = new Vector2(1350, height);
                rect.anchorMin = rect.anchorMax = new Vector2(.5f, credits ? 0 : 1);
                rect.anchoredPosition = new Vector2(0, credits ? 94 + (rows.Length - 1 - i) * 44 : -60 - i * 56);
            }
        }
    }
}
