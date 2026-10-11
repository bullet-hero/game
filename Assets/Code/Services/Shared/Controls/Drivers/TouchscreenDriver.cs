using System.Collections.Generic;
using BH.Core.Utils;
using BH.SDK.Models.Enums.Controls;
using BH.SDK.Models.Enums.Controls.Modes;
using BH.SDK.Models.SettingGroups.Controls;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace BH.Services.Shared.Controls.Drivers
{
    // Three gestures: Relative (drag anywhere; default, the thumb never covers the avatar), Absolute (finger
    // IS the cursor, offset by FingerOffset), Direction (an on-screen stick computed HERE, drawn by the
    // view). Dash defaults to a second finger anywhere: no play area spent.

    /// <summary>
    /// The device's own touchscreen: drag, finger-as-cursor, or an on-screen stick.
    /// </summary>
    public class TouchscreenDriver : IControlDriver
    {
        private int _moveFingerId = -1;
        private int _stickFingerId = -1;
        private int _stickTouchId = -1;

        // The touch the UI answer below belongs to, by touchId rather than finger index: a finger index
        // is a slot the next finger down reuses, a touchId is one gesture.
        private int _uiCheckedTouchId = -1;
        private bool _moveBeganOverUi;
        private float2 _stickOrigin;
        private bool _hasStickOrigin;

        private float _lastTapTime;
        private float2 _lastTapPosition;

        public ControlDevice Device => ControlDevice.Touchscreen;

        public bool IsPresent => Touchscreen.current != null;

        public void Dispose()
        {
        }

        public void Reset()
        {
            _moveFingerId = -1;
            _stickFingerId = -1;
            _stickTouchId = -1;
            _uiCheckedTouchId = -1;
            _moveBeganOverUi = false;
            _hasStickOrigin = false;
            _lastTapTime = 0f;
            _lastTapPosition = default;
        }

        // Published, not recomputed by the view: the dynamic origin is the finger's down point, only seen
        // here.

        /// <summary> Where the stick is centred right now, in screen fractions, while one is held. </summary>
        public bool TryGetStickOrigin(out float2 originFraction)
        {
            originFraction = _stickOrigin;
            return _hasStickOrigin;
        }

        public ControlSample Sample(in ControlContextData context)
        {
            var settings = context.Settings?.Touchscreen;
            if (settings == null) return ControlSample.None;
            if (Touchscreen.current == null) return ControlSample.None;

            // EnhancedTouch is what makes per-finger tracking possible at all; without it a second
            // finger is invisible and the dash gesture silently never fires. RootEntryPoint enables it.
            if (!EnhancedTouchSupport.enabled) return ControlSample.None;

            var touches = Touch.activeTouches;
            var dash = ResolveDash(settings, touches, context);

            return settings.Mode switch
            {
                TouchscreenControlMode.Absolute => SampleAbsolute(settings, touches, context, dash),
                TouchscreenControlMode.Relative => SampleRelative(settings, touches, context, dash),
                _ => SampleDirection(settings, touches, context, dash),
            };
        }

        private ControlSample SampleAbsolute(TouchscreenControlsSettings settings,
            IReadOnlyList<Touch> touches, in ControlContextData context, bool dash)
        {
            if (!TryGetMoveTouch(touches, out var touch)) return ControlSample.Idle(ControlMode.Absolute, dash);

            // A finger that came down on a button belongs to that button - same rule the mouse follows,
            // see ControlPointerGuard and MoveBeganOverUi.
            if (MoveBeganOverUi(touch, context) || context.SteeringBlocked)
                return ControlSample.Idle(ControlMode.Absolute, dash);

            var normalized = ControlInputMath.ScreenToNormalized((float2)touch.screenPosition);
            normalized += new float2(settings.FingerOffsetX, settings.FingerOffsetY);
            normalized = CursorResolver.ApplyInvert(normalized, settings.InvertX, settings.InvertY);

            return ControlSample.FromAbsolute(math.clamp(normalized, -1f, 1f), dash);
        }

        private ControlSample SampleRelative(TouchscreenControlsSettings settings,
            IReadOnlyList<Touch> touches, in ControlContextData context, bool dash)
        {
            if (!TryGetMoveTouch(touches, out var touch)) return ControlSample.Idle(ControlMode.Relative, dash);

            if (MoveBeganOverUi(touch, context) || context.SteeringBlocked)
                return ControlSample.Idle(ControlMode.Relative, dash);

            var delta = ControlInputMath.PixelDeltaToNormalized((float2)touch.delta);
            delta = CursorResolver.ApplyInvert(delta, settings.InvertX, settings.InvertY);

            return ControlSample.FromDelta(delta, dash);
        }

        private ControlSample SampleDirection(TouchscreenControlsSettings settings,
            IReadOnlyList<Touch> touches, in ControlContextData context, bool dash)
        {
            var aspect = CameraMath.GetRealAspect();
            var stickRect = OnScreenLayout.GetRect(settings.JoystickAnchor, settings.JoystickSize,
                settings.Handedness, aspect);

            if (!TryGetStickTouch(touches, stickRect, settings, out var touch))
            {
                _hasStickOrigin = false;
                return ControlSample.Idle(ControlMode.Direction, dash);
            }

            // The origin is the finger's OWN down point, never the first sampled position (the travel in
            // between would be baked into the deflection). Recomputed every frame, not latched.
            _stickOrigin = settings.JoystickDynamicOrigin
                ? ControlInputMath.ScreenToFraction((float2)touch.startScreenPosition)
                : OnScreenLayout.Center(stickRect);
            _hasStickOrigin = true;

            var position = ControlInputMath.ScreenToFraction((float2)touch.screenPosition);

            var direction = TouchStickMath.Deflection(position, _stickOrigin,
                CameraMath.GetScreenRealSize(), settings.JoystickTravel);

            direction = CursorResolver.ApplyDeadZone(direction, settings.DeadZone);
            direction = CursorResolver.ApplyInvert(direction, settings.InvertX, settings.InvertY);

            return ControlSample.FromDirection(direction, dash);
        }

        // Asked ONCE per gesture, where the finger came down (KeyboardMouseDriver.IsSteering's rule).
        private bool MoveBeganOverUi(Touch touch, in ControlContextData context)
        {
            if (touch.touchId == _uiCheckedTouchId) return _moveBeganOverUi;

            // A finger that comes down while steering is blocked is dead until lifted, like one on the UI.
            _uiCheckedTouchId = touch.touchId;
            _moveBeganOverUi = context.SteeringBlocked || context.IsOverUi((float2)touch.startScreenPosition);
            return _moveBeganOverUi;
        }

        // Asked live of the touches still on the glass, by touchId, rather than read off the two finger
        // ids: those are only cleared on the next sample, and a finger index is a slot the next finger
        // reuses - a stale id would make a menu tap look like a steer.

        /// <summary> Whether a finger that came down on the GAME is steering right now: the move finger
        /// of a gesture that did not begin on the UI, or the stick finger. What makes another finger a
        /// second-finger dash rather than a press on the UI (ControlService). </summary>
        public bool HoldsSteeringFinger()
        {
            if (!EnhancedTouchSupport.enabled) return false;

            foreach (var touch in Touch.activeTouches)
            {
                if (touch.finger == null) continue;
                if (touch.phase is UnityEngine.InputSystem.TouchPhase.Ended
                    or UnityEngine.InputSystem.TouchPhase.Canceled) continue;

                if (touch.touchId == _stickTouchId) return true;
                if (touch.touchId == _uiCheckedTouchId && touch.finger.index == _moveFingerId
                                                       && !_moveBeganOverUi) return true;
            }

            return false;
        }

        // The move finger is the FIRST one that is not on an on-screen control, and it is remembered by
        // id: picking "touches[0]" instead would hand movement to whichever finger the OS happened to
        // list first, so a dash tap in Relative mode would jerk the cursor to the second finger.
        private bool TryGetMoveTouch(IReadOnlyList<Touch> touches, out Touch result)
        {
            result = default;

            foreach (var touch in touches)
            {
                if (touch.finger == null) continue;
                if (touch.finger.index != _moveFingerId) continue;
                if (touch.phase is UnityEngine.InputSystem.TouchPhase.Ended
                    or UnityEngine.InputSystem.TouchPhase.Canceled) break;

                result = touch;
                return true;
            }

            foreach (var touch in touches)
            {
                if (touch.finger == null) continue;
                if (touch.phase is UnityEngine.InputSystem.TouchPhase.Ended
                    or UnityEngine.InputSystem.TouchPhase.Canceled) continue;

                _moveFingerId = touch.finger.index;
                result = touch;
                return true;
            }

            _moveFingerId = -1;
            return false;
        }

        // Remembered by id: a second finger on the same half must not take the stick over mid-gesture.
        private bool TryGetStickTouch(IReadOnlyList<Touch> touches, Rect stickRect,
            TouchscreenControlsSettings settings, out Touch result)
        {
            result = default;

            foreach (var touch in touches)
            {
                if (touch.finger == null) continue;
                if (touch.finger.index != _stickFingerId) continue;
                if (touch.phase is UnityEngine.InputSystem.TouchPhase.Ended
                    or UnityEngine.InputSystem.TouchPhase.Canceled) break;

                result = touch;
                return true;
            }

            foreach (var touch in touches)
            {
                if (touch.finger == null) continue;
                if (touch.phase is UnityEngine.InputSystem.TouchPhase.Ended
                    or UnityEngine.InputSystem.TouchPhase.Canceled) continue;

                // A dynamic-origin stick accepts a touch anywhere on its own half of the screen, since
                // the point of a dynamic origin is that a thumb does not have to find the widget.
                var start = ControlInputMath.ScreenToFraction((float2)touch.startScreenPosition);
                var accepted = settings.JoystickDynamicOrigin
                    ? IsOnStickSide(start, settings)
                    : OnScreenLayout.Contains(stickRect, start);

                if (!accepted) continue;

                _stickFingerId = touch.finger.index;
                _stickTouchId = touch.touchId;
                result = touch;
                return true;
            }

            _stickFingerId = -1;
            _stickTouchId = -1;
            return false;
        }

        private static bool IsOnStickSide(float2 startFraction, TouchscreenControlsSettings settings)
        {
            var anchor = OnScreenLayout.Mirror(settings.JoystickAnchor, settings.Handedness);
            var horizontal = OnScreenLayout.HorizontalOf(anchor);

            return horizontal switch
            {
                -1 => startFraction.x <= 0.5f,
                1 => startFraction.x >= 0.5f,
                _ => true,
            };
        }

        private bool ResolveDash(TouchscreenControlsSettings settings, IReadOnlyList<Touch> touches,
            in ControlContextData context)
        {
            var dash = false;

            foreach (var touch in touches)
            {
                if (touch.finger == null) continue;

                var position = ControlInputMath.ScreenToFraction((float2)touch.screenPosition);

                if (touch.phase == UnityEngine.InputSystem.TouchPhase.Began)
                {
                    if (settings.DashOnSecondFinger && touches.Count > 1 && touch.finger.index != _moveFingerId)
                        dash = true;

                    // The dash button is only drawn in Direction mode - the other two modes have the
                    // whole screen free for gestures, so a button there would cover play area for
                    // nothing.
                    if (settings.Mode == TouchscreenControlMode.Direction && HitsDashButton(settings, position))
                        dash = true;

                    continue;
                }

                if (settings.DashOnDoubleTap && IsTapRelease(settings, touch)
                                             && ConsumeDoubleTap(settings, position))
                    dash = true;
            }

            return dash;
        }

        // A tap is a RELEASE, never a press: a press made the second stroke of "drag, lift, drag" a dash.
        private static bool IsTapRelease(TouchscreenControlsSettings settings, Touch touch)
        {
            if (touch.phase != UnityEngine.InputSystem.TouchPhase.Ended) return false;

            var start = ControlInputMath.ScreenToFraction((float2)touch.startScreenPosition);
            var end = ControlInputMath.ScreenToFraction((float2)touch.screenPosition);

            // Measured against the finger's OWN start, not against the previous tap - the two
            // thresholds answer different questions, and this one is "was this stroke a tap at all".
            return math.length(end - start) <= settings.TapMaxTravel;
        }

        private bool ConsumeDoubleTap(TouchscreenControlsSettings settings, float2 position)
        {
            var now = Time.unscaledTime;

            var inTime = now - _lastTapTime <= settings.DoubleTapTime;
            var inPlace = math.length(position - _lastTapPosition) <= settings.TapMaxTravel;

            if (inTime && inPlace)
            {
                _lastTapTime = 0f;
                return true;
            }

            _lastTapTime = now;
            _lastTapPosition = position;
            return false;
        }

        private static bool HitsDashButton(TouchscreenControlsSettings settings, float2 position)
        {
            var rect = OnScreenLayout.GetRect(settings.DashButtonAnchor, settings.DashButtonSize,
                settings.Handedness, CameraMath.GetRealAspect());

            return OnScreenLayout.Contains(rect, position);
        }
    }
}