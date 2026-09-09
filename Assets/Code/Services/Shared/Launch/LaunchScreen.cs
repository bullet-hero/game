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

        // Settings is no more a scope than Game is: it is an overlay drawn over whatever screen is
        // live, and the screen it is opened over here is the menu - the one a player would have
        // reached it from. So this boots exactly what `--menu` boots and the menu opens it, which
        // is what keeps Back working: closing it lands on the start menu rather than on nothing.

        /// <summary> The main menu, with the settings screen opened over it. </summary>
        Settings = 4,
    }
}