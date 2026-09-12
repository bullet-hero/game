namespace BH.Services.Shared.Levels
{
    // WHAT A LIST OF LEVELS IS ORDERED BY, and the reason it is a choice at all: the browser has
    // always ranked by search score and fallen back to the title, which is exactly right while
    // something is typed and says nothing at all when the field is empty - which is how the screen
    // opens. A folder of two hundred levels then reads as one alphabetical wall.
    //
    // FIVE ORDERS, AND NO DIRECTION FLAG. Each member already names the direction that is useful:
    // nobody asks for the levels they are worst at, or for the longest level first. A reversed
    // order would double the menu to serve a case that has not come up.
    //
    // RECENT IS THE DEFAULT NOW, not Relevance, and the reason is which question the screen opens
    // on: nothing is typed yet, so there is no relevance to rank by, and the level somebody wants is
    // overwhelmingly the one they were last working on. Alphabetical was the old answer to that same
    // empty field, and a folder of two hundred levels is exactly where it says the least.
    //
    // What it costs is stated here rather than discovered: a typed query no longer RANKS, it only
    // filters - the same trade Duration and Progress already make, for the same reason (see
    // LevelBrowserView.Compare). Switching back to Best match is one menu item away.

    /// <summary> The order a level list is drawn in. </summary>
    public enum LevelSort : byte
    {
        /// <summary>Search score first, then the title - what a typed query wants.</summary>
        Relevance = 0,

        /// <summary>By name, A to Z.</summary>
        Title = 1,

        /// <summary>Shortest first. A level with no authored duration sorts last.</summary>
        Duration = 2,

        /// <summary>Furthest progress first. Needs a progress source, so the editor never offers it.</summary>
        Progress = 3,

        /// <summary>Newest first, by when level.json itself was last written. A level the game ships
        /// has no file to ask and sorts last.</summary>
        Recent = 4,
    }
}
