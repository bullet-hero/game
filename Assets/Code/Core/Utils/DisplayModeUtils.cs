using BH.Core.Models.Controls;
using BH.SDK.Models.Enums.Settings;
using UnityEngine;

namespace BH.Core.Utils
{
    // THE ONE PLACE THE SDK'S WindowMode BECOMES UnityEngine's FullScreenMode. The SDK may not
    // reference UnityEngine at all - it is meant to run as a server DLL with no engine present - so
    // the enum is mirrored there value for value, and this file is what pays for the mirror. The
    // numbers happen to match, which makes the conversion a cast; it is written as a switch anyway,
    // because a cast is a silent dependency on an enum this project does not own and Unity is free
    // to renumber. One switch that fails loudly beats casts scattered across three assemblies.
    //
    // Unknown values resolve to FullScreenWindow rather than throwing, for the same reason
    // AntiAliasingModeUtils resolves an out-of-range index to None: the input can be a hand-edited
    // settings file, and a player whose window mode is nonsense should still get a window.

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
            // The OS maximizes a windowed window whenever it likes - a title-bar drag to the top of
            // the screen, the maximize button - and the setting has no member for it any more. It is
            // still a WINDOW, so that is what it reports; the size it reports with is the one the OS
            // gave it, which is exactly what a player who maximized their window wants remembered.
            FullScreenMode.MaximizedWindow => WindowMode.Windowed,
            FullScreenMode.Windowed => WindowMode.Windowed,
            _ => WindowMode.FullScreenWindow,
        };

        /// <summary> Whether this mode leaves the player free to resize the window, i.e. free to
        /// change the game's own aspect and with it the orientation everything lays out for. </summary>
        public static bool IsResizable(WindowMode mode) => mode == WindowMode.Windowed;

        // WHAT "NATIVE" MEANS DEPENDS ON THE MODE, which is the one question this answers. A mode
        // that covers the display has a size the player never chose - the display's own - while a
        // windowed one has no such answer at all and the window's current size is the honest one.
        // A maximized window is on the WINDOWED side of that line even though it fills the screen:
        // it fills the WORK AREA, which is the desktop minus whatever the system keeps on top of it,
        // so the display's resolution is the wrong number to ask a backbuffer for.

        /// <summary> Whether this mode makes the window cover the whole display, i.e. whether an
        /// unauthored resolution resolves to the display's own rather than the window's. </summary>
        public static bool CoversDisplay(WindowMode mode) =>
            mode is WindowMode.ExclusiveFullScreen or WindowMode.FullScreenWindow;

        // The mirror image of OrientationMath.IsHonoured, and deliberately not its negation: a
        // console has neither a settable orientation nor a settable window, so both answer false for
        // it. Takes the kind as an argument and reads no Application, the same contract
        // InputPlatformRules keeps.

        /// <summary> Whether this platform has a window the player may configure at all. A phone has
        /// one window and it is the screen, so the whole Display group is inert there. </summary>
        public static bool HonoursWindowSettings(PlatformKind kind) => kind == PlatformKind.Desktop;
    }
}