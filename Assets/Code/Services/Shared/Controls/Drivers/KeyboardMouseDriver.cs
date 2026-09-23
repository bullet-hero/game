using BH.Core.Utils;
using BH.SDK.Models.Enums.Controls;
using BH.SDK.Models.Enums.Controls.Modes;
using BH.SDK.Models.SettingGroups.Controls;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BH.Services.Shared.Controls.Drivers
{
    // Keyboard and mouse as one device, because they are never used apart: WASD is this device's
    // Direction mode and the mouse is its other two, and a player switching between them has not
    // switched device.
    //
    // BOTH cursor modes hold a button by default (RequireHold), and it is the same setting for both.
    // Steering permanently is the more obvious design and the worse one: the mouse is also how a player
    // reaches the pause button and every menu, so a permanent follow means the avatar chases the cursor
    // across the HUD. Holding makes "steer" an explicit act, and clearing the setting is one click for
    // players who want the other behaviour.
    //
    // Relative mode is Absolute with the mouse's MOVEMENT instead of its position: the player pushes the
    // in-world cursor around with the OS one, and the OS one stays visible and free. It deliberately does
    // NOT capture or hide the system cursor - a captured pointer cannot reach the pause button or any
    // menu, and hiding it makes a windowed player lose their mouse to the desktop. The cost is real and
    // accepted: the OS pointer stops at the screen edge and stops moving, so the in-world cursor stops
    // with it until the mouse comes back.
    //
    // That movement is measured as the difference between two POSITIONS, not read off Mouse.delta, and
    // the distinction is the whole contract of the mode: delta is the raw device movement, while the OS
    // shapes what the pointer actually does with it (acceleration, pointer speed, per-monitor DPI). Using
    // delta makes the in-world cursor and the arrow the player is watching drift apart at exactly the
    // rate those settings say, which is neither 1:1 nor anything a Sensitivity number can correct. A
    // position difference is by definition what the arrow did. It is only safe because nothing captures
    // the cursor any more - a locked pointer reports no position change at all.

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

        // Reads the shared InputSystem action asset directly rather than through KeybindingsService: this
        // driver is a root-lifetime singleton and that service is registered per screen scope, so holding
        // one instance of it would outlive the scope that owns it. Both resolve the same static asset
        // underneath, so the binding is identical either way.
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

        // Asked rather than stored, because the answer belongs to the screen currently up and this driver
        // outlives every one of them: a level editor takes the authored button for its own pointer work
        // and hands steering another (see ControlService.OverrideHoldButton). The double click is the same
        // button, or double-clicking to dash would land on a button that no longer steers.
        private static MouseButton HoldButton(KeyboardMouseControlsSettings settings,
            in ControlContextData context) => context.HoldButtonOverride ?? settings.HoldButton;

        // The one binding that makes the mouse a complete controller: the left button steers and this
        // one dashes, so a player needs no second hand at all. Read for EVERY mode rather than only
        // for the two cursor ones - a WASD player with a hand on the mouse is still entitled to it,
        // and the mouse is this device either way.
        //
        // A PURELY IN-GAME BINDING, and HoldButtonOverride is how that is known here. A screen that
        // moved steering onto another button did so because it owns the mouse - the level editor's
        // secondary button steers the preview avatar and opens the row menus - so a dash there would
        // fire on presses meant for something else entirely. The driver has no notion of which screen
        // is up and must not grow one; the override is already that fact, stated by the screen itself.
        //
        // Gated on the UI exactly like steering is, and for the same reason: a click that lands on the
        // pause button belongs to that button, and dashing on it would spend a dash the player never
        // asked for. The gate needs the pointer, which is why it is not folded into ControlBindings.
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

        // Two conditions, both about whether the player is asking to steer at all. The hold is whichever
        // button steers on this screen (see HoldButton); the UI check is the one nothing else can make -
        // a press that lands on a button belongs to that button, and without this the click that opens
        // the pause menu also drags the avatar onto the pause button.
        //
        // With a hold, the UI is asked ONCE, on the press, and the answer holds until release. Asking it
        // every frame made a held drag that crossed the pause button drop steering and show the arrow
        // for as long as the pointer sat on it - mid-level, with the avatar parked. A press that began
        // on the game stays a steer wherever it goes; one that began on the UI stays the UI's, even
        // once it is dragged off onto the game. Without a hold there is no press to ask at, so it
        // stays per frame.
        private bool IsSteering(KeyboardMouseControlsSettings settings, Mouse mouse,
            in ControlContextData context, float2 position)
        {
            if (!settings.RequireHold) return !context.IsOverUi(position);

            var button = HoldButton(settings, context);
            if (!ControlBindings.IsHeld(button, mouse))
            {
                _pressOverUi = false;
                return false;
            }

            if (ControlBindings.WasPressed(button, mouse))
                _pressOverUi = context.IsOverUi(position);

            return !_pressOverUi;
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