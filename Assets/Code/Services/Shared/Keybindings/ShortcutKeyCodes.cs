using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BH.Services.Shared.Keybindings
{
    // A second key table, and it exists because UI Toolkit reports a different one. Everything that
    // polls goes through UnityEngine.InputSystem.Key; a KeyDownEvent carries the legacy
    // UnityEngine.KeyCode instead, and the two enums neither share values nor always share names.
    //
    // Which means this is needed exactly where a shortcut must stay FOCUS-SCOPED - the timelines'
    // and the hierarchy's arrow keys, which have to reach the panel the author is looking at and
    // must not fire while they are typing into a field somewhere else on the screen. A polled
    // shortcut has no such notion, so those handlers stay on KeyDownEvent and ask this instead.
    //
    // Built by NAME, like ShortcutKeyNames is, so a key Unity adds to both enums needs no edit here.
    // The alias list is only the members whose names genuinely differ between the two - it is short
    // and it is closed, since neither enum grows often.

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
