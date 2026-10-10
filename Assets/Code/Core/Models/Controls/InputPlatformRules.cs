using System;
using BH.SDK.Models.Enums.Controls;
using BH.SDK.Models.Enums.Controls.Modes;
using BH.SDK.Models.SettingGroups;
using BH.SDK.Models.SettingGroups.Controls;
using BH.SDK.Services.Controls;

namespace BH.Core.Models.Controls
{
    // The only place a per-platform decision is written down: pure functions taking the platform as an
    // ARGUMENT (testable with no device). Two gates: Permitted (static, HERE) and Present (runtime, in each
    // driver's IsPresent). No ScriptableObject: these must exist before any asset loads. CONTROLS_HISTORY.md

    /// <summary>
    /// What each platform permits, prioritizes and defaults to, plus the builder for a fresh
    /// platform-shaped <see cref="ControlsSettings"/>.
    /// </summary>
    public static class InputPlatformRules
    {
        /// <summary> Which platform class the running build belongs to. Takes the decision as an
        /// argument - callers pass Application.isMobilePlatform, tests pass either. </summary>
        public static PlatformKind Resolve(bool isMobile) => isMobile ? PlatformKind.Mobile : PlatformKind.Desktop;

        /// <summary> Devices this platform allows at all. A device outside the mask is shown disabled in
        /// the UI and never resolved, whatever the settings say. </summary>
        public static ControlDeviceMask GetPermitted(PlatformKind kind) => kind switch
        {
            // Touchscreen stays permitted for Surface-class tablets; DeviceGyro does not, since a
            // desktop that reports a motion sensor is a laptop lid being closed, not an input device.
            PlatformKind.Desktop => ControlDeviceMask.KeyboardMouse | ControlDeviceMask.Touchscreen
                                                                    | ControlDeviceMask.Gamepad,

            // KeyboardMouse stays permitted: an Android device with a mouse or a keyboard attached is
            // ordinary, and a phone without one simply reports the device as not present.
            PlatformKind.Mobile => ControlDeviceMask.All,

            // A console has a pad and nothing else guaranteed.
            PlatformKind.Console => ControlDeviceMask.Gamepad,

            // Controllers are not modelled yet; a pad is the one thing that certainly works.
            PlatformKind.XR => ControlDeviceMask.Gamepad,

            _ => ControlDeviceMask.All,
        };

        public static bool IsPermitted(PlatformKind kind, ControlDevice device) => GetPermitted(kind).Has(device);

        /// <summary> The platform's own device order: which device is picked at startup, which wins when
        /// two were used equally recently, and the order the Controls tab lists them in. It is not a
        /// setting - the player chooses nothing here beyond which devices are active. Always a full
        /// permutation. </summary>
        public static ControlDevice[] GetDefaultPriority(PlatformKind kind) => kind switch
        {
            PlatformKind.Desktop => new[]
            {
                ControlDevice.KeyboardMouse,
                ControlDevice.Gamepad,
                ControlDevice.Touchscreen,
                ControlDevice.DeviceGyro,
            },
            PlatformKind.Mobile => new[]
            {
                ControlDevice.Touchscreen,
                ControlDevice.DeviceGyro,
                ControlDevice.Gamepad,
                ControlDevice.KeyboardMouse,
            },
            PlatformKind.Console => new[]
            {
                ControlDevice.Gamepad,
                ControlDevice.KeyboardMouse,
                ControlDevice.Touchscreen,
                ControlDevice.DeviceGyro,
            },
            PlatformKind.XR => new[]
            {
                ControlDevice.Gamepad,
                ControlDevice.KeyboardMouse,
                ControlDevice.Touchscreen,
                ControlDevice.DeviceGyro,
            },
            _ => (ControlDevice[])ControlDeviceCatalog.Devices.Clone(),
        };

        /// <summary> The mode a device starts in on this platform. Every answer is one the device's own
        /// catalog entry supports - InputPlatformRulesTests pins that. </summary>
        public static ControlMode GetDefaultMode(PlatformKind kind, ControlDevice device) => device switch
        {
            // Following the mouse is what a player of this genre expects on a desktop; on a phone with a
            // mouse attached the pointer is a bonus rather than the plan, so it stays a direction there.
            ControlDevice.KeyboardMouse => kind == PlatformKind.Desktop ? ControlMode.Absolute : ControlMode.Direction,

            // Dragging anywhere beats an absolute finger: the thumb never covers the avatar it is
            // steering, which is the whole reason mobile defaults to Relative rather than Absolute.
            ControlDevice.Touchscreen => ControlMode.Relative,

            ControlDevice.Gamepad => ControlMode.Direction,
            ControlDevice.DeviceGyro => ControlMode.Direction,

            _ => ControlMode.Direction,
        };

        /// <summary> Whether a device is active out of the box. Permitted but inactive is a real state:
        /// a desktop lists the pad's gyro so a player can turn it on, without a stray tilt taking over
        /// on a machine nobody meant to steer that way. </summary>
        // The gyro is off EVERYWHERE, the phone that has one included: it reports a direction every frame
        // (wins the recency contest), rests flat, and its default dash is any screen tap.
        // Docs/Issues/CONTROLS_HISTORY.md
        public static bool GetDefaultActive(PlatformKind kind, ControlDevice device)
        {
            if (!IsPermitted(kind, device)) return false;

            return device switch
            {
                ControlDevice.DeviceGyro => false,
                _ => true,
            };
        }

        // The platform defaults: starts from the SDK's neutral defaults and overrides only activity and mode,
        // so a field added to a group later keeps its authored default.

        /// <summary> A fresh <see cref="ControlsSettings"/> shaped for one platform. </summary>
        public static ControlsSettings BuildDefaultControls(PlatformKind kind)
        {
            var settings = new ControlsSettings();
            ApplyDefaults(settings, kind);
            return settings;
        }

        /// <summary> Overwrites an existing tree's platform-decided fields in place, leaving every other
        /// authored value alone. Used by the "settings file is unusable" fallback. </summary>
        public static void ApplyDefaults(ControlsSettings settings, PlatformKind kind)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));

            foreach (var device in ControlDeviceCatalog.Devices)
            {
                var group = settings.GetDevice(device);
                group.Active = GetDefaultActive(kind, device);
                SetMode(group, GetDefaultMode(kind, device));
            }
        }

        // The one place the shared ControlMode is written back into a device's own enum (values line up at
        // 0/1/2): a cast per group, in ONE place, because a device dropping a mode makes only this call
        // illegal.

        /// <summary> Writes a shared mode into one device group's own mode enum. </summary>
        public static void SetMode(BaseDeviceControlsSettings group, ControlMode mode)
        {
            switch (group)
            {
                case KeyboardMouseControlsSettings keyboardMouse:
                    keyboardMouse.Mode = (KeyboardMouseControlMode)mode;
                    break;
                case TouchscreenControlsSettings touchscreen:
                    touchscreen.Mode = (TouchscreenControlMode)mode;
                    break;
                case GamepadControlsSettings gamepad:
                    gamepad.Mode = (GamepadControlMode)mode;
                    break;
                case DeviceGyroControlsSettings deviceGyro:
                    // The sensor dropped Relative (no absolute up), so that value has no member here.
                    deviceGyro.Mode = mode == ControlMode.Relative
                        ? DeviceGyroControlMode.Direction
                        : (DeviceGyroControlMode)mode;
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(group), group?.GetType().Name,
                        "Unknown control device group");
            }
        }
    }
}