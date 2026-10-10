using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine.InputSystem;

namespace BH.Services.Shared.Keybindings
{
    // Generated from Enum.GetNames(typeof(Key)): PascalCase to snake_case, a digit never starts a word
    // (Key.Digit1 is "digit1"). An alias parses and resolves but never round-trips out of ToString.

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
