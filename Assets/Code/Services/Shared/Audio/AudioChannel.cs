namespace BH.Services.Shared.Audio
{
    // A channel decides ONE thing: which slider attenuates the sound. Master is absent on purpose - it is
    // AudioListener.volume and already applied to all three (Services.Root's AudioApplier).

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
