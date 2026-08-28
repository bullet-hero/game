namespace BH.Core.Models
{
    // WHICH SCREEN IS LIVE IS STATE, NOT AN ARGUMENT, and this is that state. It is the exact
    // counterpart of Services.Shared's ShortcutContext: each screen pushes its own value into one
    // app-wide service on load and puts it back to the zero member on unload, so between two screens
    // the neutral answer is what is live. Shell is that zero member on purpose.
    //
    // Three members and not more, because what the ladder actually branches on is who owns the frame
    // right now - the player (Shell), the level's author (Level), or the tool (Editor). A fourth
    // member per screen would be a list of screens, which is the thing this refuses to be.

    /// <summary>
    /// Whose answer decides the screen's orientation right now.
    /// </summary>
    public enum OrientationContext : byte
    {
        /// <summary>
        /// The menu, the settings screen, the level browser - and the gap between two screens.
        /// The player's own setting decides.
        /// </summary>
        Shell = 0,

        /// <summary> A level is playing. Its author's preference decides, falling back to the
        /// player's where the level did not state one. </summary>
        Level = 1,

        /// <summary> The in-game level editor, including its preview player. Always horizontal:
        /// the editor's docked panels have no vertical layout and its viewport is a hole in
        /// them. </summary>
        Editor = 2,
    }
}
