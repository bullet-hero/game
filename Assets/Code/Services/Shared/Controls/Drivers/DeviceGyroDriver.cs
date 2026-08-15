using BH.Core.Utils;
using BH.SDK.Models.Enums.Controls;
using BH.SDK.Models.Enums.Controls.Modes;
using BH.SDK.Models.SettingGroups.Controls;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using Gyroscope = UnityEngine.InputSystem.Gyroscope;

namespace BH.Services.Shared.Controls.Drivers
{
    // The phone's own motion sensor, and the only motion device that survived: a gamepad's gyro was
    // modelled once and removed, since the Input System exposes it on no layout it ships and reaching it
    // meant per-brand HID work. This one is readable through ordinary sensor devices. Two of them back it,
    // because tilt and turn are different measurements:
    //
    //   GravitySensor  - where "down" is, in device space. That is an ABSOLUTE orientation and needs no
    //                    integration, so Absolute and Direction read it. Its one blind spot is yaw: a
    //                    phone rotated flat on a table has the same gravity vector throughout.
    //   Gyroscope      - angular velocity. Relative mode reads it, since a delta is exactly what it
    //                    reports and integrating gravity would drift.
    //
    // Sensors are disabled by default in the Input System and must be enabled explicitly, which is also
    // why IsPresent is not simply "the device exists": an unenabled sensor reports zeroes forever, which
    // looks exactly like a phone held perfectly still.
    //
    // Calibration is a RUNTIME offset, not a settings write: the driver captures where the player is
    // actually holding the device. TiltCenter stays what the player authored, and CalibrateOnStart
    // decides whether the offset is taken AUTOMATICALLY on the first sample of a session - it does not
    // decide whether an offset exists at all, or Recalibrate() would be a no-op for every player who
    // turned it off, which is exactly the player most likely to reach for it.
    //
    // Screen orientation is NOT compensated here, and must not be: the Input System already rotates
    // every sensor's values into screen space for us (InputSettings.compensateForScreenOrientation,
    // on by default, and this project ships no settings asset that turns it off). Doing it a second
    // time rotates twice, which on a rotated device looks exactly like a miswired sensor.

    /// <summary>
    /// The device's own motion sensor: tilt as position or direction, angular velocity as a delta.
    /// </summary>
    public class DeviceGyroDriver : IControlDriver
    {
        private float2 _calibration;
        private bool _calibrated;
        private bool _recalibrateRequested;

        private float2 _smoothed;

        private float _lastTapTime;

        public ControlDevice Device => ControlDevice.DeviceGyro;

        public bool IsPresent => SystemInfo.supportsGyroscope
                                 && (GravitySensor.current != null || Gyroscope.current != null
                                     || Accelerometer.current != null);

        public void Dispose() => DisableSensors();

        public void Reset()
        {
            _calibrated = false;
            _recalibrateRequested = false;
            _smoothed = float2.zero;
            _lastTapTime = 0f;
        }

        // Deferred to the next sample rather than read here: this is called from a button click, and the
        // sensor is only read inside Sample - taking the offset now would need a second read path with
        // its own null checks and its own axis mapping, for a value one frame older.

        /// <summary> Re-zeroes the neutral orientation to wherever the device is being held right now.
        /// Reached through ControlService.RecalibrateGyro. </summary>
        public void Recalibrate()
        {
            _recalibrateRequested = true;
            _smoothed = float2.zero;
        }

        public ControlSample Sample(in ControlContextData context)
        {
            var settings = context.Settings?.DeviceGyro;
            if (settings == null) return ControlSample.None;
            if (!IsPresent) return ControlSample.None;

            EnableSensors();

            var dash = ResolveDash(settings);

            return settings.Mode switch
            {
                DeviceGyroControlMode.Absolute => SampleTilt(settings, context, dash, ControlMode.Absolute),
                DeviceGyroControlMode.Relative => SampleAngularVelocity(settings, context, dash),
                _ => SampleTilt(settings, context, dash, ControlMode.Direction),
            };
        }

        private ControlSample SampleTilt(DeviceGyroControlsSettings settings, in ControlContextData context,
            bool dash, ControlMode mode)
        {
            if (!TryReadGravity(out var gravity)) return ControlSample.Idle(mode, dash);

            var raw = MapAxes(gravity, settings.AxisMapping);

            if (_recalibrateRequested || (settings.CalibrateOnStart && !_calibrated))
            {
                _calibration = raw;
                _calibrated = true;
                _recalibrateRequested = false;
            }

            var centre = new float2(settings.TiltCenterX, settings.TiltCenterY);
            var tilt = raw - centre - (_calibrated ? _calibration : float2.zero);

            // Gravity components are the sine of the tilt angle, so the full-deflection point is the sine
            // of the player's own MaxTiltAngle rather than the angle itself.
            var span = math.max(math.sin(math.radians(settings.MaxTiltAngle)), math.EPSILON);

            var value = math.clamp(tilt / span, -1f, 1f);
            value = Smooth(value, settings, context);
            value = CursorResolver.ApplyDeadZone(value, settings.DeadZone);
            value = CursorResolver.ApplyInvert(value, settings.InvertX, settings.InvertY);

            return mode == ControlMode.Absolute
                ? ControlSample.FromAbsolute(value, dash)
                : ControlSample.FromDirection(value, dash);
        }

