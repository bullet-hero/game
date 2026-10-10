using BH.Core.Utils;
using BH.SDK.Models.Enums.Controls;
using BH.SDK.Models.Enums.Controls.Modes;
using BH.SDK.Models.SettingGroups.Controls;
using Unity.Mathematics;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace BH.Services.Shared.Controls.Drivers
{
    // All three modes are reasonable defaults. Sticks are read UNPROCESSED and shaped here. Every button but
    // Start (pause) and Select dashes, East included, so the game screen ignores a pad's Cancel.

    /// <summary>
    /// A gamepad's sticks and buttons.
    /// </summary>
    public class GamepadDriver : IControlDriver
    {
        /// <summary> The buttons that dash: all of them but the two menu buttons. </summary>
        public const GamepadButtonMask DashButtons = (GamepadButtonMask)ushort.MaxValue
                                                     & ~(GamepadButtonMask.Start | GamepadButtonMask.Select);

        public ControlDevice Device => ControlDevice.Gamepad;

        public bool IsPresent => Gamepad.current != null;

        public void Dispose() { }
        public void Reset() { }

        public ControlSample Sample(in ControlContextData context)
        {
            var settings = context.Settings?.Gamepad;
            if (settings == null) return ControlSample.None;

            var gamepad = Gamepad.current;
            if (gamepad == null) return ControlSample.None;

            var dash = ControlBindings.WasPressed(DashButtons, gamepad);
            var value = ReadStick(settings, gamepad);

            return settings.Mode switch
            {
                GamepadControlMode.Absolute => ControlSample.FromAbsolute(math.clamp(value, -1f, 1f), dash),
                GamepadControlMode.Relative => ControlSample.FromDelta(value * context.DeltaTime, dash),
                _ => ControlSample.FromDirection(value, dash),
            };
        }

        private static float2 ReadStick(GamepadControlsSettings settings, Gamepad gamepad)
        {
            var value = settings.MotionStick switch
            {
                MotionStick.Left => Read(gamepad.leftStick),
                MotionStick.Right => Read(gamepad.rightStick),
                _ => Stronger(Read(gamepad.leftStick), Read(gamepad.rightStick)),
            };

            value = CursorResolver.ApplyDeadZone(value, settings.DeadZone);
            value = ControlInputMath.ApplyResponseCurve(value, settings.ResponseCurve);

            return CursorResolver.ApplyInvert(value, settings.InvertX, settings.InvertY);
        }

        // Unprocessed: the layout's stickDeadzone would stack with the player's DeadZone and rescale the
        // value.
        private static float2 Read(StickControl stick) => (float2)stick.ReadUnprocessedValue();

        /// <summary> Whichever stick is pushed further, so Both is "either one" rather than a sum - two
        /// half-pushed sticks must not add up to a full deflection in some third direction. </summary>
        private static float2 Stronger(float2 left, float2 right)
            => math.lengthsq(right) > math.lengthsq(left) ? right : left;
    }
}
