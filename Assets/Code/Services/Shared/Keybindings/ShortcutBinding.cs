using System;
using BH.SDK.Models.Enums.Controls;
using BH.SDK.Utils;
using UnityEngine.InputSystem;

namespace BH.Services.Shared.Keybindings
{
    // One resolved alternate: the key the engine will report, plus the modifiers that must be held
    // with it. This is the RUNTIME form - the stored form is the string, and the two are kept apart
    // on purpose, so a key name the engine does not know degrades to "unbound" instead of throwing
    // and taking a settings file down with it.
    //
    // Pressed and held bindings compare their modifiers by DIFFERENT rules, and both live here
    // because both are properties of the binding rather than of whoever is matching:
    //
    //   Press  - exact equality. Ctrl+Shift+P must not also fire whatever sits on Ctrl+P, and a bare
    //            T must not fire while Ctrl is down. Exactness is what removes the need for any
    //            longest-match tie-break: at most one binding can match a given frame.
    //   Hold   - subset. A wheel modifier refines a gesture that is already happening, and Ctrl+wheel
    //            has to keep panning whether or not Shift happens to be down as well.

    /// <summary> One key plus its modifiers, resolved against the engine's key table. </summary>
    public readonly struct ShortcutBinding : IEquatable<ShortcutBinding>
    {
        public static readonly ShortcutBinding Unbound = default;

        public readonly Key Key;
        public readonly ShortcutModifiers Modifiers;

        public ShortcutBinding(Key key, ShortcutModifiers modifiers)
        {
            Key = key;
            Modifiers = modifiers;
        }

        /// <summary> Whether this names anything at all. </summary>
        public bool IsBound => Key != Key.None || Modifiers != ShortcutModifiers.None;

        /// <summary> A binding that is nothing but modifiers - what a held shortcut looks like. </summary>
        public bool IsModifierOnly => Key == Key.None && Modifiers != ShortcutModifiers.None;

        /// <summary>
        /// Resolves one canonical alternate. Returns false for anything the engine has no key for,
        /// which is the ordinary outcome for a file written by a newer build.
        /// </summary>
        public static bool TryParse(string alternate, out ShortcutBinding binding)
        {
            binding = Unbound;

            if (!ShortcutSyntax.TrySplit(alternate, out var modifiers, out var keyName)) return false;

            if (keyName.Length == 0)
            {
                if (modifiers == ShortcutModifiers.None) return false; // an empty alternate
                binding = new ShortcutBinding(Key.None, modifiers);
                return true;
            }

            if (!ShortcutKeyNames.TryGetKey(keyName, out var key)) return false;

            binding = new ShortcutBinding(key, modifiers);
            return true;
        }

        /// <summary> Whether a frame's held modifiers satisfy this binding, pressed-style. </summary>
        public bool MatchesExact(ShortcutModifiers held) => held == Modifiers;

        /// <summary> Whether a frame's held modifiers satisfy this binding, held-style. </summary>
        public bool MatchesSubset(ShortcutModifiers held) => (held & Modifiers) == Modifiers;

        /// <summary> The canonical binding string this resolves from and back to. </summary>
        public override string ToString()
            => ShortcutSyntax.Compose(Modifiers, ShortcutKeyNames.GetName(Key));

        public bool Equals(ShortcutBinding other) => Key == other.Key && Modifiers == other.Modifiers;
        public override bool Equals(object obj) => obj is ShortcutBinding other && Equals(other);
        public override int GetHashCode() => HashCode.Combine((int)Key, (byte)Modifiers);

        public static bool operator ==(ShortcutBinding left, ShortcutBinding right) => left.Equals(right);
        public static bool operator !=(ShortcutBinding left, ShortcutBinding right) => !left.Equals(right);
    }
}
