using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace UQM.Dialogue
{
    // Keep the generated books current as new Russian recordings arrive.
    sealed class DialogueVoiceImporter : AssetPostprocessor
    {
        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            var changed = new HashSet<DialogueBook>();
            foreach (string path in imported.Concat(deleted).Concat(moved).Concat(movedFrom))
            {
                if (!path.StartsWith("Assets/Voice/", StringComparison.Ordinal) ||
                    !path.EndsWith("/ru.ogg", StringComparison.Ordinal)) continue;
                string[] parts = path.Split('/');
                if (parts.Length != 5) continue;
                var book = AssetDatabase.LoadAssetAtPath<DialogueBook>(
                    $"Assets/Dialogue/Resources/Conversations/{parts[2]}.asset");
                if (!book) continue;
                var phrase = Array.Find(book.phrases, p => p.id == parts[3]);
                if (phrase == null) continue;
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip && phrase.russianVoice == clip) continue;
                phrase.russianVoice = clip;
                changed.Add(book);
            }
            foreach (var book in changed)
            {
                EditorUtility.SetDirty(book);
                AssetDatabase.SaveAssetIfDirty(book);
            }
        }
    }
}
