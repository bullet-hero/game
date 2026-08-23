using System.Collections.Generic;
using System.Text;
using BH.SDK.Models.Enums.Controls;
using UnityEngine.InputSystem;

namespace BH.Services.Shared.Keybindings
{
    // What a shortcut is CALLED on screen, as opposed to what it is stored as. The two are different
    // strings on purpose: the stored form has to be canonical, diffable and stable across builds,
    // while this one has to read the way the key is printed on the keycap in front of the player.
    //
    // ASCII only, and no arrow glyphs. The project's UI fonts are its own, level authors substitute
    // them, and a missing glyph renders as a box in exactly the place a player looks to find out
    // which key to press.
    //
    // Nothing here is localized yet, and the shape is what makes that possible later without moving
    // call sites: every display name resolves through one method, so a table lookup can replace the
    // switch when the string table has entries for it.

    /// <summary> Renders a binding the way it is printed on a key, for menus and command palettes. </summary>
    public static class ShortcutFormatter
    {
        /// <summary>Between a shortcut's alternates - "Ctrl+Y / Ctrl+Shift+Z".</summary>
        public const string AlternateSeparator = " / ";

        private static readonly Dictionary<Key, string> Special = new()
        {
            { Key.Delete, "Del" },
            { Key.Insert, "Ins" },
            { Key.Escape, "Esc" },
            { Key.Backspace, "Backspace" },
            { Key.UpArrow, "Up" },
            { Key.DownArrow, "Down" },
            { Key.LeftArrow, "Left" },
            { Key.RightArrow, "Right" },
            { Key.PageUp, "PgUp" },
            { Key.PageDown, "PgDn" },
            { Key.Enter, "Enter" },
            { Key.NumpadEnter, "Numpad Enter" },
        };

        /// <summary> Every alternate of a resolved shortcut, joined. Empty when nothing is bound -
        /// which a caller should draw as nothing rather than as "None". </summary>
        public static string Display(IReadOnlyList<ShortcutBinding> bindings)
        {
            if (bindings == null || bindings.Count == 0) return string.Empty;

            var builder = new StringBuilder(32);
            foreach (var binding in bindings)
            {
                if (!binding.IsBound) continue;
                if (builder.Length > 0) builder.Append(AlternateSeparator);
                Append(builder, binding);
            }

            return builder.ToString();
        }

        /// <summary> One binding - "Ctrl+Shift+P". </summary>
        public static string Display(ShortcutBinding binding)
        {
            if (!binding.IsBound) return string.Empty;

            var builder = new StringBuilder(24);
            Append(builder, binding);
            return builder.ToString();
        }

        /// <summary> The name of one key on its own, for a capture prompt or a conflict message. </summary>
        public static string DisplayKey(Key key)
        {
            if (key == Key.None) return string.Empty;
            if (Special.TryGetValue(key, out var special)) return special;

            var name = key.ToString();

            // Digit1 prints as "1", and F1 stays "F1" - the enum spells the first one out and the
            // second one already reads right.
            if (name.StartsWith("Digit")) return name[5..];
            if (name.StartsWith("Numpad")) return "Numpad " + name[6..];

            return name;
        }

        private static void Append(StringBuilder builder, ShortcutBinding binding)
        {
            if ((binding.Modifiers & ShortcutModifiers.Ctrl) != 0) builder.Append("Ctrl+");
            if ((binding.Modifiers & ShortcutModifiers.Shift) != 0) builder.Append("Shift+");
            if ((binding.Modifiers & ShortcutModifiers.Alt) != 0) builder.Append("Alt+");

            var key = DisplayKey(binding.Key);
            if (key.Length > 0) builder.Append(key);
            else if (builder.Length > 0) builder.Length--; // a held modifier: drop the trailing '+'
        }
    }
}
