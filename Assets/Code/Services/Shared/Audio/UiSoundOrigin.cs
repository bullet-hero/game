namespace BH.Services.Shared.Audio
{
    // A role alone cannot say whether the editor may sound: Switch is both the editor's mode change and what
    // the router resolves from any .btn-check1. OUTCOME is the zero member: every direct caller reports
    // something that HAPPENED; only the router passes Control. Why: INTERFACE_SOUND.md

    /// <summary> Where an interface sound came from: something the game did, or the control a
    /// press landed on. </summary>
    public enum UiSoundOrigin : byte
    {
        /// <summary> Something happened - it saved, it refused, it stepped back, it changed mode.
        /// </summary>
        Outcome = 0,

        /// <summary> A control was pressed, submitted, toggled or hovered. </summary>
        Control = 1,
    }
}
