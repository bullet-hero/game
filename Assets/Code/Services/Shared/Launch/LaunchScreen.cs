namespace BH.Services.Shared.Launch
{
    // NotSpecified is 0 and a real answer: it is both "no opinion" and where every REFUSED launch lands (two
    // screen flags, `--game` with nothing to play).

    /// <summary> Which screen the command line asked the game to open. </summary>
    public enum LaunchScreen : byte
    {
        /// <summary> Nothing was asked; the scope manager's own boot key applies. </summary>
        NotSpecified = 0,

        /// <summary> The main menu - the same screen an ordinary launch opens. </summary>
        Menu = 1,

        /// <summary> The level editor. </summary>
        Editor = 2,

        // Game is not a scope this can boot into directly and never will be: a run needs a level
        // that has been scanned, read and possibly unlocked, and the screens that do all three are
        // the browsers. It means "play the level named by --level as soon as the menu has found it".

        /// <summary> Play the level `--level` names, without stopping on its screen. </summary>
        Game = 3,

        // Settings is an overlay, not a scope: it boots what `--menu` boots and the menu opens it, so Back
        // lands on the start menu.

        /// <summary> The main menu, with the settings screen opened over it. </summary>
        Settings = 4,
    }
}