using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UQM.AnimatedImages;
using UnityEditor;
using UnityEngine;

namespace UQM.PlanetSurface
{
    // First import of a collection. Subsequent renders replace only the PNG
    // and flipbook files, so Inspector tuning on each variant is preserved.
    public static class BuildSurfaceImages
    {
        internal const string Folder = "Assets/PlanetSurface/Animations";
        internal const int MineralCount = 133; // NUMBER_OF_ELEMENTS in elemdata.h
        const string OpenMaster = "Assets/UQM/Open surface animation in Blender";

        // Source and export folders are mirrored so the editable scene stays
        // outside the player and the project works after moving the workspace.
        static string SourcePath(string asset)
        {
            if (string.IsNullOrEmpty(asset) || !asset.StartsWith(Folder + "/", StringComparison.Ordinal)) return null;
            string relative = Path.GetDirectoryName(asset.Substring(Folder.Length + 1));
            if (string.IsNullOrEmpty(relative)) return null;
            return Path.GetFullPath(Path.Combine(Application.dataPath, "../../planet_surface/animations",
                relative, Path.GetFileName(relative) + ".blend"));
        }

        [MenuItem(OpenMaster, true)]
        static bool HasSource() => Selection.activeObject &&
            File.Exists(SourcePath(AssetDatabase.GetAssetPath(Selection.activeObject)));

        [MenuItem(OpenMaster)]
        static void OpenSource() =>
            EditorUtility.OpenWithDefaultApp(SourcePath(AssetDatabase.GetAssetPath(Selection.activeObject)));

        [MenuItem("UQM/Surface/Create missing image prefabs")]
        public static void Create() => Import(false);

        [MenuItem("UQM/Surface/Assign minerals by element ID")]
        public static void AssignMinerals() => Import(true);

        static void Import(bool assignMinerals)
        {
            var images = new Dictionary<string, SpriteTrack>();
            foreach (var path in Directory.GetFiles(Folder, "*.flipbook", SearchOption.AllDirectories).OrderBy(x=>x))
            {
                var source = path.Replace('\\', '/');
                var sequence = AssetDatabase.LoadAssetAtPath<ImageSequence>(source);
                string target = Path.ChangeExtension(source, "prefab");
                var root = AssetDatabase.LoadAssetAtPath<GameObject>(target);
                var prefab = root ? root.GetComponent<SpriteTrack>() : ImagePrefab.Create(sequence, target);
                if (!prefab || !sequence || sequence.Count == 0 || prefab.Sequence != sequence ||
                    !prefab.TryGetComponent<AnimatedImage>(out var player) || player.Track != prefab ||
                    !prefab.TryGetComponent<SpriteRenderer>(out var output) || output.sprite != sequence[0])
                    throw new InvalidDataException("Unexpected animation binding in " + target);
                images.Add(source.Substring(Folder.Length+1).Split('/')[0] + "/" + sequence.name, prefab);
            }

            const string catalog = Folder + "/Surface Images.asset";
            if (!File.Exists(catalog))
            {
                var library = ScriptableObject.CreateInstance<SurfaceImages>();
                var fields = new SerializedObject(library);
                BindMinerals(fields, images);
                BindOtherImages(fields, images);
                fields.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.CreateAsset(library, catalog);
            }
            else if (assignMinerals)
            {
                var library = AssetDatabase.LoadAssetAtPath<SurfaceImages>(catalog);
                var fields = new SerializedObject(library);
                BindMinerals(fields, images);
                fields.ApplyModifiedProperties();
                AssetDatabase.SaveAssetIfDirty(library);
            }
            Debug.Log($"SURFACE PREFABS OK - {images.Count} linked image sequences");
        }

        static void BindMinerals(SerializedObject fields, Dictionary<string, SpriteTrack> images)
        {
            BindIndexed(fields.FindProperty("minerals"), images, "Minerals", MineralCount, "000");
            fields.FindProperty("mineralPreview").objectReferenceValue =
                ImagePrefab.Template(true).GetComponent<SpriteTrack>();
        }

        static void BindIndexed(SerializedProperty array, Dictionary<string, SpriteTrack> images,
            string group, int count, string format)
        {
            array.arraySize = count;
            for (int i = 0; i < count; ++i)
            {
                string prefix = group + "/" + i.ToString(format) + " ";
                var pair = images.Single(x=>x.Key.StartsWith(prefix, StringComparison.Ordinal));
                array.GetArrayElementAtIndex(i).objectReferenceValue = pair.Value;
            }
        }

        static void BindOtherImages(SerializedObject fields, Dictionary<string, SpriteTrack> images)
        {
            BindIndexed(fields.FindProperty("species"), images, "Biology", 26, "00");
            var sites = fields.FindProperty("landmarks");
            var entries = images.Where(p=>p.Key.StartsWith("Energy/", StringComparison.Ordinal)
                && p.Key != "Energy/Explored base").OrderBy(p=>p.Key, StringComparer.Ordinal).ToArray();
            sites.arraySize = entries.Length;
            for (int i = 0; i < entries.Length; ++i)
            {
                var entry = sites.GetArrayElementAtIndex(i);
                entry.FindPropertyRelative("model").stringValue = entries[i].Value.name;
                entry.FindPropertyRelative("image").objectReferenceValue = entries[i].Value;
            }
            void Bind(string field, string key) => fields.FindProperty(field).objectReferenceValue = images[key];
            Bind("sample","Biology/Sample");
            Bind("wreck","Biology/Bulldozer wreck");
            Bind("exploredBase","Energy/Explored base");
            Bind("quake","Hazards/Quake");
            Bind("lava","Hazards/Lava");
            Bind("lightning","Hazards/Lightning");
        }
    }
}
