namespace BH.Core.Models.Controls
{
    // Coarser than an OS enum: what changes the defaults is how the machine is HELD. Console and XR are
    // declared early so the tables have a place to grow, not a switch that falls through to Desktop.

    /// <summary>
    /// The class of machine the game is running on, as far as input is concerned.
    /// </summary>
    public enum PlatformKind : byte
    {
        /// <summary>Windows, Linux, macOS - a keyboard and a mouse are assumed present.</summary>
        Desktop = 0,

        /// <summary>Android, iOS - a touchscreen and a motion sensor are assumed present.</summary>
        Mobile = 1,

        /// <summary>A console, where a gamepad is the only guaranteed device.</summary>
        Console = 2,

        /// <summary>Headsets and their controllers.</summary>
        XR = 3,
    }
}
