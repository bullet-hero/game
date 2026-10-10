using BH.Core.Utils;
using BH.SDK.Models.Enums.Controls;
using BH.SDK.Models.Enums.Controls.Modes;
using BH.SDK.Models.SettingGroups.Controls;
using BH.Shared.Logging;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace BH.Services.Shared.Controls.Drivers
{
    // Gravity only (GravitySensor, else Accelerometer), read against lying flat; GyroTiltMath is the mapping.
    // Sensors are disabled by default, so IsPresent must check enabled. The Input System already compensates
    // screen orientation (a build that turns it off is warned about once). CONTROLS_HISTORY.md section 15

    /// <summary>
    /// The device's own motion sensor: tilt away from lying flat, as a position or a direction.
    /// </summary>
    public class DeviceGyroDriver : IControlDriver
    {
        private float2 _smoothed;
        private bool _orientationWarned;

        private float _lastTapTime;

        public ControlDevice Device => ControlDevice.DeviceGyro;

        public bool IsPresent => (SystemInfo.supportsGyroscope || SystemInfo.supportsAccelerometer)
                                 && (GravitySensor.current != null || Accelerometer.current != null);

        public void Dispose() => DisableSensors();

        public void Reset()
        {
            _smoothed = float2.zero;
            _lastTapTime = 0f;
        }

        public ControlSample Sample(in ControlContextData context)
        {
            var settings = context.Settings?.DeviceGyro;
            if (settings == null) return ControlSample.None;
            if (!IsPresent) return ControlSample.None;

            EnableSensors();
            WarnIfUncompensated();

            var dash = ResolveDash(settings);
            var mode = settings.Mode == DeviceGyroControlMode.Absolute ? ControlMode.Absolute : ControlMode.Direction;

            return SampleTilt(settings, context, dash, mode);
        }

        private ControlSample SampleTilt(DeviceGyroControlsSettings settings, in ControlContextData context,
            bool dash, ControlMode mode)
        {
            if (!TryReadGravity(out var gravity)) return ControlSample.Idle(mode, dash);

            var value = GyroTiltMath.Tilt(gravity, settings.Sensitivity);
            value = Smooth(value, settings, context);
            value = CursorResolver.ApplyDeadZone(value, settings.DeadZone);
            value = CursorResolver.ApplyInvert(value, settings.InvertX, settings.InvertY);

            return mode == ControlMode.Absolute
                ? ControlSample.FromAbsolute(value, dash)
                : ControlSample.FromDirection(value, dash);
        }

        // Smoothing runs BEFORE the dead zone (a tremor must be averaged while whole); only this driver reads
        // it.
        private float2 Smooth(float2 value, DeviceGyroControlsSettings settings,
            in ControlContextData context)
        {
            _smoothed = CursorResolver.Smooth(_smoothed, value, settings.Smoothing, context.DeltaTime);
            return _smoothed;
        }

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

        private void WarnIfUncompensated()
        {
            if (_orientationWarned || InputSystem.settings == null) return;
            if (InputSystem.settings.compensateForScreenOrientation) return;

            _orientationWarned = true;
            BHLogger.LogWarning<DeviceGyroDriver>(
                "InputSettings.compensateForScreenOrientation is off: tilt will not follow screen rotation");
        }

        private static void EnableSensors()
        {
            if (GravitySensor.current != null && !GravitySensor.current.enabled)
                InputSystem.EnableDevice(GravitySensor.current);

            if (GravitySensor.current == null && Accelerometer.current != null && !Accelerometer.current.enabled)
                InputSystem.EnableDevice(Accelerometer.current);
        }

        private static void DisableSensors()
        {
            if (GravitySensor.current != null && GravitySensor.current.enabled)
                InputSystem.DisableDevice(GravitySensor.current);

            if (Accelerometer.current != null && Accelerometer.current.enabled)
                InputSystem.DisableDevice(Accelerometer.current);
        }
    }
}