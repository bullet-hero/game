using BH.Core.Utils;
using BH.SDK.Models.Enums.Controls;
using BH.SDK.Models.Enums.Controls.Modes;
using BH.SDK.Models.SettingGroups.Controls;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BH.Services.Shared.Controls.Drivers
{
    // One device: WASD is Direction, the mouse the other two. Both cursor modes hold a button by default.
    // Relative is a difference of two POSITIONS, never Mouse.delta (the OS shapes the arrow), and never
    // captures or hides the OS cursor. CONTROLS_HISTORY.md section 15

    /// <summary>
    /// Mouse and keyboard: mouse position, mouse delta, or WASD.
    /// </summary>
    public class KeyboardMouseDriver : IControlDriver
    {
        private readonly InputAction _moveAction;

        private float _lastClickTime;

        private float2 _lastPosition;
        private bool _hasLastPosition;
        private bool _cursorVisible = true;

        // Where the current hold began, read off the hardware and deliberately NOT cleared by Reset: it
        // describes a physical press still in progress, which a level start or a device switch does
        // not end (see IsSteering).
        private bool _pressOverUi;

        public ControlDevice Device => ControlDevice.KeyboardMouse;

        // A keyboard alone is enough: Direction mode needs no mouse, and a desktop without a keyboard is
        // not a case worth a special state.
        public bool IsPresent => Keyboard.current != null || Mouse.current != null;

        // Reads the shared action asset directly: this driver is root-lifetime, KeybindingsService was
        // per-scope.
        public KeyboardMouseDriver()
        {
            _moveAction = InputSystem.actions != null ? InputSystem.actions.FindAction("Move") : null;
        }

        public void Dispose() => ShowCursor(true);

        public void Reset()
        {
            _lastClickTime = 0f;
            _hasLastPosition = false;

            // A driver that stops leading stops steering, and a hidden arrow with nothing hiding it is
            // how a player loses their mouse.
            ShowCursor(true);
        }

        public ControlSample Sample(in ControlContextData context)
        {
            var settings = context.Settings?.KeyboardMouse;
            if (settings == null) return ControlSample.None;

            var mouse = Mouse.current;
            // Minus whatever this screen claimed - the editor's Space is its play/pause shortcut and must
            // not also dash, without the player's own binding changing anywhere.
            var dash = ControlBindings.WasPressed(settings.DashKeys & ~context.ClaimedKeys);
            dash |= ReadButtonDash(settings, mouse, context);

            var sample = settings.Mode switch
            {
                KeyboardMouseControlMode.Absolute => SampleAbsolute(settings, mouse, context, dash),
                KeyboardMouseControlMode.Relative => SampleRelative(settings, mouse, context, dash),
                _ => SampleDirection(settings, dash),
            };

            ApplyCursorVisibility(settings, sample);
            return sample;
        }

        private ControlSample SampleAbsolute(KeyboardMouseControlsSettings settings, Mouse mouse,
            in ControlContextData context, bool dash)
        {
            if (mouse == null) return ControlSample.None;

            dash |= settings.DashOnDoubleClick && ConsumeDoubleClick(settings, mouse, context);

            var position = (float2)mouse.position.ReadValue();

            if (!IsSteering(settings, mouse, context, position))
                return ControlSample.Idle(ControlMode.Absolute, dash);

            var normalized = ControlInputMath.ScreenToNormalized(position);
            normalized = CursorResolver.ApplyInvert(normalized, settings.InvertX, settings.InvertY);

            return ControlSample.FromAbsolute(math.clamp(normalized, -1f, 1f), dash);
        }

        private ControlSample SampleRelative(KeyboardMouseControlsSettings settings, Mouse mouse,
            in ControlContextData context, bool dash)
        {
            if (mouse == null) return ControlSample.None;

            dash |= settings.DashOnDoubleClick && ConsumeDoubleClick(settings, mouse, context);

            var position = (float2)mouse.position.ReadValue();

            // Dropped whenever this frame does not steer, so the first frame that does measures against
            // where the pointer is THEN - otherwise letting go, moving across the screen and pressing
            // again would arrive as one huge delta and throw the cursor across the level.
            if (!IsSteering(settings, mouse, context, position))
            {
                _hasLastPosition = false;
                return ControlSample.Idle(ControlMode.Relative, dash);
            }

            var deltaPixels = _hasLastPosition ? position - _lastPosition : float2.zero;

            _lastPosition = position;
            _hasLastPosition = true;

            var delta = ControlInputMath.PixelDeltaToNormalized(deltaPixels);
            delta = CursorResolver.ApplyInvert(delta, settings.InvertX, settings.InvertY);

            return ControlSample.FromDelta(delta, dash);
        }

        private ControlSample SampleDirection(KeyboardMouseControlsSettings settings, bool dash)
        {
            if (_moveAction == null) return ControlSample.Idle(ControlMode.Direction, dash);

            var raw = (float2)_moveAction.ReadValue<Vector2>();
            var direction = CursorResolver.ApplyDeadZone(raw, settings.DeadZone);
            direction = CursorResolver.ApplyInvert(direction, settings.InvertX, settings.InvertY);

            return ControlSample.FromDirection(direction, dash);
        }

        // Asked, not stored: the screen up owns the answer (ControlService.OverrideHoldButton). Double click
        // too.
        private static MouseButton HoldButton(KeyboardMouseControlsSettings settings,
            in ControlContextData context) => context.HoldButtonOverride ?? settings.HoldButton;

        // The mouse alone is a complete controller. Read in EVERY mode, UI-gated like steering, and in-game
        // only: HoldButtonOverride (the editor owns the mouse) is how this driver knows. CONTROLS_HISTORY.md
        // section 15
        private static bool ReadButtonDash(KeyboardMouseControlsSettings settings, Mouse mouse,
            in ControlContextData context)
        {
            if (mouse == null || settings.DashButton == MouseButton.None) return false;
            if (context.HoldButtonOverride.HasValue) return false;
            if (!ControlBindings.WasPressed(settings.DashButton, mouse)) return false;

            return !context.IsOverUi((float2)mouse.position.ReadValue());
        }

        private bool ConsumeDoubleClick(KeyboardMouseControlsSettings settings, Mouse mouse,
            in ControlContextData context)
        {
            if (!ControlBindings.WasPressed(HoldButton(settings, context), mouse)) return false;

            var now = Time.unscaledTime;
            var isDouble = now - _lastClickTime <= settings.DoubleClickTime;

            // Zeroed on a hit so a triple click is one dash plus one click, not two dashes.
            _lastClickTime = isDouble ? 0f : now;
            return isDouble;
        }

        // The UI is asked ONCE, on the press, and the answer holds until release; with no hold it stays per
        // frame.
        private bool IsSteering(KeyboardMouseControlsSettings settings, Mouse mouse,
            in ControlContextData context, float2 position)
        {
            if (!settings.RequireHold) return !context.SteeringBlocked && !context.IsOverUi(position);

            var button = HoldButton(settings, context);
            if (!ControlBindings.IsHeld(button, mouse))
            {
                _pressOverUi = false;
                return false;
            }

            // A press made while steering is blocked is dead until released, exactly like one on the UI.
            if (ControlBindings.WasPressed(button, mouse))
                _pressOverUi = context.SteeringBlocked || context.IsOverUi(position);

            return !_pressOverUi && !context.SteeringBlocked;
        }

        // Visibility only, never lockState: a hidden arrow is still where the player left it and comes
        // straight back on release, while a captured one cannot reach a menu at all (see the header).
        private void ApplyCursorVisibility(KeyboardMouseControlsSettings settings, in ControlSample sample)
        {
            var steering = sample.Valid && sample.HasPayload;
            var hide = steering && sample.Mode switch
            {
                ControlMode.Absolute => settings.CursorHideAbsolute,
                ControlMode.Relative => settings.CursorHideRelative,
                _ => false,
            };

            ShowCursor(!hide);
        }

        private void ShowCursor(bool visible)
        {
            if (visible == _cursorVisible) return;

            _cursorVisible = visible;
            Cursor.visible = visible;
        }
    }
}