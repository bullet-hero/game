using BH.GamePlayer;
using UnityEngine;

namespace BH.Services.Root.Services
{
    // Master -> AudioListener.volume, captured before the first write and restored on dispose (a runtime
    // value that survives exiting Play mode). Game -> LevelPlayer.GameVolume, a multiplier because the
    // level's own Volume keyframes drive each track.

    /// <summary> Applies the player's volume settings, and restores what the session started with.
    /// </summary>
    public class AudioApplier
    {
        private readonly LevelPlayer _player;

        private bool _captured;
        private float _listenerBefore;

        // The last settings written, kept so a claim can re-apply them. It is the live instance
        // GameData hands out rather than a copy - every other reader of UserSettings holds it
        // the same way, and a copy would go stale the moment a slider moved.
        private BH.SDK.Models.SettingGroups.AudioSettings _applied;

        private bool _editorSession;

        public AudioApplier(LevelPlayer player)
        {
            _player = player;
        }

        // Fully qualified: UnityEngine has an AudioSettings of its own, and it is not this one - the
        // same collision LevelPlayer.ApplyGraphicsSettings spells out for GraphicsSettings.

        /// <summary> Writes both volumes out. Safe to call on every settings change. </summary>
        public void Apply(BH.SDK.Models.SettingGroups.AudioSettings settings)
        {
            if (settings == null) return;
            Capture();
            _applied = settings;

            // Clamped rather than trusted: the sliders cannot leave [0, 1], a hand-edited
            // settings.json can, and a listener volume above 1 clips every source at once.
            AudioListener.volume = Mathf.Clamp01(settings.Volume);
            _player.GameVolume = Mathf.Clamp01(_editorSession ? settings.EditorGame : settings.Game);
        }

        // Told, not asked: this app-wide singleton cannot see a screen. EditorEntryPoint claims the
        // editor fader and RELEASES it on Dispose (scopes swap without a reload); both entry points
        // re-apply at once, or the fader waits for an unrelated settings write.

        /// <summary> Play the level under <see cref="BH.SDK.Models.SettingGroups.AudioSettings.EditorGame"/>
        /// instead of <see cref="BH.SDK.Models.SettingGroups.AudioSettings.Game"/>. </summary>
        public void ClaimEditorFader()
        {
            if (_editorSession) return;

            _editorSession = true;
            Apply(_applied);
        }

        /// <summary> Back to the game's own fader. </summary>
        public void ReleaseEditorFader()
        {
            if (!_editorSession) return;

            _editorSession = false;
            Apply(_applied);
        }

        /// <summary> Puts back the listener volume the session began with. </summary>
        public void Restore()
        {
            if (!_captured) return;

            AudioListener.volume = _listenerBefore;
            _player.GameVolume = 1f;

            _captured = false;
            _editorSession = false;
            _applied = null;
        }

        // Read once, before anything is written - a second capture would record this service's own
        // last write as if the project had authored it.
        private void Capture()
        {
            if (_captured) return;

            _listenerBefore = AudioListener.volume;
            _captured = true;
        }
    }
}