namespace BH.Services.Shared.Audio
{
    // A CHANNEL DECIDES ONE THING - which slider attenuates the sound - and deliberately nothing
    // else. It is not a mixer group, not a priority and not a pool: every non-level sound goes
    // through the same pooled AudioSource and differs only in whose volume it reads. Master is
    // absent from this list on purpose, being AudioListener.volume and therefore already applied to
    // all three at once (see Services.Root's AudioApplier).

    /// <summary> Which volume setting a non-level sound is played at. </summary>
    public enum AudioChannel : byte
    {
        /// <summary> The interface outside the level editor - menus, browsers, settings, the HUD.
        /// Reads UserSettings.Audio.UI. </summary>
        Ui = 0,

        /// <summary> The in-game level editor's own interface. Reads UserSettings.Audio.EditorUI.
        /// </summary>
        EditorUi = 1,

        /// <summary> An audio resource being auditioned in the editor. Reads
        /// UserSettings.Audio.Game, because a preview is the level's content rather than the
        /// interface - the same clip at the same level it will play at. </summary>
        Preview = 2,
    }
}
