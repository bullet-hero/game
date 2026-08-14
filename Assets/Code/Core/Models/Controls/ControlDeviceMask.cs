using System;
using BH.SDK.Models.Enums.Controls;

namespace BH.Core.Models.Controls
{
    // A set of devices, used for exactly one thing: what a platform PERMITS. It lives here rather than
    // in the SDK because permission is a property of the running build, not of the save format - a file
    // never states which devices a platform allows, and a stored answer would be wrong the moment the
    // game shipped on one more platform.

    /// <summary>
    /// A set of <see cref="ControlDevice"/>s. Never serialized.
    /// </summary>
    [Flags]
    public enum ControlDeviceMask : byte
    {
        None = 0,

        KeyboardMouse = 1 << (int)ControlDevice.KeyboardMouse,
        Touchscreen = 1 << (int)ControlDevice.Touchscreen,
        Gamepad = 1 << (int)ControlDevice.Gamepad,
        DeviceGyro = 1 << (int)ControlDevice.DeviceGyro,

        All = KeyboardMouse | Touchscreen | Gamepad | DeviceGyro,
    }

    public static class ControlDeviceMaskExtensions
    {
        public static ControlDeviceMask ToMask(this ControlDevice device) => (ControlDeviceMask)(1 << (int)device);
        public static bool Has(this ControlDeviceMask mask, ControlDevice device) => (mask & device.ToMask()) != 0;
    }
}
