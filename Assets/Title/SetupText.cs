using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace UQM.Title
{
    // menu_art.py packs pt13.fon, then А-я and the extra marks below.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SetupText : MaskableGraphic
    {
        static readonly byte[] Width = {
            6,4,6,10,10,13,11,3,5,5,6,6,5,6,4,7, 9,5,9,9,9,9,9,9,9,9,4,4,8,7,8,10,
            10,11,10,9,10,10,9,9,10,5,9,10,9,14,12,9, 10,9,10,9,11,10,11,17,11,10,10,4,7,4,6,7,
            3,8,8,7,8,7,5,8,9,5,5,9,5,13,9,7, 8,8,7,8,5,9,9,13,8,9,8,5,4,5,7,10,
            11,10,10,9,13,10,15,10,12,12,10,12,14,10,9,10, 10,9,11,11,13,11,11,10,15,16,13,15,10,9,14,10,
            8,7,10,9,13,7,15,10,12,12,10,12,14,10,7,10, 8,7,11,9,13,8,11,10,15,16,13,15,10,9,14,10,
            10,7,8,8,12,12,9,8
        };
        const string Extra = "Ёё«»…—–ä";
        static readonly float CellHeight = 1f / ((Width.Length + 15) / 16);
        public Texture2D atlas;
        public override Texture mainTexture => atlas;
        public bool left;
        // Fixed advance for the original lander's character-cell display.
        internal int columns;
        [SerializeField] string value = "";
        public string Text
        {
            get => value;
            set { this.value = value; SetVerticesDirty(); }
        }

        internal static bool Supports(char c) => c == '?' || Index(c) != '?' - 32;

        static int Advance(char c) => Width[Index(c)] + 1;

        // Measure using the same advances as SetupText so Cyrillic and Latin
        // pages use all the space without shrinking individual lines.
        public static List<string> Wrap(string text, int width, int height)
        {
            var lines = new List<string>();
            int limit = Mathf.Max(20, width * 17 / Mathf.Max(1, height));
            int length = 0, start = 0, space = -1;
            for (int i = 0; i < text.Length; ++i)
            {
                char c = text[i];
                if (c == ' ') space = i;
                length += Advance(c);
                if (length <= limit && c != '\n') continue;
                int end = c == '\n' || space <= start ? i : space;
                if (end > start) lines.Add(text[start..end].TrimEnd());
                start = end;
                while (start < text.Length && char.IsWhiteSpace(text[start])) ++start;
                i = start - 1;
                space = -1;
                length = 0;
            }
            if (start < text.Length) lines.Add(text[start..].TrimEnd());
            return lines;
        }

        static int Index(char c)
        {
            if (c >= 32 && c < 127) return c - 32;
            if (c >= 'А' && c <= 'я') return 96 + c - 'А';
            int index = Extra.IndexOf(c);
            return index < 0 ? '?' - 32 : 160 + index;
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect = rectTransform.rect;
            int length = 0;
            foreach (char c in value) length += Advance(c);
            float scale = Mathf.Min(rect.height / 17, rect.width / Mathf.Max(length, 1));
            float pitch = columns > 0 ? rect.width / columns : 0;
            float x = left ? rect.xMin : -length * scale * .5f;
            float y = 8.5f * scale;
            foreach (char c in value)
            {
                int i = Index(c);
                float u = i % 16 / 16f, v = 1f - i / 16 * CellHeight;
                float size = Width[i] * scale;
                if (columns > 0) size = Mathf.Min(size * 1.3f, pitch - 2);
                float startX = columns > 0 ? x + (pitch - size) * .5f : x;
                float right = startX + size;
                float u2 = u + Width[i] / (16f * 18f);
                int start = mesh.currentVertCount;
                mesh.AddVert(new Vector3(startX,-y), color, new Vector2(u,v-CellHeight));
                mesh.AddVert(new Vector3(startX,y), color, new Vector2(u,v));
                mesh.AddVert(new Vector3(right,y), color, new Vector2(u2,v));
                mesh.AddVert(new Vector3(right,-y), color, new Vector2(u2,v-CellHeight));
                mesh.AddTriangle(start, start+1, start+2);
                mesh.AddTriangle(start, start+2, start+3);
                x = columns > 0 ? x + pitch : right + scale;
            }
        }
    }
}
