namespace BH.Services.Shared.Audio
{
    // Enforced inside AppAudioService.PlayUi, not in the router: modals, BusyGateService and the editor's
    // delete reach it from both scales. The editor's list is OUTCOMES, never actions; a role added to
    // UiSound is silent there until named here. The origin is asked first. Why: INTERFACE_SOUND.md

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