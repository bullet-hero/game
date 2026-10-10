using BH.Core.Models.Controls;
using BH.SDK.Models.Enums.Settings;
using UnityEngine;

namespace BH.Core.Utils
{
    // The SDK mirrors WindowMode value for value (it may not reference UnityEngine), and this file pays
    // for the mirror: a switch, not a cast, because Unity is free to renumber its enum.
    // Unknown values resolve to FullScreenWindow: a hand-edited settings file must still get a window.

    /// <summary>
    /// Converts between the SDK's <see cref="WindowMode"/> and Unity's <see cref="FullScreenMode"/>.
    /// </summary>
    public static class DisplayModeUtils
    {
        /// <summary> The engine mode this setting asks for. </summary>
        public static FullScreenMode ToUnity(WindowMode mode) => mode switch
        {
            WindowMode.ExclusiveFullScreen => FullScreenMode.ExclusiveFullScreen,
            WindowMode.FullScreenWindow => FullScreenMode.FullScreenWindow,
            WindowMode.Windowed => FullScreenMode.Windowed,
            _ => FullScreenMode.FullScreenWindow,
        };

        /// <summary> The setting matching an engine mode - used to seed the control from whatever
        /// the player's window already is. </summary>
        public static WindowMode FromUnity(FullScreenMode mode) => mode switch
        {
            FullScreenMode.ExclusiveFullScreen => WindowMode.ExclusiveFullScreen,
            FullScreenMode.FullScreenWindow => WindowMode.FullScreenWindow,
            // The OS maximizes a windowed window on its own and the setting has no member for it: it
            // reports Windowed, with the size the OS gave it.
            FullScreenMode.MaximizedWindow => WindowMode.Windowed,
            FullScreenMode.Windowed => WindowMode.Windowed,
            _ => WindowMode.FullScreenWindow,
        };

        /// <summary> Whether this mode leaves the player free to resize the window, i.e. free to
        /// change the game's own aspect and with it the orientation everything lays out for. </summary>
        public static bool IsResizable(WindowMode mode) => mode == WindowMode.Windowed;

        // "Native" depends on the mode: a display-covering mode has the display's size, a windowed one
        // (maximized included - it fills the WORK AREA, not the display) has the window's current size.

        /// <summary> Whether this mode makes the window cover the whole display, i.e. whether an
        /// unauthored resolution resolves to the display's own rather than the window's. </summary>
        public static bool CoversDisplay(WindowMode mode) =>
            mode is WindowMode.ExclusiveFullScreen or WindowMode.FullScreenWindow;

        // Not the negation of OrientationMath.IsHonoured: a console has neither, so both answer false.
        // Takes the kind as an argument and reads no Application, like InputPlatformRules.

        /// <summary> Whether this platform has a window the player may configure at all. A phone has
        /// one window and it is the screen, so the whole Display group is inert there. </summary>
        public static bool HonoursWindowSettings(PlatformKind kind) => kind == PlatformKind.Desktop;
    }
}