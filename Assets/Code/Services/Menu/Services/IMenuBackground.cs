namespace BH.Services.Menu.Services
{
    // SWITCHED ON AND OFF, NOT BUILT AND DESTROYED. A background is a scope-lifetime object whose
    // CONTENT comes and goes: Activate writes into the live LevelState, Deactivate takes it back out,
    // and whatever the implementation allocated for itself - native buffers, pooled ids it holds
    // between activations - is taken once and kept for the session, exactly as everything else in
    // this project that allocates native memory does.
    //
    // The alternative was resolving a fresh instance per switch and disposing the old one, which
    // makes the container the owner of a decision the router is making and puts a reallocation on a
    // dropdown.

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
