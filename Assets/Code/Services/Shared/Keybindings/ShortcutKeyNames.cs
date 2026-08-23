using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine.InputSystem;

namespace BH.Services.Shared.Keybindings
{
    // The bridge between the SDK's binding grammar, which knows nothing about keyboards, and the
    // engine's Key enum, which is the only key table this project may have. It is GENERATED from
    // Enum.GetNames(typeof(Key)) at static init rather than hand-written, and that is the whole
    // point: KeyBindingMask's header rejects a hand-maintained key enum as "a second source of truth
    // against the engine's own", and a table derived from the engine's own enum is not one. A key
    // Unity adds appears here on the next upgrade without anyone editing anything.
    //
    // The naming rule is PascalCase to snake_case with ONE exception: a digit never starts a new
    // word, so Key.Digit1 is "digit1" rather than "digit_1". Every other member reads the way a
    // person would write it - LeftArrow becomes "left_arrow", NumpadEnter becomes "numpad_enter".
    //
    // Aliases exist for what a person actually types into settings.json, not for completeness. Each
    // one is a spelling someone would reasonably reach for and be wrong about; none of them is a
    // second canonical form, because ShortcutSyntax canonicalizes the STRING and this resolves the
    // canonical string to a Key. An alias therefore parses and then resolves - it never round-trips
    // back out of ToString.

    /// <summary> Resolves a binding string's key name against the Input System's own key table. </summary>
    public static class ShortcutKeyNames
    {
        private static readonly Dictionary<string, Key> NameToKey;
        private static readonly Dictionary<Key, string> KeyToName;

        static ShortcutKeyNames()
        {
            var values = (Key[])Enum.GetValues(typeof(Key));

            NameToKey = new Dictionary<string, Key>(values.Length * 2);
            KeyToName = new Dictionary<Key, string>(values.Length);

            foreach (var key in values)
            {
                if (key == Key.None) continue;

                var name = ToSnakeCase(key.ToString());

                // Key has aliased members (IMESelected sits on the same value as the last real key),
                // so the first name a value gets is the one it keeps.
                KeyToName.TryAdd(key, name);
                NameToKey.TryAdd(name, key);
            }

            AddAlias("esc", Key.Escape);
            AddAlias("del", Key.Delete);
            AddAlias("ins", Key.Insert);
            AddAlias("return", Key.Enter);
            AddAlias("up", Key.UpArrow);
            AddAlias("down", Key.DownArrow);
            AddAlias("left", Key.LeftArrow);
            AddAlias("right", Key.RightArrow);
            AddAlias("pgup", Key.PageUp);
            AddAlias("pgdn", Key.PageDown);

            // The bare digits, which is what anyone writing a binding by hand reaches for first.
            AddAlias("1", Key.Digit1);
            AddAlias("2", Key.Digit2);
            AddAlias("3", Key.Digit3);
            AddAlias("4", Key.Digit4);
            AddAlias("5", Key.Digit5);
            AddAlias("6", Key.Digit6);
            AddAlias("7", Key.Digit7);
            AddAlias("8", Key.Digit8);
            AddAlias("9", Key.Digit9);
            AddAlias("0", Key.Digit0);
        }

        /// <summary> The key a binding string's key half names, if the engine has one. </summary>
        public static bool TryGetKey(string name, out Key key)
        {
            key = Key.None;
            return !string.IsNullOrEmpty(name) && NameToKey.TryGetValue(name, out key);
        }

        /// <summary> The canonical name of a key - what ToString writes and the settings file
        /// stores. Empty for <see cref="Key.None"/>. </summary>
        public static string GetName(Key key)
            => KeyToName.TryGetValue(key, out var name) ? name : string.Empty;

        private static void AddAlias(string alias, Key key) => NameToKey.TryAdd(alias, key);

        private static string ToSnakeCase(string name)
        {
            var builder = new StringBuilder(name.Length + 4);

            for (var i = 0; i < name.Length; i++)
            {
                var symbol = name[i];

                // A word boundary is an uppercase letter with something lowercase or numeric behind
                // it. Testing only "is uppercase" would split every acronym and every digit run.
                if (i > 0 && char.IsUpper(symbol) && !char.IsUpper(name[i - 1]))
                    builder.Append('_');

                builder.Append(char.ToLowerInvariant(symbol));
            }

            return builder.ToString();
        }
    }
}
