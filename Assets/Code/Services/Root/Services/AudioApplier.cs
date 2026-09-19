using BH.GamePlayer;
using UnityEngine;

namespace BH.Services.Root.Services
{
    // WHAT THIS FIXES: nothing read UserSettings.Audio at all. The three sliders wrote to
    // settings.json, the file kept the value across sessions, and not one of them reached a decibel -
    // which is why the master one in particular read as broken rather than as absent.
    //
    // The two halves land on two different owners, and that is the whole reason this is a service
    // rather than two lines inside SettingsApplier:
    //
    //   Master -> AudioListener.volume. The one global attenuation Unity has, and it is exactly what
    //             "master" means: everything audible, whatever produced it, now and later.
    //   Game   -> LevelPlayer.GameVolume, which multiplies into the per-track volume the audio jobs
    //             already compute. It has to be a multiplier rather than a write, because the level's
    //             own Volume keyframes are what those tracks are playing at.
    //
    // AudioListener.volume is a RUNTIME value that survives exiting Play mode in the Editor, exactly
    // like the URP asset's render scale, so it is captured before the first write and put back on
    // dispose - the same debt AntiAliasingApplier and DisplayApplier record for their own writes.
    //
    // UI IS NOT WIRED, and not by oversight: the game plays no interface sounds at all yet - the only
    // AudioSources in the project are the level's own tracks (GamePlayer's AudioProvider). The
    // setting is kept because the moment one is added it is the knob for it; there is simply nothing
    // for it to attenuate today.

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

        // WHICH FADER THE LEVEL PLAYS UNDER, and it is told rather than asked. The level is
        // played by one path in both places (LevelPlayer.GameVolume, multiplied into each
        // track by the audio jobs), so "is the editor up" is the only thing that can pick
        // between Game and EditorGame - and this service is an app-wide singleton that cannot
        // see a screen. EditorEntryPoint claims it for its scope's lifetime and RELEASES it on
        // Dispose, beside the two claims it already makes: the Game <-> Editor round trip swaps
        // scopes without reloading anything, so a leaked claim would leave gameplay playing at
        // the author's working volume.
        //
        // Both entry points re-apply immediately: the alternative is a fader that takes effect
        // at the next unrelated settings write, which reads as the slider being broken.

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