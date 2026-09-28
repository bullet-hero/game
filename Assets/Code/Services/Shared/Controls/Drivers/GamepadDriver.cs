using BH.Core.Utils;
using BH.SDK.Models.Enums.Controls;
using BH.SDK.Models.Enums.Controls.Modes;
using BH.SDK.Models.SettingGroups.Controls;
using Unity.Mathematics;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace BH.Services.Shared.Controls.Drivers
{
    // A pad's sticks, and the only device whose three modes are all reasonable defaults for someone:
    // Direction is what a pad player expects, Absolute turns the stick into a small absolute pad (useful
    // for players who think in screen positions), and Relative makes it a trackball.
    //
    // The stick is read UNPROCESSED and shaped here: dead zone, response curve, inversion. Reading the
    // processed value would apply the layout's own stickDeadzone first, which stacks with the player's
    // setting and rescales what it lets through - see Read below. Everything downstream still treats the
    // result as [-1, 1] per axis, and Absolute clamps it to that.
    //
    // EVERY BUTTON BUT START AND SELECT DASHES, and none of that is a setting. Start pauses (GameView)
    // and Select is left free; everything else - faces, shoulders, triggers, stick clicks - is a dash,
    // so a pad handed to someone else dashes on whatever they reach for. East included: in play it is a
    // dash and nothing else, which is why the game screen ignores a pad's Cancel (it resolves to East).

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

        // Unprocessed, so the player's DeadZone above is the ONLY dead zone in play. ReadValue() applies
        // the layout's own stickDeadzone first, which both stacks with ours (a setting that reads as
        // doing nothing until it is large) and rescales what it passes through - so the number this
        // driver shapes is no longer the number the stick reported, and a pad resting at true zero is
        // the only case where the two agree.
        private static float2 Read(StickControl stick) => (float2)stick.ReadUnprocessedValue();

        /// <summary> Whichever stick is pushed further, so Both is "either one" rather than a sum - two
        /// half-pushed sticks must not add up to a full deflection in some third direction. </summary>
        private static float2 Stronger(float2 left, float2 right)
            => math.lengthsq(right) > math.lengthsq(left) ? right : left;
    }
}
