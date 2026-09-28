using System;
using BH.SDK.Models.Enums.Controls;
using BH.SDK.Models.Enums.Controls.Modes;
using BH.SDK.Models.SettingGroups;
using BH.SDK.Models.SettingGroups.Controls;
using BH.SDK.Services.Controls;

namespace BH.Core.Models.Controls
{
    // The platform half of the control system, and the only place a per-platform decision is written
    // down. Everything here is a pure function taking the platform as an ARGUMENT rather than reading
    // Application/SystemInfo inside, following LevelPlayerSettings.GetRenderScale(bool isMobile): that
    // is what makes the tables testable with no device attached and no editor running, which matters
    // because a wrong default here is invisible until someone launches the game on that platform.
    //
    // Two gates decide whether a device drives the avatar, and conflating them is the mistake to avoid:
    //
    //   Permitted  - static, per platform, and lives HERE. "A desktop does not offer a phone's gyro."
    //   Present    - runtime, per device, and lives in each driver's IsPresent. "No pad is plugged in."
    //
    // There was a third, per-scene one (may this device drive the menu, the editor, gameplay). It is gone:
    // these settings steer the AVATAR, and the menu and the level editor drive themselves through their
    // own pointer/focus/shortcut handling without ever consulting this tree.
    //
    // There is no ScriptableObject behind any of this on purpose. These are not values an artist tunes
    // per project - they are the shipped defaults of one game, they must exist before any asset is
    // loaded (the very first settings file is built from them), and an asset that failed to load would
    // leave the player with no way to move at all.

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
        // THE GYRO IS OFF EVERYWHERE, INCLUDING ON THE PHONE THAT HAS ONE, and it is the one device
        // whose default had to be reversed rather than tuned. Three of its properties compound into a
        // device that takes over without being asked:
        //
        //   - it reports a DIRECTION every frame, so any tilt past its dead zone counts as real input
        //     and ControlDeviceResolver hands it the lead on recency - and a phone held in two hands
        //     is never still, so it wins that contest against a thumb that is only sometimes down;
        //   - its rest is the phone lying flat, so a phone held up at a comfortable angle reads as a
        //     constant deflection until the player tilts it level - fine for a player who chose tilt,
        //     a surprise for one who did not;
        //   - its default dash is GyroDashSource.AnyScreenTap, so while it leads, every tap anywhere
        //     on the screen is a dash - including the taps meant for the editor's own viewport.
        //
        // The editor is where that is worst, since the preview avatar shares this exact stack and an
        // author holding a phone tilts it constantly. Tilt steering is still a real control scheme
        // and every one of these numbers is settable; what it is not is something to be opted OUT of.
        public static bool GetDefaultActive(PlatformKind kind, ControlDevice device)
        {
            if (!IsPermitted(kind, device)) return false;

            return device switch
            {
                ControlDevice.DeviceGyro => false,
                _ => true,
            };
        }

        // Builds the settings a device gets when it has none - the "platform defaults" everything else
        // in this file exists for. It starts from the SDK's own neutral defaults and only overrides what
        // is genuinely a platform decision (activity, mode), so a field added to a group later
        // keeps its authored default here without this method being touched.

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

        // The one place the shared ControlMode is written back into a device's own mode enum. Their
        // values line up at 0/1/2 by design (see ControlMode), so this is a cast per group rather than
        // six switches - but it is a cast that must stay in ONE place, since a device that later drops a
        // mode makes exactly this call illegal for that device and nowhere else.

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