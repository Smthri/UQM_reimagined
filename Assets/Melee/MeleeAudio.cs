using System;
using UnityEngine;
using UQM.Title;

namespace UQM.Melee
{
    public sealed class MeleeAudio : MonoBehaviour
    {
        readonly AudioClip[][] ships = new AudioClip[(int)Hull.SaMatra+1][];
        readonly AudioSource[] channels = new AudioSource[4];
        AudioSource music;
        AudioClip[] battle;
        bool arrivalPlayed;
        int insult;

        void Awake()
        {
            battle = ReadSounds("Battle");
            for (int i = 0; i < channels.Length; ++i)
            {
                channels[i] = gameObject.AddComponent<AudioSource>();
            }
            music = gameObject.AddComponent<AudioSource>();
            music.clip = Resources.Load<AudioClip>("Audio/Music");
            music.loop = true;
            music.Play();
        }

        public void Apply(TitleSettings options)
        {
            music.volume = options.MusicVolume;
            foreach (var c in channels) c.volume = options.EffectsVolume;
        }

        internal void Mix(float gain) => music.volume = gain * TitleSettings.Current.MusicVolume;

        static AudioClip[] ReadSounds(string key)
        {
            // export_audio.py prefixes filenames with the zero-padded .snd index.
            var clips = Resources.LoadAll<AudioClip>("Audio/" + key);
            Array.Sort(clips, (a, b) => string.CompareOrdinal(a.name, b.name));
            return clips;
        }

        static string Key(int ship) => (Hull)ship switch {
            Hull.SaMatra => Fortress.Stats.Key, Hull.Flagship => "flagship", _ => Fleet.Keys[ship]
        };
        AudioClip[] Sounds(int ship)
        {
            int index = Fleet.BaseIndex((Hull)ship);
            return ships[index] ??= ReadSounds(Key(index));
        }

        // The scene can spend several frames behind a fade. Start with the
        // first visible fly-in update and seek past any part in a saved duel.
        internal void Arrival(float remainingSeconds)
        {
            if (arrivalPlayed || remainingSeconds <= 0) return;
            arrivalPlayed = true;
            var clip = Resources.Load<AudioClip>("Audio/Arrival");
            int remaining = Mathf.RoundToInt(clip.frequency * Mathf.Min(remainingSeconds, clip.length));
            if (remaining > 0) Play(clip, clip.samples - remaining);
        }

        void Play(AudioClip clip, int offsetSamples = 0)
        {
            // Match sounds.c. Retrigger a repeating effect on its own channel.
            // Otherwise use a free channel, or replace the least recently used.
            int channel = 0;
            for (int i = 0; i < channels.Length; i++)
            {
                if (channels[i].clip == clip)
                {
                    channel = i;
                    break;
                }
                if (!channels[i].isPlaying) channel = i;
            }
            var source = channels[channel];
            for (int i = channel; i < channels.Length - 1; ++i)
                channels[i] = channels[i + 1];
            channels[channels.Length - 1] = source;
            source.clip = clip;
            if (offsetSamples > 0) source.timeSamples = offsetSamples;
            source.Play();
        }

        public void Ship(int ship, int soundIndex) => Play(Sounds(ship)[soundIndex]);
        public void Primary(int ship) => Ship(ship, 0);

        public void Secondary(int ship)
        {
            switch ((Hull)ship)
            {
                case Hull.Broodhome: Ship(ship, 4); break;
                case Hull.Jugger: Ship(ship, 2); break;
                case Hull.Fury: Ship(ship, 2 + insult++ % (Sounds(ship).Length - 2)); break;
                case Hull.Blade: break; // Supox have no secondary sound.
                default: Ship(ship, 1); break;
            }
        }

        public void Pickup() => Play(battle[0]);
        public void Explode() => Play(battle[1]);
        public void Impact(int damage)
        {
            if (damage > 0) Play(battle[2 + Mathf.Min(damage / 2, 3)]);
        }

        public void Victory(int ship)
        {
            music.Stop();
            if (ship < 0 || ship == (int)Hull.SaMatra) return;
            music.loop = false;
            music.clip = Resources.Load<AudioClip>("Audio/Victory/" + Key(Fleet.BaseIndex((Hull)ship)));
            music.Play();
        }
    }
}
