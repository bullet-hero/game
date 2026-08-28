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

            // Clamped rather than trusted: the sliders cannot leave [0, 1], a hand-edited
            // settings.json can, and a listener volume above 1 clips every source at once.
            AudioListener.volume = Mathf.Clamp01(settings.Volume);
            _player.GameVolume = Mathf.Clamp01(settings.Game);
        }

        /// <summary> Puts back the listener volume the session began with. </summary>
        public void Restore()
        {
            if (!_captured) return;

            AudioListener.volume = _listenerBefore;
            _player.GameVolume = 1f;

            _captured = false;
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