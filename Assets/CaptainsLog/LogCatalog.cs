using System;
using System.Collections.Generic;
using UQM.Title;
using UnityEngine;

namespace UQM.Campaign
{
    // Only the catalogue is shared. A profile saves stable note IDs and
    // delivery events, never translated text or the answers to unopened quests.
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    static partial class LogCatalog
    {
        [Serializable]
        internal class Text
        {
            public string id, en, ru;
            public string Localized => GameLanguage.Text(en, ru);
        }

        [Serializable]
        internal sealed class Note : Text
        {
            public string quest, kind, coordinates;
            public string[] on;
        }

        [Serializable]
        sealed class Phrase
        {
            public string key;
            public int index;
        }

        [Serializable]
        sealed class Catalog
        {
            public Text[] sources, quests;
            public Note[] notes;
            public Phrase[] phrases;
        }

        sealed class Lookup
        {
            internal readonly Dictionary<string, Text> Names = new();
            internal readonly Dictionary<string, Note> Notes = new();
            internal readonly Dictionary<string, List<Note>> Events = new();
            internal readonly Dictionary<(string group, int index), string> Phrases = new();
            internal readonly HashSet<string> Dialogue = new();

            internal Lookup()
            {
                var catalog = JsonUtility.FromJson<Catalog>(Resources.Load<TextAsset>("CaptainLog").text);
                foreach (var source in catalog.sources) Names.Add("source/" + source.id, source);
                foreach (var quest in catalog.quests) Names.Add(quest.id, quest);
                foreach (var note in catalog.notes)
                {
                    Notes.Add(note.id, note);
                    foreach (var key in note.on)
                    {
                        if (!Events.TryGetValue(key, out var changes)) Events.Add(key, changes = new());
                        changes.Add(note);
                    }
                }
                foreach (var phrase in catalog.phrases)
                {
                    string group = phrase.key[..phrase.key.IndexOf('/')];
                    Phrases.Add((group, phrase.index), phrase.key);
                    Dialogue.Add(phrase.key);
                }
            }
        }

        static Lookup lookup;
        static Lookup Data => lookup ??= new();
        internal static string Title(string quest) => Data.Names[quest].Localized;
        internal static string Source(string trigger) => Data.Names["source/" + trigger[..trigger.IndexOf('/')]].Localized;
        internal static Note Find(string id) => id != null && Data.Notes.TryGetValue(id, out var note) ? note : null;
        internal static List<Note> For(string trigger) =>
            trigger != null && Data.Events.TryGetValue(trigger, out var notes) ? notes : null;

        // Never let a response, translated string, or event masquerade as an NPC phrase.
        internal static string Dialogue(string group, string phrase)
        {
            string key = group + "/" + phrase;
            return Data.Dialogue.Contains(key) ? key : null;
        }
        internal static string Dialogue(string group, int number) =>
            Data.Phrases.TryGetValue((group, number), out var key) ? key : null;
    }
}
