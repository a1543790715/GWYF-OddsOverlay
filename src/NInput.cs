using System;
using System.Reflection;

namespace GwyfOdds
{
    /// <summary>
    /// Reads keys through the new Input System package (UnityEngine.InputSystem.Keyboard) via
    /// reflection, because this game disables the legacy UnityEngine.Input API.
    /// Falls back gracefully (Available == false) so the IMGUI event path can take over.
    /// </summary>
    public static class NInput
    {
        private static Type _keyboardType;
        private static object _keyboard;
        private static float _nextRetry;
        private static bool _searched;

        public static bool Available
        {
            get
            {
                Ensure();
                return _keyboard != null;
            }
        }

        private static void Ensure()
        {
            if (_keyboard != null) return;
            if (UnityEngine.Time.unscaledTime < _nextRetry) return;
            _nextRetry = UnityEngine.Time.unscaledTime + 1f;

            if (!_searched)
            {
                _searched = true;
                _keyboardType = Type.GetType("UnityEngine.InputSystem.Keyboard, Unity.InputSystem");
                if (_keyboardType == null)
                {
                    foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                    {
                        try
                        {
                            var t = asm.GetType("UnityEngine.InputSystem.Keyboard", false);
                            if (t != null) { _keyboardType = t; break; }
                        }
                        catch { }
                    }
                }
            }
            if (_keyboardType == null) return;

            try
            {
                var cur = _keyboardType.GetProperty("current", BindingFlags.Public | BindingFlags.Static);
                _keyboard = cur?.GetValue(null);
            }
            catch { _keyboard = null; }
        }

        /// <summary>True on the frame the key went down.</summary>
        public static bool Down(string keyCodeName)
        {
            Ensure();
            if (_keyboard == null) return false;
            object control = Control(keyCodeName);
            if (control == null) return false;
            return ReadBool(control, "wasPressedThisFrame");
        }

        /// <summary>True while the key is held.</summary>
        public static bool Held(string keyCodeName)
        {
            Ensure();
            if (_keyboard == null) return false;
            object control = Control(keyCodeName);
            if (control == null) return false;
            return ReadBool(control, "isPressed");
        }

        private static object Control(string keyCodeName)
        {
            string prop = ControlName(keyCodeName);
            if (prop == null) return null;
            try
            {
                var p = _keyboardType.GetProperty(prop, BindingFlags.Public | BindingFlags.Instance);
                return p?.GetValue(_keyboard);
            }
            catch { return null; }
        }

        private static bool ReadBool(object control, string property)
        {
            try
            {
                var p = control.GetType().GetProperty(property, BindingFlags.Public | BindingFlags.Instance);
                return p != null && (bool)p.GetValue(control);
            }
            catch { return false; }
        }

        /// <summary>Maps a Unity KeyCode name to the Input System KeyControl property name.</summary>
        private static string ControlName(string keyCodeName)
        {
            if (string.IsNullOrEmpty(keyCodeName)) return null;
            switch (keyCodeName)
            {
                case "LeftControl": return "leftCtrlKey";
                case "RightControl": return "rightCtrlKey";
                case "LeftShift": return "leftShiftKey";
                case "RightShift": return "rightShiftKey";
                case "LeftAlt": return "leftAltKey";
                case "RightAlt": return "rightAltKey";
                case "Return": return "enterKey";
                case "Escape": return "escapeKey";
                case "Space": return "spaceKey";
                case "Tab": return "tabKey";
                case "Backspace": return "backspaceKey";
                case "LeftArrow": return "leftArrowKey";
                case "RightArrow": return "rightArrowKey";
                case "UpArrow": return "upArrowKey";
                case "DownArrow": return "downArrowKey";
                case "PageUp": return "pageUpKey";
                case "PageDown": return "pageDownKey";
                case "Insert": return "insertKey";
                case "Delete": return "deleteKey";
                case "Home": return "homeKey";
                case "End": return "endKey";
            }

            if (keyCodeName.Length >= 2 && keyCodeName[0] == 'F' &&
                int.TryParse(keyCodeName.Substring(1), out int fn) && fn >= 1 && fn <= 12)
                return "f" + fn + "Key";

            if (keyCodeName.Length == 1 && char.IsLetter(keyCodeName[0]))
                return char.ToLowerInvariant(keyCodeName[0]) + "Key";

            if (keyCodeName.Length == 1 && char.IsDigit(keyCodeName[0]))
                return "digit" + keyCodeName + "Key";

            return null;
        }
    }
}