        private ControlSample SampleAngularVelocity(DeviceGyroControlsSettings settings,
            in ControlContextData context, bool dash)
        {
            var gyro = Gyroscope.current;
            if (gyro == null) return ControlSample.Idle(ControlMode.Relative, dash);

            var velocity = (float3)gyro.angularVelocity.ReadValue();
            var mapped = MapAxes(velocity, settings.AxisMapping);

            mapped = Smooth(mapped, settings, context);
            mapped = CursorResolver.ApplyDeadZone(mapped, settings.DeadZone);
            mapped = CursorResolver.ApplyInvert(mapped, settings.InvertX, settings.InvertY);

            // Radians per second into normalized camera units per frame: a full MaxTiltAngle sweep in one
            // second moves the cursor across one half of the camera, so the setting means the same thing
            // in both modes.
            var span = math.max(math.radians(settings.MaxTiltAngle), math.EPSILON);
            return ControlSample.FromDelta(mapped / span * context.DeltaTime, dash);
        }

        // Smoothing is applied BEFORE the dead zone, and this is the one device where the order is not
        // arbitrary: a hand tremor is a real signal the sensor reports faithfully, so it has to be
        // averaged away while it is still a whole value - a dead zone applied first only cuts the part
        // of it that happens to sit near centre, and lets the rest through as jitter.
        //
        // This is also the only driver reading Smoothing at all. The other three leave a settable field
        // doing nothing, which is worth fixing, but a stick and a mouse are held against a stop and do
        // not shake - the fix would be cosmetic there and is load-bearing here.
        private float2 Smooth(float2 value, DeviceGyroControlsSettings settings,
            in ControlContextData context)
        {
            _smoothed = CursorResolver.Smooth(_smoothed, value, settings.Smoothing, context.DeltaTime);
            return _smoothed;
        }

        // Gravity and angular velocity live in the same device axes, so one mapping serves both. The two
        // choices are what a device is being held LIKE: a phone lying flat rolls around its own long axis
        // (RollPitch), a device aimed like a pointer yaws (YawPitch), and the sensible default differs
        // per device - which is why the setting exists rather than a guess.
        private static float2 MapAxes(float3 value, GyroAxisMapping mapping) => mapping switch
        {
            GyroAxisMapping.YawPitch => new float2(-value.y, value.x),
            _ => new float2(value.x, -value.z),
        };

        private static bool TryReadGravity(out float3 gravity)
        {
            if (GravitySensor.current != null)
            {
                gravity = (float3)GravitySensor.current.gravity.ReadValue();
                return true;
            }

            if (Accelerometer.current != null)
            {
                // An accelerometer reports gravity plus whatever the player is doing to the phone; that is
                // noisier, and it is the fallback rather than the choice for exactly that reason.
                gravity = (float3)Accelerometer.current.acceleration.ReadValue();
                return true;
            }

            gravity = float3.zero;
            return false;
        }

        private bool ResolveDash(DeviceGyroControlsSettings settings)
        {
            if (!EnhancedTouchSupport.enabled || Touchscreen.current == null) return false;

            foreach (var touch in Touch.activeTouches)
            {
                if (touch.finger == null) continue;
                if (touch.phase != UnityEngine.InputSystem.TouchPhase.Began) continue;

                if (settings.DashSource == GyroDashSource.AnyScreenTap) return true;

                var position = ControlInputMath.ScreenToFraction((float2)touch.screenPosition);
                var rect = OnScreenLayout.GetRect(settings.DashButtonAnchor, settings.DashButtonSize,
                    Handedness.Right, CameraMath.GetRealAspect());

                if (OnScreenLayout.Contains(rect, position)) return true;
            }

            _lastTapTime = Time.unscaledTime;
            return false;
        }

        private static void EnableSensors()
        {
            if (GravitySensor.current != null && !GravitySensor.current.enabled)
                InputSystem.EnableDevice(GravitySensor.current);

            if (Gyroscope.current != null && !Gyroscope.current.enabled)
                InputSystem.EnableDevice(Gyroscope.current);

            if (GravitySensor.current == null && Accelerometer.current != null && !Accelerometer.current.enabled)
                InputSystem.EnableDevice(Accelerometer.current);
        }

        private static void DisableSensors()
        {
            if (GravitySensor.current != null && GravitySensor.current.enabled)
                InputSystem.DisableDevice(GravitySensor.current);

            if (Gyroscope.current != null && Gyroscope.current.enabled)
                InputSystem.DisableDevice(Gyroscope.current);

            if (Accelerometer.current != null && Accelerometer.current.enabled)
                InputSystem.DisableDevice(Accelerometer.current);
        }
    }
}
