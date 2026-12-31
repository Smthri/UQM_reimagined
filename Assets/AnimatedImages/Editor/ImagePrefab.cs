using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace UQM.AnimatedImages
{
    // Each artist-facing variant inherits the common clock and target wiring.
    // Re-exporting a sequence updates it in place, preserving all overrides.
    public static class ImagePrefab
    {
        const string World = "Assets/Create/UQM/Animated world image";
        const string UI = "Assets/Create/UQM/Animated UI image";

        [MenuItem(World, true), MenuItem(UI, true)]
        static bool Selected() => Selection.activeObject is ImageSequence clip && clip.Count > 0;

        [MenuItem(World)]
        static void CreateWorld() => CreateSelected(false);

        [MenuItem(UI)]
        static void CreateUI() => CreateSelected(true);

        static void CreateSelected(bool ui)
        {
            var sequence = (ImageSequence)Selection.activeObject;
            var source = AssetDatabase.GetAssetPath(sequence);
            var path = ui ? Path.ChangeExtension(source, null) + " UI.prefab" : Path.ChangeExtension(source, "prefab");
            Selection.activeObject = Create(sequence, AssetDatabase.GenerateUniqueAssetPath(path), ui).gameObject;
        }

        internal static GameObject Template(bool ui)
        {
            string name = ui ? "Animated UI Image" : "Animated Image";
            return AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/AnimatedImages/{name}/{name}.prefab");
        }

        public static SpriteTrack Create(ImageSequence sequence, string path, bool ui = false)
        {
            if (!sequence || sequence.Count == 0 || File.Exists(path))
                throw new ArgumentException("Choose a valid sequence and a new prefab path", nameof(path));
            for (int i = 0; i < sequence.Count; i++)
                if (!sequence[i]) throw new ArgumentException($"Missing sprite at index {i}", nameof(sequence));
            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = (GameObject)PrefabUtility.InstantiatePrefab(Template(ui), preview);
                root.name = Path.GetFileNameWithoutExtension(path);
                var track = root.GetComponent<SpriteTrack>();
                track.Play(sequence);
                PrefabUtility.RecordPrefabInstancePropertyModifications(track);
                Component output = ui ? root.GetComponent<Image>() : root.GetComponent<SpriteRenderer>();
                PrefabUtility.RecordPrefabInstancePropertyModifications(output);
                var rect = (RectTransform)root.transform;
                rect.sizeDelta = ui ? sequence[0].rect.size : (Vector2)sequence[0].bounds.size;
                PrefabUtility.RecordPrefabInstancePropertyModifications(rect);
                return PrefabUtility.SaveAsPrefabAsset(root, path).GetComponent<SpriteTrack>();
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }
    }
}
