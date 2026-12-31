using System;
using System.IO;
using UQM.AnimatedImages;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace UQM.Title
{
    public static class IntroPrefabs
    {
        // Subsequent renders update the imported loops in place. Leave any
        // artist changes to the saved prefabs intact.
        [MenuItem("Tools/UQM/Create missing intro prefabs")]
        public static void CreateMissing()
        {
            const string folder = "Assets/Title/Intro/Illustrations";
            foreach (string file in Directory.EnumerateFiles(folder, "*.introloop", SearchOption.AllDirectories))
            {
                string path = file.Replace('\\', '/');
                string prefab = Path.ChangeExtension(path, "prefab");
                if (File.Exists(prefab)) continue;
                var loop = AssetDatabase.LoadAssetAtPath<IntroLoop>(path);
                if (!loop) throw new InvalidDataException($"Could not import {path}");
                Create(loop, prefab);
            }
        }

        static void Create(IntroLoop loop, string path)
        {
            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = new GameObject(Path.GetFileNameWithoutExtension(path), typeof(RectTransform));
                SceneManager.MoveGameObjectToScene(root, preview);
                root.layer = LayerMask.NameToLayer("UI");
                var rect = (RectTransform)root.transform;
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.sizeDelta = Vector2.zero;
                var fit = root.AddComponent<AspectRatioFitter>();
                fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                fit.aspectRatio = (float)loop.Atlas.width / loop.Height;
                var art = root.AddComponent<IntroIllustration>();
                art.raycastTarget = false;
                Assign(art, "loop", loop);
                var player = root.AddComponent<AnimatedImage>();
                Assign(player, "track", root.AddComponent<IntroTrack>());
                if (!PrefabUtility.SaveAsPrefabAsset(root, path))
                    throw new InvalidOperationException($"Could not create {path}");
                Debug.Log($"Created {path} with {loop.Count} frames");
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }

        static void Assign(Component target, string field, UnityEngine.Object value)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(field).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
