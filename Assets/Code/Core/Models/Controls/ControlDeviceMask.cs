using System;
using BH.SDK.Models.Enums.Controls;

namespace BH.Core.Models.Controls
{
    // A set of devices used for one thing: what a platform PERMITS. Not in the SDK: permission belongs to the
    // running build, not the save format, and a stored answer would be wrong once the game ships on one more.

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
