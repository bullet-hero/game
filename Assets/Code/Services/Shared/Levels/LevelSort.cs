namespace BH.Services.Shared.Levels
{
    // Five orders, each naming its useful direction; LevelFilter.Reversed turns it (the enum carries none).
    // RECENT IS THE DEFAULT: an empty field has nothing to rank by and the wanted level is the last one
    // worked on. A typed query then only FILTERS, as with Duration and Progress (LevelBrowserView.Compare).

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
