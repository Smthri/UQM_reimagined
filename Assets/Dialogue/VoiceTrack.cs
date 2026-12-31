using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UQM.Title;

namespace UQM.Dialogue
{
    // The recordings can be sentence fragments. Schedule the continuous
    // line against one clock even when it includes a spoken number or name.
    sealed class VoiceTrack : MonoBehaviour
    {
        readonly List<AudioSource> sources = new();
        readonly HashSet<AudioClip> loaded = new();
        readonly float[] samples = new float[512];
        double start;
        float position, silence;
        public Speech Line { get; private set; }
        public float Time => position;
        public bool Paused { get; private set; }
        public float Level { get; private set; }
        public float[] Signal => samples;

        public void Play(Speech line)
        {
            Clear();
            Line = line;
            foreach (var clip in line.Audio)
                if (clip.loadState == AudioDataLoadState.Unloaded && clip.LoadAudioData()) loaded.Add(clip);
            Schedule();
        }

        void Schedule()
        {
            // Leave the mixer time to buffer the first packet. Subsequent
            // fragments need no gap or extra visual advance.
            start = AudioSettings.dspTime + (Line.Audio.Count == 0 ? 0 : .055) - position;
            float at = 0;
            int channel = 0;
            foreach (AudioClip clip in Line.Audio)
            {
                if (at + clip.length > position && clip.loadState != AudioDataLoadState.Failed)
                {
                    if (channel == sources.Count)
                    {
                        AudioSource voice = gameObject.AddComponent<AudioSource>();
                        voice.playOnAwake = false;
                        voice.priority = 16;
                        sources.Add(voice);
                    }
                    var source = sources[channel++];
                    source.volume = TitleSettings.Current.EffectsVolume;
                    source.clip = clip;
                    source.timeSamples = Mathf.Clamp((int)((position - at) * clip.frequency), 0, clip.samples - 1);
                    source.PlayScheduled(start + Math.Max(position, at));
                }
                at += clip.length;
            }
        }

        void StopAudio()
        {
            foreach (var source in sources)
            {
                source.Stop();
                source.clip = null;
            }
        }

        public void Pause(bool paused)
        {
            if (Line == null || Paused == paused) return;
            Paused = paused;
            if (paused) StopAudio();
            else Schedule();
        }

        // A single spoken recording can span many subtitle pages. Reschedule
        // the remaining fragments together, including a partial first clip.
        public void Seek(float seconds)
        {
            StopAudio();
            position = Mathf.Clamp(seconds, 0, Line.Duration);
            silence = 0;
            if (!Paused) Schedule();
        }

        public bool Tick()
        {
            if (Line == null || Paused) return false;
            double seconds = AudioSettings.dspTime - start;
            // Continue to display timed text on systems without an audio device.
            silence = seconds <= position ? silence + DialogueTransition.FrameTime : 0;
            position = silence > .25f ? position + DialogueTransition.FrameTime :
                Mathf.Clamp((float)seconds, position, Line.Duration);
            float offset = position;
            Level = 0;
            foreach (var clip in Line.Audio)
            {
                if (offset < clip.length)
                {
                    if (clip.loadState == AudioDataLoadState.Loaded && clip.loadType == AudioClipLoadType.DecompressOnLoad
                        && clip.GetData(samples, Mathf.Clamp((int)(offset * clip.frequency), 0, clip.samples - 1)))
                    {
                        foreach (float sample in samples) Level = Mathf.Max(Level, Mathf.Abs(sample));
                        return position >= Line.Duration;
                    }
                    break;
                }
                offset -= clip.length;
            }
            Array.Clear(samples, 0, samples.Length);
            Level = .1f; // Animate silent lines at the original rate.
            return position >= Line.Duration;
        }

        public void Clear()
        {
            StopAudio();
            foreach (var clip in loaded) if (clip) clip.UnloadAudioData();
            loaded.Clear();
            Line = null;
            Level = position = silence = 0;
            Paused = false;
            Array.Clear(samples, 0, samples.Length);
        }

        void OnDisable() => Clear();
    }

    // The oscilloscope in the communications sidebar displays the actual
    // dry voice signal, excluding background music and UI sounds.
    [RequireComponent(typeof(CanvasRenderer))]
    sealed class VoiceScope : MaskableGraphic
    {
        const int Bars = 56;
        readonly float[] heights = new float[Bars];

        public void Sample(float[] wave, float dt)
        {
            bool changed = false;
            for (int i = 0; i < Bars; ++i)
            {
                float peak = 0;
                if (wave != null)
                    for (int s = i * wave.Length / Bars; s < (i + 1) * wave.Length / Bars; s++)
                        peak = Mathf.Max(peak, Mathf.Abs(wave[s]));
                float height = Mathf.Max(heights[i] - dt * 10, Mathf.Sqrt(Mathf.Clamp01(peak)));
                changed |= heights[i] != height;
                heights[i] = height;
            }
            if (changed) SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = rectTransform.rect;
            for (int i = 0; i < Bars; i++)
            {
                float x = r.xMin + i * r.width / Bars, y = 1 + heights[i] * (r.height * .5f - 1);
                var c = Color.Lerp(new Color32(50, 136, 168, 255), new Color32(165,255,203,255), heights[i]);
                vh.AddVert(new Vector3(x, -y), c, Vector2.zero);
                vh.AddVert(new Vector3(x, y), c, Vector2.zero);
                vh.AddVert(new Vector3(x + 3, y), c, Vector2.zero);
                vh.AddVert(new Vector3(x + 3, -y), c, Vector2.zero);
                vh.AddTriangle(4*i, 4*i+1, 4*i+2);
                vh.AddTriangle(4*i, 4*i+2, 4*i+3);
            }
        }
    }
}
