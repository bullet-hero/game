namespace BH.Core.Models.Controls
{
    // Deliberately coarser than a per-OS enum: what changes the control defaults is how the machine is
    // HELD, not which kernel it runs. A desktop and a laptop want the same thing; a phone and a tablet
    // want the same thing; a console and a handheld console do not. Console and XR are declared before
    // anything ships on them so the tables below have a place to grow into rather than a switch that
    // silently falls through to Desktop.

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
