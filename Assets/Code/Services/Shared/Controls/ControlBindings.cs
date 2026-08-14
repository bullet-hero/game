using BH.SDK.Models.Enums.Controls;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace BH.Services.Shared.Controls
{
    // The format's own bindable sets (KeyBindingMask, GamepadButtonMask, MouseButton) turned into the
    // engine's controls. The masks are named by POSITION rather than by symbol on purpose - South, not
    // Cross or A - so a player switching gamepad brands keeps the binding they set and only the glyph
    // changes. This file is where that promise is kept.
    //
    // WasPressedThisFrame rather than isPressed everywhere: a dash is an edge, and reading the level
    // would re-fire it every frame the button is held.

    /// <summary>
    /// Reads the SDK's binding masks against live Input System devices.
    /// </summary>
    public static class ControlBindings
    {
        public static bool WasPressed(KeyBindingMask mask)
        {
            if (mask == KeyBindingMask.None) return false;

            var keyboard = Keyboard.current;
            if (keyboard == null) return false;

            return Pressed(mask, KeyBindingMask.Space, keyboard.spaceKey)
                   || Pressed(mask, KeyBindingMask.Shift, keyboard.leftShiftKey, keyboard.rightShiftKey)
                   || Pressed(mask, KeyBindingMask.Control, keyboard.leftCtrlKey, keyboard.rightCtrlKey)
                   || Pressed(mask, KeyBindingMask.Alt, keyboard.leftAltKey, keyboard.rightAltKey)
                   || Pressed(mask, KeyBindingMask.Enter, keyboard.enterKey, keyboard.numpadEnterKey)
                   || Pressed(mask, KeyBindingMask.Tab, keyboard.tabKey)
                   || Pressed(mask, KeyBindingMask.KeyQ, keyboard.qKey)
                   || Pressed(mask, KeyBindingMask.KeyE, keyboard.eKey)
                   || Pressed(mask, KeyBindingMask.KeyF, keyboard.fKey)
                   || Pressed(mask, KeyBindingMask.KeyR, keyboard.rKey)
                   || Pressed(mask, KeyBindingMask.KeyZ, keyboard.zKey)
                   || Pressed(mask, KeyBindingMask.KeyX, keyboard.xKey)
                   || Pressed(mask, KeyBindingMask.KeyC, keyboard.cKey)
                   || Pressed(mask, KeyBindingMask.KeyV, keyboard.vKey);
        }

        public static bool WasPressed(GamepadButtonMask mask, Gamepad gamepad)
        {
            if (mask == GamepadButtonMask.None || gamepad == null) return false;

            return Pressed(mask, GamepadButtonMask.South, gamepad.buttonSouth)
                   || Pressed(mask, GamepadButtonMask.East, gamepad.buttonEast)
                   || Pressed(mask, GamepadButtonMask.West, gamepad.buttonWest)
                   || Pressed(mask, GamepadButtonMask.North, gamepad.buttonNorth)
                   || Pressed(mask, GamepadButtonMask.LeftShoulder, gamepad.leftShoulder)
                   || Pressed(mask, GamepadButtonMask.RightShoulder, gamepad.rightShoulder)
                   || Pressed(mask, GamepadButtonMask.LeftTrigger, gamepad.leftTrigger)
                   || Pressed(mask, GamepadButtonMask.RightTrigger, gamepad.rightTrigger)
                   || Pressed(mask, GamepadButtonMask.LeftStickPress, gamepad.leftStickButton)
                   || Pressed(mask, GamepadButtonMask.RightStickPress, gamepad.rightStickButton)
                   || Pressed(mask, GamepadButtonMask.Select, gamepad.selectButton)
                   || Pressed(mask, GamepadButtonMask.Start, gamepad.startButton);
        }

        /// <summary> Held rather than pressed - what a gyro's activation buttons ask. </summary>
        public static bool IsHeld(GamepadButtonMask mask, Gamepad gamepad)
        {
            if (mask == GamepadButtonMask.None || gamepad == null) return false;

            return Held(mask, GamepadButtonMask.South, gamepad.buttonSouth)
                   || Held(mask, GamepadButtonMask.East, gamepad.buttonEast)
                   || Held(mask, GamepadButtonMask.West, gamepad.buttonWest)
                   || Held(mask, GamepadButtonMask.North, gamepad.buttonNorth)
                   || Held(mask, GamepadButtonMask.LeftShoulder, gamepad.leftShoulder)
                   || Held(mask, GamepadButtonMask.RightShoulder, gamepad.rightShoulder)
                   || Held(mask, GamepadButtonMask.LeftTrigger, gamepad.leftTrigger)
                   || Held(mask, GamepadButtonMask.RightTrigger, gamepad.rightTrigger)
                   || Held(mask, GamepadButtonMask.LeftStickPress, gamepad.leftStickButton)
                   || Held(mask, GamepadButtonMask.RightStickPress, gamepad.rightStickButton)
                   || Held(mask, GamepadButtonMask.Select, gamepad.selectButton)
                   || Held(mask, GamepadButtonMask.Start, gamepad.startButton);
        }

        public static bool WasPressed(MouseButton button, Mouse mouse)
        {
            if (mouse == null) return false;

            return button switch
            {
                MouseButton.Left => mouse.leftButton.wasPressedThisFrame,
                MouseButton.Right => mouse.rightButton.wasPressedThisFrame,
                MouseButton.Middle => mouse.middleButton.wasPressedThisFrame,
                MouseButton.Any => mouse.leftButton.wasPressedThisFrame
                                   || mouse.rightButton.wasPressedThisFrame
                                   || mouse.middleButton.wasPressedThisFrame,
                _ => false,
            };
        }

        public static bool IsHeld(MouseButton button, Mouse mouse)
        {
            if (mouse == null) return false;

            return button switch
            {
                MouseButton.Left => mouse.leftButton.isPressed,
                MouseButton.Right => mouse.rightButton.isPressed,
                MouseButton.Middle => mouse.middleButton.isPressed,
                MouseButton.Any => mouse.leftButton.isPressed
                                   || mouse.rightButton.isPressed
                                   || mouse.middleButton.isPressed,
                _ => false,
            };
        }

        private static bool Pressed(KeyBindingMask mask, KeyBindingMask flag, params ButtonControl[] buttons)
        {
            if ((mask & flag) == 0) return false;

            foreach (var button in buttons)
                if (button != null && button.wasPressedThisFrame) return true;
            return false;
        }

        private static bool Pressed(GamepadButtonMask mask, GamepadButtonMask flag, ButtonControl button)
            => (mask & flag) != 0 && button != null && button.wasPressedThisFrame;

        private static bool Held(GamepadButtonMask mask, GamepadButtonMask flag, ButtonControl button)
            => (mask & flag) != 0 && button != null && button.isPressed;
    }
}
