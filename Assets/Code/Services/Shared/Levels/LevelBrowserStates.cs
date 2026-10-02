namespace BH.Services.Shared.Levels
{
    /// <summary> Which screen a level browser is hosted by. Each keeps a filter of its own. </summary>
    public enum LevelBrowserHost : byte
    {
        Menu = 0,
        Editor = 1,
    }

    // A ROOT SINGLETON, because the browsers are not: each lives in a screen scope that is torn down on
    // every trip to the game, and a filter held by the view went with it. One per host rather than one
    // shared, since the two lists answer different questions - what to play, what to edit - and the
    // editor's has no progress to filter by at all.

    /// <summary> The session's level browser filters, one per host. Never written to disk. </summary>
    public sealed class LevelBrowserStates
    {
        private readonly LevelFilter _menu = new();
        private readonly LevelFilter _editor = new();

        public LevelFilter Get(LevelBrowserHost host) => host == LevelBrowserHost.Editor ? _editor : _menu;
    }
}
