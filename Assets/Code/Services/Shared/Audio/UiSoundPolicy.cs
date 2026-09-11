namespace BH.Services.Shared.Audio
{
    // WHICH ROLES A SCREEN IS ALLOWED TO MAKE, in one place, because the callers are not one place.
    // UiSoundRouter is the loudest of them but not the only one: the shared modals announce
    // themselves, BusyGateService sounds its refusal and the editor's delete sounds its removal,
    // and all three are reached from BOTH the shell and the editor. A rule enforced only in the
    // router would therefore be a rule with three holes in it, so it is enforced inside
    // AppAudioService.PlayUi instead - past which nothing can play an interface sound at all.
    //
    // THE EDITOR'S LIST IS THE FEATURE, NOT A RESTRICTION OF IT. It says an outcome and never an
    // action: it saved (Confirm), it refused (Error), it stepped back (Tick), it removed something
    // (Drop), it changed mode (Switch). Absent are Click, Hover, Select, Open, Back - the five that
    // fire on the ordinary business of using a tool, which is what an author does for hours.
    //
    // A ROLE ADDED TO UiSound IS SILENT IN THE EDITOR UNTIL IT IS NAMED HERE, and that default is
    // the right way round: the cost of a missing editor sound is that a change is quiet, the cost
    // of an unwanted one is that the screen becomes tiring to work in.
    //
    // THE ORIGIN IS ASKED FIRST, AND IT IS WHAT MAKES "OUTCOME, NEVER ACTION" TRUE. The role alone
    // cannot say it: Switch is both the editor's mode change (allowed) and what the router resolves
    // from any .btn-check1 (refused), and the editor's toolbar - the transport included - is built
    // out of those. So a press on a control makes NOTHING in the editor whatever it wears, and the
    // list below answers only for sounds the editor itself raised.

    /// <summary> Decides whether a role may sound on the screen that is live. </summary>
    public static class UiSoundPolicy
    {
        /// <summary> True when this scale lets that role be heard, given what raised it. </summary>
        public static bool IsAllowed(UiSoundScale scale, UiSound sound,
            UiSoundOrigin origin = UiSoundOrigin.Outcome)
        {
            if (scale != UiSoundScale.Editor) return true;
            if (origin == UiSoundOrigin.Control) return false;

            return sound switch
            {
                UiSound.Error => true,
                UiSound.Confirm => true,
                UiSound.Tick => true,
                UiSound.Drop => true,
                UiSound.Switch => true,
                _ => false
            };
        }
    }
}