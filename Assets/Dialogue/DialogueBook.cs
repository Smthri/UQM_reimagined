using System;
using UnityEngine;
using UQM.Title;

namespace UQM.Dialogue
{
    // One independently loadable book per conversation. Asset references also
    // keep both languages' recordings reachable in builds without an editor API.
    public sealed class DialogueBook : ScriptableObject
    {
        [Serializable]
        public sealed class Phrase
        {
            public string id;
            public TextAsset english, russian;
            public AudioClip voice, russianVoice;
            public string intervals;
            // Russian recordings stay linked for editing. Both languages play English speech.
            public AudioClip SelectedVoice => voice;
            internal string Text => (GameLanguage.Russian && russian ? russian : english).text
                .Replace("\r", "").Replace('\u00a0', ' ').Replace('’', '\'').Replace('‘', '\'')
                .Replace('“', '"').Replace('”', '"').Replace('„', '"').Replace('−','-');
        }
        public string DisplayName => Campaign.LogCatalog.Source(name + "/");
        public string portrait;
        public AudioClip music;
        public Phrase[] phrases;
        public Phrase this[int i] => phrases[i-1];
        internal Phrase Find(string id) => Array.Find(phrases, p => p.id == id);

        public static DialogueBook Load(string group)
        {
            var book = Resources.Load<DialogueBook>("Conversations/" + group);
            if (!book) throw new ArgumentException("Unknown conversation " + group, nameof(group));
            return book;
        }
    }
}
