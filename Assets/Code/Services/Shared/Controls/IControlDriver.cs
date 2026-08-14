using System;
using BH.SDK.Models.Enums.Controls;

namespace BH.Services.Shared.Controls
{
    // One implementation per ControlDevice, and the interface is deliberately this small: a driver reads
    // hardware and reports a normalized sample. It decides nothing about who is in charge (the resolver
    // does), owns no cursor (CursorResolver and ControlService do), and never touches the avatar.
    //
    // IsPresent is the third gate - the runtime one. It answers "can this device be read right now":
    // no pad plugged in, no gyro in the phone, no touchpad position exposed by the input backend. It is
    // asked every frame rather than cached, since a pad is unplugged mid-level and a sensor can fail.

    /// <summary>
    /// One input device, read once per frame into a <see cref="ControlSample"/>.
    /// </summary>
    public interface IControlDriver : IDisposable
    {
        ControlDevice Device { get; }

        /// <summary>Whether the hardware behind this driver is usable right now.</summary>
        bool IsPresent { get; }

        /// <summary>Reads one frame. Returns <see cref="ControlSample.None"/> when there is nothing to
        /// report - which is different from a zero sample, see that field's own comment.</summary>
        ControlSample Sample(in ControlContextData context);

        /// <summary>Drops whatever per-session state the driver accumulated: a held button, a drag
        /// origin, a gyro's calibration. Called when the driver stops being the leading one, and when a
        /// level starts.</summary>
        void Reset();
    }
}
