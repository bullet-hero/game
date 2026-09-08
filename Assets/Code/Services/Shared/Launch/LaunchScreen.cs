namespace BH.Services.Shared.Launch
{
    // NotSpecified is 0 and is a real answer rather than a hole: it is what every launch that says
    // nothing resolves to, and it is also where every REFUSED launch lands - two screen flags at
    // once, `--game` with nothing to play. So the boot key stays the one answer for "no opinion and
    // no usable opinion", and nothing downstream has to distinguish them.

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
    }
}
