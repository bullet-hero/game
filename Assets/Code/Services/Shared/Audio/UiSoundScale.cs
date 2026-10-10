namespace BH.Services.Shared.Audio
{
    // Which screen is live is STATE pushed by Services.Root's RootChildService, not an argument. Two members,
    // not OrientationContext's three: a running level answers exactly as the menu does. Shell is the zero.

    /// <summary> Which interface fader the sounds of the live screen are played at. </summary>
    public enum UiSoundScale : byte
    {
        /// <summary> The menu, the level browsers, the settings screens, a running level's HUD -
        /// and the gap between two screens. </summary>
        Shell = 0,

        /// <summary> The in-game level editor, preview player included. </summary>
        Editor = 1,
    }
}
