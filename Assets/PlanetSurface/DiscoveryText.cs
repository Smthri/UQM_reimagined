using System;
using System.Collections.Generic;
using UnityEngine;
using UQM.Title;

namespace UQM.PlanetSurface
{
    // A report can change on the next visit to the same site. Translate the
    // original text at display time so saved discoveries remain language-neutral.
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public static partial class DiscoveryText
    {
        [Serializable]
        sealed class Entry
        {
            public string id, english, russian;
        }

        [Serializable]
        sealed class Catalog
        {
            public Entry[] entries;
        }

        static Dictionary<string, string> translations, reports;

        internal static string Report(string id)
        {
            translations ??= Load();
            return reports[id];
        }

        static Dictionary<string, string> Load()
        {
            var file = Resources.Load<TextAsset>("DiscoveryTranslations");
            var catalog = JsonUtility.FromJson<Catalog>(file.text);
            var lookup = new Dictionary<string, string>(catalog.entries.Length, StringComparer.Ordinal);
            reports = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var item in catalog.entries)
            {
                lookup.Add(item.english, item.russian);
                if (!string.IsNullOrEmpty(item.id)) reports.Add(item.id, item.english);
            }
            return lookup;
        }

        public static string Localize(string english)
        {
            if (string.IsNullOrEmpty(english) || !GameLanguage.Russian) return english;
            translations ??= Load();
            return translations.TryGetValue(english, out var russian) ? russian : english;
        }

        public static string Name(string english) => Localize(english);
    }
}
