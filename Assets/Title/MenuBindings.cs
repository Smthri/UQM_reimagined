using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.UI;

namespace UQM.Title
{
    public static class MenuBindings
    {
        // Up, down, left, right, submit, cancel. Store physical Input System names.
        public static readonly string[] Defaults = { "w", "s", "a", "d", "enter", "escape" };
        const string KeyboardPath = "<Keyboard>/";

        // Manually navigated menus disable EventSystem navigation so one
        // press moves only the list currently being read.
        internal static bool Pressed(int index) =>
            Keyboard.current?[TitleSettings.Current.keys[index]] is ButtonControl key && key.wasPressedThisFrame;

        internal static int Vertical =>
            Pressed(0) || Keyboard.current?.upArrowKey.wasPressedThisFrame == true ||
                Gamepad.current?.dpad.up.wasPressedThisFrame == true ? -1 :
            Pressed(1) || Keyboard.current?.downArrowKey.wasPressedThisFrame == true ||
                Gamepad.current?.dpad.down.wasPressedThisFrame == true ? 1 : 0;

        internal static int Horizontal =>
            Pressed(2) || Keyboard.current?.leftArrowKey.wasPressedThisFrame == true ||
                Gamepad.current?.dpad.left.wasPressedThisFrame == true ? -1 :
            Pressed(3) || Keyboard.current?.rightArrowKey.wasPressedThisFrame == true ||
                Gamepad.current?.dpad.right.wasPressedThisFrame == true ? 1 : 0;

        internal static int Page => Keyboard.current?.pageUpKey.wasPressedThisFrame == true ? -1 :
            Keyboard.current?.pageDownKey.wasPressedThisFrame == true ? 1 : 0;

        internal static int Wheel => -System.Math.Sign(Mouse.current?.scroll.y.ReadValue() ?? 0);

        public static string Label(string keyName) =>
            InputControlPath.ToHumanReadableString(KeyboardPath + keyName,
                InputControlPath.HumanReadableStringOptions.OmitDevice);

        public static bool CanAssign(string keyName)
        {
            // Validate saved keys even when no keyboard is currently attached.
            if (string.IsNullOrEmpty(keyName) || keyName.EndsWith("Arrow") || keyName.EndsWith("Lock"))
                return false;
            if (keyName is "contextMenu" or "printScreen" or "pause" or "imeSelected")
                return false;

            foreach (var control in InputSystem.LoadLayout<Keyboard>().controls)
            {
                if (control.name.ToString() != keyName || control.layout != "Key") continue;
                foreach (var usage in control.usages)
                    if (usage == "Modifier") return false;
                return true;
            }
            return false;
        }

        public static void Apply(InputSystemUIInputModule module, string[] keyNames)
        {
            // The project binds Submit and Cancel to every device by usage.
            // Split those only on the menu's own action asset, once per scene.
            if (module.submit.action.bindings[0].path == "*/{Submit}")
            {
                var actions = Object.Instantiate(module.actionsAsset);
                SplitButton(actions["UI/Submit"], Defaults[4]);
                SplitButton(actions["UI/Cancel"], Defaults[5]);
                module.actionsAsset = actions;
            }

            for (int i = 0; i < Defaults.Length; i++)
            {
                var action = i < 4 ? module.move.action : i == 4 ? module.submit.action : module.cancel.action;
                action.ApplyBindingOverride(KeyboardPath + keyNames[i], path: KeyboardPath + Defaults[i]);
            }
        }

        static void SplitButton(InputAction action, string defaultKey)
        {
            action.ChangeBinding(0).WithPath(KeyboardPath + defaultKey);
            foreach (var device in new[] { "Gamepad", "Joystick", "XRController", "Touchscreen" })
                action.AddBinding("<" + device + ">/{" + action.name + "}");
        }
    }
}
