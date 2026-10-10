using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BH.Services.Shared.Keybindings
{
    // UI Toolkit's KeyDownEvent carries the legacy KeyCode, not the Input System Key. Built by NAME with
    // a short closed alias list; needed only where a shortcut must stay focus-scoped (KEYBINDINGS.md).

    /// <summary> Maps the Input System's key values onto UI Toolkit's legacy KeyCode. </summary>
    public static class ShortcutKeyCodes
    {
        private static readonly Dictionary<Key, KeyCode> KeyToCode;

        static ShortcutKeyCodes()
        {
            var values = (Key[])Enum.GetValues(typeof(Key));
            KeyToCode = new Dictionary<Key, KeyCode>(values.Length);

            foreach (var key in values)
            {
                if (key == Key.None) continue;
                if (Enum.TryParse<KeyCode>(key.ToString(), out var code)) KeyToCode.TryAdd(key, code);
            }

            // The names that differ. Digits and the numpad are the bulk of it: the Input System
            // spells them Digit1/Numpad1, the legacy enum Alpha1/Keypad1.
            Alias(Key.Digit0, KeyCode.Alpha0);
            Alias(Key.Digit1, KeyCode.Alpha1);
            Alias(Key.Digit2, KeyCode.Alpha2);
            Alias(Key.Digit3, KeyCode.Alpha3);
            Alias(Key.Digit4, KeyCode.Alpha4);
            Alias(Key.Digit5, KeyCode.Alpha5);
            Alias(Key.Digit6, KeyCode.Alpha6);
            Alias(Key.Digit7, KeyCode.Alpha7);
            Alias(Key.Digit8, KeyCode.Alpha8);
            Alias(Key.Digit9, KeyCode.Alpha9);

            Alias(Key.Numpad0, KeyCode.Keypad0);
            Alias(Key.Numpad1, KeyCode.Keypad1);
            Alias(Key.Numpad2, KeyCode.Keypad2);
            Alias(Key.Numpad3, KeyCode.Keypad3);
            Alias(Key.Numpad4, KeyCode.Keypad4);
            Alias(Key.Numpad5, KeyCode.Keypad5);
            Alias(Key.Numpad6, KeyCode.Keypad6);
            Alias(Key.Numpad7, KeyCode.Keypad7);
            Alias(Key.Numpad8, KeyCode.Keypad8);
            Alias(Key.Numpad9, KeyCode.Keypad9);
            Alias(Key.NumpadEnter, KeyCode.KeypadEnter);
            Alias(Key.NumpadDivide, KeyCode.KeypadDivide);
            Alias(Key.NumpadMultiply, KeyCode.KeypadMultiply);
            Alias(Key.NumpadMinus, KeyCode.KeypadMinus);
            Alias(Key.NumpadPlus, KeyCode.KeypadPlus);
            Alias(Key.NumpadPeriod, KeyCode.KeypadPeriod);
            Alias(Key.NumpadEquals, KeyCode.KeypadEquals);

            Alias(Key.Enter, KeyCode.Return);
            Alias(Key.LeftCtrl, KeyCode.LeftControl);
            Alias(Key.RightCtrl, KeyCode.RightControl);
            Alias(Key.LeftMeta, KeyCode.LeftCommand);
            Alias(Key.RightMeta, KeyCode.RightCommand);
            Alias(Key.ContextMenu, KeyCode.Menu);
            Alias(Key.PrintScreen, KeyCode.Print);
            Alias(Key.Backquote, KeyCode.BackQuote);
        }

        /// <summary> The KeyCode a KeyDownEvent would carry for this key, if the legacy enum has
        /// one. </summary>
        public static bool TryGetKeyCode(Key key, out KeyCode code) => KeyToCode.TryGetValue(key, out code);

        private static void Alias(Key key, KeyCode code) => KeyToCode[key] = code;
    }
}
