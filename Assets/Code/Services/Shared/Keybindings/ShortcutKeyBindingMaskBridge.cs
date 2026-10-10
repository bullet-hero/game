using System.Collections.Generic;
using BH.SDK.Models.Enums.Controls;
using UnityEngine.InputSystem;

namespace BH.Services.Shared.Keybindings
{
    // One-way and lossy: the editor CLAIMS the key its play/pause sits on, so ControlBindings does not
    // read it as a dash. A key the mask cannot name maps to None - nothing to claim, not a degraded key.

    /// <summary> Translates a resolved shortcut into the gameplay side's curated key mask. </summary>
    public static class ShortcutKeyBindingMaskBridge
    {
        /// <summary> The mask covering every key of every alternate, so claiming it covers the
        /// whole shortcut rather than only its first binding. </summary>
        public static KeyBindingMask ToMask(IReadOnlyList<ShortcutBinding> bindings)
        {
            var mask = KeyBindingMask.None;
            if (bindings == null) return mask;

            foreach (var binding in bindings) mask |= ToMask(binding);
            return mask;
        }

        /// <summary> One binding's key. Modifiers are NOT folded in: claiming Ctrl because a
        /// shortcut uses it would take the dash key away from a player who bound their dash to
        /// Control, which is the exact outcome claiming exists to avoid. </summary>
        public static KeyBindingMask ToMask(ShortcutBinding binding) => binding.Key switch
        {
            Key.Space => KeyBindingMask.Space,
            Key.LeftShift or Key.RightShift => KeyBindingMask.Shift,
            Key.LeftCtrl or Key.RightCtrl => KeyBindingMask.Control,
            Key.LeftAlt or Key.RightAlt => KeyBindingMask.Alt,
            Key.Enter or Key.NumpadEnter => KeyBindingMask.Enter,
            Key.Tab => KeyBindingMask.Tab,
            Key.Q => KeyBindingMask.KeyQ,
            Key.E => KeyBindingMask.KeyE,
            Key.F => KeyBindingMask.KeyF,
            Key.R => KeyBindingMask.KeyR,
            Key.Z => KeyBindingMask.KeyZ,
            Key.X => KeyBindingMask.KeyX,
            Key.C => KeyBindingMask.KeyC,
            Key.V => KeyBindingMask.KeyV,
            _ => KeyBindingMask.None,
        };
    }
}
