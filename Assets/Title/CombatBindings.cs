using System;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace UQM.Title
{
    public static class CombatBindings
    {
        // Thrust, turn left/right, primary and secondary.
        public static readonly string[] Defaults = { "w", "a", "d", "leftButton", "rightButton" };
        public static readonly string[] MouseNames =
            { "leftButton", "rightButton", "middleButton", "backButton", "forwardButton" };
        static readonly string[] MouseLabels =
            { "Left click", "Right click", "Middle click", "Mouse back", "Mouse forward" };
        static readonly string[] RussianMouseLabels =
            { "ЛКМ", "ПКМ", "СКМ", "Мышь назад", "Мышь вперёд" };

        public static string[] Load(string[] keys)
        {
            // Keep the old strafe keys for turning and drop the reverse binding.
            if (keys?.Length == 6)
                keys = new[] { keys[0], keys[2], keys[3], keys[4], keys[5] };
            return keys?.Length == Defaults.Length && Array.TrueForAll(keys, CanAssign)
                ? keys : (string[])Defaults.Clone();
        }

        public static string Label(string name)
        {
            int button = Array.IndexOf(MouseNames, name);
            return button >= 0 ? GameLanguage.Text(MouseLabels[button], RussianMouseLabels[button]) : MenuBindings.Label(name);
        }

        public static bool CanAssign(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            if (Array.IndexOf(MouseNames, name) >= 0) return true;
            if (name is "escape" or "contextMenu" or "printScreen" or "pause" or "imeSelected") return false;
            foreach (var control in InputSystem.LoadLayout<Keyboard>().controls)
                if (control.name.ToString() == name && control.layout == "Key") return true;
            return false;
        }

        public static ButtonControl Resolve(string name)
        {
            InputDevice device = Array.IndexOf(MouseNames, name) >= 0 ? Mouse.current : Keyboard.current;
            return device?.TryGetChildControl<ButtonControl>(name);
        }
    }
}
