using System.IO;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace UQM.Title
{
    [ScriptedImporter(1, "introloop")]
    public sealed class IntroLoopImporter : ScriptedImporter
    {
        public override void OnImportAsset(AssetImportContext context)
        {
            string path = Path.ChangeExtension(context.assetPath, "frames.png");
            context.DependsOnArtifact(path);
            var atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            var loop = ScriptableObject.CreateInstance<IntroLoop>();
            if (!loop.Initialize(atlas, File.ReadAllText(context.assetPath)))
            {
                DestroyImmediate(loop);
                context.LogImportError($"Missing atlas or invalid intro tile data for {path}");
                return;
            }
            context.AddObjectToAsset("Loop", loop);
            context.SetMainObject(loop);
        }
    }
}
