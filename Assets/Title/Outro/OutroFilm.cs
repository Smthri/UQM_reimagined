using System;
using UnityEngine;
using UnityEngine.UI;

namespace UQM.Title
{
    // Absolute cue times from base/cutscene/ending. The epilogue has its own
    // clock, starting with the first note of victoryf.mod.
    [Serializable]
    sealed class OutroFilm
    {
#pragma warning disable CS0649 // Populated from Outro.json.
        [Serializable] public class Slide
        {
            public float start, fadeIn, fadeOut, end;
            public int image;
            public string tint;
            public Cue[] cues;
        }

        [Serializable] public class Cue
        {
            public float start, fadeOut;
            public string en, ru;
        }

        public float entry, turn, docked, launch, departure, explosion, story;
        public Slide[] slides;
#pragma warning restore CS0649

        const float TextFade = 31f/60;
        int slideIndex = -1;
        Cue caption;
        Color tint;

        public float End => story + slides[^1].end;

        public float Next(float time)
        {
            if (time < explosion) return explosion;
            if (time < story) return story;
            foreach (var slide in slides)
                foreach (var cue in slide.cues)
                    if (story + cue.start > time) return story + cue.start;
            return End;
        }

        public void ShowEpilogue(float time, RawImage screen, Texture2D[] art, SetupText[] lines, Image fade)
        {
            time -= story;
            while (slideIndex < 0 || slideIndex+1 < slides.Length && time >= slides[slideIndex+1].start)
            {
                var next = slides[++slideIndex];
                // The grandchildren's three questions play over black.
                screen.enabled = next.image != 0;
                screen.texture = screen.enabled ? art[next.image-1] : null;
                ColorUtility.TryParseHtmlString(next.tint,out tint);
            }
            var slide = slides[slideIndex];
            bool entering = time < slide.fadeOut;
            // White flash as the slave shield falls, black elsewhere.
            var color = slide.image == (entering ? 3 : 2) ? Color.white : Color.black;
            color.a = entering ? Mathf.InverseLerp(slide.start+slide.fadeIn,slide.start,time)
                : Mathf.InverseLerp(slide.fadeOut,slide.end,time);
            fade.color = color;

            foreach (var cue in slide.cues)
            {
                if (time < cue.start || time >= cue.fadeOut+TextFade) continue;
                if (caption != cue)
                {
                    caption = cue;
                    var rows = SetupText.Wrap(GameLanguage.Text(cue.en,cue.ru),1480,54);
                    for (int i=0; i<lines.Length; ++i) lines[i].Text = i < rows.Count ? rows[i] : "";
                }
                float alpha = Mathf.Clamp01(Mathf.Min(time-cue.start,cue.fadeOut+TextFade-time)/TextFade);
                var ink = Color.Lerp(tint,Color.white,alpha);
                ink.a = alpha;
                foreach (var line in lines) line.color = ink;
                return;
            }
            foreach (var line in lines) line.color = Color.clear;
        }
    }
}
