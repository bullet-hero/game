using System;
using BH.SDK.Models.Enums.Controls;
using BH.Services.Shared.Controls;
using UniRx;
using UnityEngine;
using UnityEngine.InputSystem;
using VContainer.Unity;

namespace BH.Services.Root.Services
{
    // WHAT THE PLAYER IS HOLDING, sampled once a frame for the whole game, and the two things that
    // follow from the answer. `InterfaceDeviceTracker` is the decision half and is pure; everything
    // here is the engine half - which controls to read and what a "real" press is on each of them.
    //
    // IT IS NOT `ControlDeviceResolver`, and the difference is load-bearing rather than pedantic:
    // that one answers who steers the AVATAR and is gated by three things (the player's own
    // checkbox, the platform, the hardware), all correct for gameplay and all wrong here. A player
    // who unticked Gamepad for steering still drives the menu with it; in the menu the avatar is
    // driven by a bot; and the editor has no avatar at all. So this asks the devices directly, and
    // asks nothing about settings.
    //
    // WHAT COUNTS AS INPUT IS AN EDGE OR A DEFLECTION, never `wasUpdatedThisFrame`. A pad reports an
    // update every frame it is connected - stick noise, trigger creep, a battery reading - and a
    // service that believed it would declare the pad active while the player types. Buttons are read
    // as presses, sticks past a deflection large enough that no resting pad reaches it.
    //
    // THE CURSOR IS OWNED HERE ONLY WHILE A PAD IS LEADING. `KeyboardMouseDriver` hides the arrow
    // while the mouse is steering the avatar and is the right owner of that decision, so the two
    // would fight over one global if both wrote it unconditionally. The split: while the pad leads,
    // this enforces hidden every frame (nothing else may bring the arrow back over a screen the
    // player is navigating with a stick); the moment anything else leads, it hands the arrow back
    // ONCE and never writes again. A driver hiding the cursor for its own reasons then works exactly
    // as it did.

    /// <summary>
    /// Tracks which device is currently driving the interface, hides the mouse cursor while that is
    /// a gamepad, and reports every change for the on-screen indicator.
    /// </summary>
    public class InterfaceDeviceService : ITickable, IDisposable
    {
        // Well above any resting pad's noise and well below a deliberate push. The dash-zone
        // machinery in `ControlInputMath` is deliberately not reused: that one shapes a stick into
        // avatar movement, and this asks a yes/no question about whether a human touched it.
        private const float StickDeflection = 0.5f;

        // A mouse reports sub-pixel deltas from vibration on some setups, so a bare non-zero test
        // would switch away from a pad the player is actually using.
        private const float MouseTravel = 1f;

        // Every button on the pad, spelled out rather than cast from a number: the mask is a set the
        // format owns, and a hard-coded bit pattern would silently stop covering a member added to
        // it.
        private const GamepadButtonMask AnyPadButton =
            GamepadButtonMask.South | GamepadButtonMask.East |
            GamepadButtonMask.West | GamepadButtonMask.North |
            GamepadButtonMask.LeftShoulder | GamepadButtonMask.RightShoulder |
            GamepadButtonMask.LeftTrigger | GamepadButtonMask.RightTrigger |
            GamepadButtonMask.LeftStickPress | GamepadButtonMask.RightStickPress |
            GamepadButtonMask.Select | GamepadButtonMask.Start;

        private readonly InterfaceDeviceTracker _tracker = new();
        private readonly Subject<ControlDevice> _changed = new();

        private bool _hiddenForPad;

        /// <summary> The device in use, or null before the player has touched anything. </summary>
        public ControlDevice? Current => _tracker.Current;

        /// <summary> Fires when the player switches devices - never for the first one of a session,
        /// which is what the indicator exists to stay quiet about. </summary>
        public IObservable<ControlDevice> Changed => _changed;

        public void Tick()
        {
            var used = Sample();
            if (used.HasValue && _tracker.Report(used.Value)) _changed.OnNext(used.Value);

            ApplyCursor();
        }

        public void Dispose() => _changed.Dispose();

        // Ordered rather than merged, and a frame carrying two devices is genuinely ambiguous: the
        // pad wins it because a stick held while a hand rests on a mouse is the one combination
        // that actually happens.
        private static ControlDevice? Sample()
        {
            if (UsedGamepad()) return ControlDevice.Gamepad;
            if (UsedTouch()) return ControlDevice.Touchscreen;
            if (UsedKeyboardMouse()) return ControlDevice.KeyboardMouse;

            return null;
        }

        private static bool UsedGamepad()
        {
            var pad = Gamepad.current;
            if (pad == null) return false;

            if (ControlBindings.WasPressed(AnyPadButton, pad)) return true;

            return Deflected(pad.leftStick.ReadValue())
                   || Deflected(pad.rightStick.ReadValue())
                   || Deflected(pad.dpad.ReadValue());
        }

        private static bool Deflected(Vector2 value) => value.sqrMagnitude >= StickDeflection * StickDeflection;

        private static bool UsedTouch()
        {
            var screen = Touchscreen.current;
            return screen != null && screen.primaryTouch.press.wasPressedThisFrame;
        }

        // Keyboard and mouse are ONE answer here because they are one icon and one settings entry -
        // `ControlDevice.KeyboardMouse` is the format's own name for the pair, and a player moving
        // between the two is not switching devices in any sense the indicator should report.
        private static bool UsedKeyboardMouse()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.anyKey.wasPressedThisFrame) return true;

            var mouse = Mouse.current;
            if (mouse == null) return false;

            if (mouse.delta.ReadValue().sqrMagnitude >= MouseTravel * MouseTravel) return true;
            if (mouse.scroll.ReadValue().sqrMagnitude > 0f) return true;

            return mouse.leftButton.wasPressedThisFrame
                   || mouse.rightButton.wasPressedThisFrame
                   || mouse.middleButton.wasPressedThisFrame;
        }

        private void ApplyCursor()
        {
            if (Mouse.current == null) return;

            if (_tracker.Current == ControlDevice.Gamepad)
            {
                _hiddenForPad = true;
                if (Cursor.visible) Cursor.visible = false;
                return;
            }

            // Handed back ONCE, so the avatar driver's own hide-while-steering keeps working.
            if (!_hiddenForPad) return;

            _hiddenForPad = false;
            Cursor.visible = true;
        }
    }
}
