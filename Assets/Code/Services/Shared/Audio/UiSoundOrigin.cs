namespace BH.Services.Shared.Audio
{
    // A ROLE ALONE CANNOT SAY WHETHER THE EDITOR MAY MAKE A SOUND, and that gap is what this type
    // closes. UiSound.Switch is the editor's own "it is in a different mode now" (PrefabModeService,
    // GizmosModeService), so the policy has to let it through - but the router resolves the very
    // same role from a .btn-check1 class, and the editor's toolbar is built out of those. The
    // transport, which is documented as silent, therefore clicked on every press: one role, two
    // meanings.
    //
    // OUTCOME IS THE ZERO MEMBER because it is the answer every direct caller wants - the shared
    // modals, the busy slot, the editor's delete and EditorSoundService all say something that
    // HAPPENED. Only the router, which hears the press itself rather than its result, passes
    // Control.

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
