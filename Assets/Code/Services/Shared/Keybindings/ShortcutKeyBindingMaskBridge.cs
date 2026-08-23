using System.Collections.Generic;
using BH.SDK.Models.Enums.Controls;
using UnityEngine.InputSystem;

namespace BH.Services.Shared.Keybindings
{
    // The one point of contact between the two binding systems this project has, and it is
    // deliberately one-way and lossy.
    //
    // KeyBindingMask is the GAMEPLAY side: fourteen curated keys an avatar action can be bound to,
    // shipped, in every settings.json, and read by ControlBindings against live devices. The
    // shortcut catalog is the COMMANDS side and speaks the engine's whole key table. Neither should
    // grow into the other - a dash key and a menu shortcut are different questions - but exactly one
    // thing needs to cross: the level editor CLAIMS the key its play/pause sits on, so the control
    // core does not also read it as a dash, and that claim is expressed as a KeyBindingMask.
    //
    // Anything the mask cannot name maps to None, which is the correct answer rather than a
    // degraded one: a play/pause rebound to a key no dash can use has nothing to claim.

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
