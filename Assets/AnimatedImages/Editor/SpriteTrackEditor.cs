using UnityEditor;
using UnityEngine;

namespace UQM.AnimatedImages
{
    // Preview the same clock and sprite rectangles without touching the
    // renderer, modifying a prefab override or entering Play Mode.
    [CustomEditor(typeof(SpriteTrack)), CanEditMultipleObjects]
    public sealed class SpriteTrackEditor : Editor
    {
        bool playing;
        int frame;
        double start;

        public override bool RequiresConstantRepaint() => playing;

        public override void OnInspectorGUI()
        {
            if (DrawDefaultInspector())
            {
                playing = false;
                frame = 0;
            }
            var track = (SpriteTrack)target;
            var clip = track.Sequence;
            if (targets.Length != 1 || !clip || clip.Count == 0 || Application.IsPlaying(track.gameObject))
            {
                playing = false;
                return;
            }
            if (playing)
            {
                frame = clip.FrameAt(EditorApplication.timeSinceStartup - start);
                if (!clip.Loop && frame == clip.Count-1) playing = false;
            }
            frame = Mathf.Clamp(frame, 0, clip.Count-1);
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Preview", $"{clip.FramesPerSecond:0.##} fps   {(clip.Loop ? "Loop" : "Once")}");
            var area = GUILayoutUtility.GetRect(1, 156, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(area, new Color(.045f, .065f, .105f));
            var sprite = clip[frame];
            if (sprite && !sprite.packed)
            {
                var texture = sprite.texture;
                var rect = sprite.rect;
                var size = rect.size * Mathf.Min(area.width/rect.width, area.height/rect.height);
                GUI.DrawTextureWithTexCoords(new Rect(area.center - size*.5f, size), texture,
                    new Rect(rect.x/texture.width, rect.y/texture.height, rect.width/texture.width, rect.height/texture.height));
            }
            else EditorGUI.LabelField(area, sprite ? "Packed sprite" : "Missing sprite", EditorStyles.centeredGreyMiniLabel);

            if (clip.Count == 1) return;
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(playing ? "Pause" : "Play", GUILayout.Width(60)))
                {
                    playing = !playing;
                    if (playing && !clip.Loop && frame == clip.Count-1) frame = 0;
                    start = EditorApplication.timeSinceStartup - frame / (double)clip.FramesPerSecond;
                }
                EditorGUI.BeginChangeCheck();
                frame = EditorGUILayout.IntSlider(frame+1, 1, clip.Count) - 1;
                if (EditorGUI.EndChangeCheck()) playing = false;
            }
        }
    }
}
