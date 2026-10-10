namespace BH.Core.Models
{
    // Which screen is live is state: the counterpart of Services.Shared's ShortcutContext. Each screen pushes
    // its value on load and resets to the zero member on unload, so Shell is the neutral answer. Three
    // members, not a list of screens: the ladder branches on who owns the frame (player, level author, tool).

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
