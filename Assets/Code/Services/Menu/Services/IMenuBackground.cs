namespace BH.Services.Menu.Services
{
    // Switched on and off, not built and destroyed: Activate writes into the live LevelState, Deactivate
    // takes it out, and whatever the implementation allocated is kept for the session. A fresh instance
    // per switch would put a reallocation on a dropdown.

    /// <summary> One of the menu's backgrounds. <see cref="MenuBackgroundService"/> owns which one
    /// is live. </summary>
    public interface IMenuBackground
    {
        /// <summary> Builds this background's content into the live level state. </summary>
        void Activate();

        /// <summary> Takes it back out again. Must be safe to call without a matching
        /// <see cref="Activate"/> - the scope can be torn down before one ever ran. </summary>
        void Deactivate();

        /// <summary> One frame, and only while this is the live background. </summary>
        void Tick();
    }
}
