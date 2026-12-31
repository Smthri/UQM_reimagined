using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace UQM.Title
{
    // The committed settings belong to the whole session, including direct
    // scene launches. Setup previews an independent copy until Apply.
    [Serializable, Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public sealed partial class TitleSettings
    {
        const string Pref = "UQM.Title.Settings";
        static TitleSettings current;
        public static TitleSettings Current => current ??= Load();
        public static bool DeveloperMode => Current.developerMode;
        public bool developerMode;
        public Vector2Int size;
        public bool fullscreen, vsync, bloom = true, smoothing = true;
        public int master = 100, music = 35, effects = 50;
        public float MusicVolume => master * music / 10000f;
        public float EffectsVolume => master * effects / 10000f;
        public string[] keys = (string[])MenuBindings.Defaults.Clone();
        public string[] combat = (string[])CombatBindings.Defaults.Clone();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Initialize() => Current.SetDisplay();

        public static List<Vector2Int> Resolutions()
        {
            var choices = new List<Vector2Int>();
            foreach (var r in Screen.resolutions)
            {
                var size = new Vector2Int(r.width, r.height);
                if (r.width >= 800 && r.height >= 600 && !choices.Contains(size))
                    choices.Add(size);
            }
            if (choices.Count == 0) choices.Add(new Vector2Int(Screen.width, Screen.height));
            return choices;
        }

        public static TitleSettings Defaults() => new TitleSettings {
            fullscreen = true, size = new Vector2Int(Screen.currentResolution.width, Screen.currentResolution.height)
        };

        static TitleSettings Load()
        {
            var resolutions = Resolutions();
            var settings = Defaults();
            if (PlayerPrefs.HasKey(Pref)) JsonUtility.FromJsonOverwrite(PlayerPrefs.GetString(Pref), settings);
            if (!resolutions.Contains(settings.size)) settings.size = resolutions[resolutions.Count - 1];
            if (settings.keys == null || settings.keys.Length != MenuBindings.Defaults.Length ||
                !Array.TrueForAll(settings.keys, MenuBindings.CanAssign))
                settings.keys = (string[])MenuBindings.Defaults.Clone();
            settings.combat = CombatBindings.Load(settings.combat);
            return settings;
        }

        public void Save()
        {
            PlayerPrefs.SetString(Pref, JsonUtility.ToJson(this));
            PlayerPrefs.Save();
            current = this;
        }

        public void SetDisplay()
        {
            // A Game view belongs to the editor. Only resize the standalone player.
            if (!Application.isEditor)
                Screen.SetResolution(size.x, size.y, fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
        }

        public void ApplyGraphics(Camera view, Volume lighting)
        {
            lighting.weight = bloom ? 1 : 0;
            view.GetUniversalAdditionalCameraData().antialiasing = smoothing ?
                AntialiasingMode.SubpixelMorphologicalAntiAliasing : AntialiasingMode.None;
            QualitySettings.vSyncCount = vsync ? 1 : 0;
        }
    }
}
