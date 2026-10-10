namespace BH.Services.Shared.Levels
{
    /// <summary> Which screen a level browser is hosted by. Each keeps a filter of its own. </summary>
    public enum LevelBrowserHost : byte
    {
        Menu = 0,
        Editor = 1,
    }

    // A ROOT SINGLETON because the browsers are not: screen scopes are torn down on every trip to the game
    // and a view-held filter went with them. One per host: the lists answer different questions (play, edit).

    /// <summary> The session's level browser filters, one per host. Never written to disk. </summary>
    public sealed class LevelBrowserStates
    {
        private readonly LevelFilter _menu = new();
        private readonly LevelFilter _editor = new();

        public LevelFilter Get(LevelBrowserHost host) => host == LevelBrowserHost.Editor ? _editor : _menu;
    }
}
