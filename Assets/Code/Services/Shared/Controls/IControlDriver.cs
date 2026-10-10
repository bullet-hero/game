using System;
using BH.SDK.Models.Enums.Controls;

namespace BH.Services.Shared.Controls
{
    // One per ControlDevice: reads hardware, reports a normalized sample. Decides nothing about who leads,
    // owns no cursor, never touches the avatar. IsPresent is asked every frame (a pad is unplugged
    // mid-level).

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
