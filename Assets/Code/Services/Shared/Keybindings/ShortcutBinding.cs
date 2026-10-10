using System;
using BH.SDK.Models.Enums.Controls;
using BH.SDK.Utils;
using UnityEngine.InputSystem;

namespace BH.Services.Shared.Keybindings
{
    // RUNTIME form: a stored string that names no known key degrades to "unbound" instead of throwing.
    // Press compares modifiers by EXACT equality (one binding per frame), Hold by SUBSET (Ctrl+wheel keeps
    // panning with Shift down). Why: Docs/Architecture/KEYBINDINGS.md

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
