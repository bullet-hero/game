namespace SimpleUITK
{
    /// <summary> Types of managed views, if it's owned by some manager </summary>
    public enum ManagedMode
    {
        /// <summary> Active only if last "Window" in stack. Disable all previous views,
        /// enable all next "View" if active by itself (next "Window" disable this) </summary>
        Window = 0,
        /// <summary> Active only if no have next "Window". Disable/enable nothing,
        /// may have only 1 previous active "Window" </summary>
        View = 1,
    }
}