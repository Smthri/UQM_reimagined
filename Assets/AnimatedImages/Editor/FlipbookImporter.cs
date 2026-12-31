using System;
using System.IO;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace UQM.AnimatedImages
{
    // Blender writes a sidecar and a lossless sheet. Each sub-asset keeps a
    // stable frame ID when the artist re-renders or re-packs the sheet.
    [ScriptedImporter(1, "flipbook")]
    public sealed class FlipbookImporter : ScriptedImporter
    {
        [Serializable]
        sealed class Layout
        {
#pragma warning disable CS0649
            public int rows, columns, frames;
            public float framesPerSecond, pixelsPerUnit;
            public bool loop;
#pragma warning restore CS0649
        }

        public override void OnImportAsset(AssetImportContext context)
        {
            string path = Path.ChangeExtension(context.assetPath, "frames.png");
            context.DependsOnArtifact(path);
            Texture2D sheet = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            var layout = JsonUtility.FromJson<Layout>(File.ReadAllText(context.assetPath));
            if (!sheet || layout == null || layout.rows < 1 || layout.columns < 1 ||
                sheet.width % layout.columns != 0 || sheet.height % layout.rows != 0 ||
                layout.frames < 1 || layout.frames > (long)layout.rows * layout.columns ||
                !float.IsFinite(layout.framesPerSecond) || layout.framesPerSecond <= 0 ||
                !float.IsFinite(layout.pixelsPerUnit) || layout.pixelsPerUnit <= 0)
            {
                context.LogImportError($"Invalid frame grid, rate, scale or missing sheet for {path}");
                return;
            }

            int width = sheet.width / layout.columns;
            int height = sheet.height / layout.rows;
            var sprites = new Sprite[layout.frames];
            for (int i = 0; i < sprites.Length; i++)
            {
                int x = (i % layout.columns) * width;
                int y = sheet.height - (1 + i / layout.columns) * height;
                var sprite = Sprite.Create(sheet, new Rect(x, y, width, height), new Vector2(.5f,.5f),
                    layout.pixelsPerUnit, 0, SpriteMeshType.FullRect);
                sprite.name = $"Frame {i+1:000}";
                context.AddObjectToAsset(sprite.name, sprite);
                sprites[i] = sprite;
            }
            var sequence = ScriptableObject.CreateInstance<ImageSequence>();
            sequence.Initialize(sprites, layout.framesPerSecond, layout.loop);
            context.AddObjectToAsset("Animation", sequence);
            context.SetMainObject(sequence);
        }
    }

    sealed class FrameSheetImporter : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.EndsWith(".frames.png", StringComparison.OrdinalIgnoreCase)) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.filterMode = FilterMode.Point;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 4096;
            importer.isReadable = false;
        }
    }
}
