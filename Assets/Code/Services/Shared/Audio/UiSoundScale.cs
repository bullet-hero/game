namespace BH.Services.Shared.Audio
{
    // WHICH SCREEN IS LIVE IS STATE, NOT AN ARGUMENT - the third thing pushed that way, after
    // ShortcutContext and OrientationContext, and pushed from the same place for the same reason
    // (Services.Root's RootChildService, sourced from a protected virtual on
    // RootChildLifetimeScope). Shell is the zero member, so the gap between two screens answers
    // with the neutral one.
    //
    // TWO MEMBERS RATHER THAN OrientationContext'S THREE, and that is why this is its own type
    // instead of a second reading of that one. That enum asks who owns the FRAME - the player, the
    // level's author or the tool - and a level is a real third answer there. Here the question is
    // which fader a sound is played at, and a running level answers it exactly as the menu does:
    // it is the shell's interface drawn over a level. Reusing a three-way enum would have meant a
    // member that must never be distinguished, which is the kind of thing that eventually is.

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
