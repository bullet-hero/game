using System;
using System.Collections.Generic;
using BH.Core;
using BH.SDK.Models.Primitives.Resources;
using BH.Shared.Utils;
using UniRx;
using UnityEngine;
using UnityEngine.Pool;
using VContainer.Unity;
using Object = UnityEngine.Object;

namespace BH.Services.Shared.Audio
{
    /// <summary>
    /// Every sound the game makes that is not a level's own audio: the interface, and the editor's
    /// audio-resource previews. One pool, one owner, app-wide.
    /// </summary>
    // Lives in RootScope, not a screen: a screen-owned pool would cut off the sound of leaving that screen.
    // Volume is PULLED when playing, never pushed (AudioApplier); master is AudioListener.volume, so a
    // source carries the CATEGORY alone - multiplying master in would square it. Why: INTERFACE_SOUND.md
    public sealed class AppAudioService : ITickable, IDisposable
    {
        private readonly GameData _data;
        private readonly UiSoundSilence _silence;
        private readonly Transform _root;
        private readonly ObjectPool<AudioSource> _pool;
        private readonly List<AudioSource> _active = new();
        private readonly Dictionary<AudioResourceId, AudioClip> _presets = new();
        private readonly UiSoundThrottle _throttle = new();

        private readonly Subject<AudioSource> _finished = new();

        /// <summary> Fires whenever a source is released back to the pool - both from an explicit
        /// Stop() and from playback finishing on its own. </summary>
        public IObservable<AudioSource> Finished => _finished;

        /// <summary> Which interface fader the live screen's sounds are played at. Pushed by each
        /// screen's <c>RootChildService</c>, reset to <see cref="UiSoundScale.Shell"/> between two
        /// screens. </summary>
        public UiSoundScale Scale { get; private set; } = UiSoundScale.Shell;

        // The preset map is built here, not read from RegistryManager.Audios: that registry is filled by
        // PlayerService.InitGame, after two awaits, so a boot-time sound would find it empty.
        public AppAudioService(GameResources gameResources, GameData data, UiSoundSilence silence)
        {
            _data = data;
            _silence = silence;

            _root = new GameObject("AppAudioSources").transform;
            _pool = ObjectPoolFactory.CreateComponentToggleGo(gameResources.TrackPrefab);

            foreach (var preset in gameResources.AudioPresets)
            {
                if (preset == null || preset.Clip == null) continue;
                _presets[preset.AudioResourceId] = preset.Clip;
            }
        }

        /// <summary> Points the interface sounds at one screen's fader. </summary>
        public void SetScale(UiSoundScale scale) => Scale = scale;

        /// <summary> Plays one interface sound at the live screen's own fader, saying whether it is
        /// an outcome or a control's own press. Silently does nothing when the role is throttled,
        /// unmapped or muted, or while <see cref="UiSoundSilence"/> is held. </summary>
        public void PlayUi(UiSound sound, UiSoundOrigin origin = UiSoundOrigin.Outcome)
        {
            if (_silence.IsHeld) return;

            // The gate is here, not in the router: modals, the busy slot and the editor's delete reach this
            // directly. Asked first, so a role the live screen does not make consumes no throttle window.
            if (!UiSoundPolicy.IsAllowed(Scale, sound, origin)) return;

            // A silent role is asked BEFORE the throttle so it never consumes a window (hover ships Null
            // in the catalog; a missing entry would read as an oversight).
            var entry = UiSoundCatalog.Resolve(sound);
            if (!entry.IsAudible) return;

            // Unscaled: the level clock is bent by playback speed and by the checkpoint ramp, and
            // an interface that slowed down with the level would be a bug rather than an effect.
            if (!_throttle.TryTake(sound, Time.unscaledTime)) return;

            if (!_presets.TryGetValue(entry.Id, out var clip) || clip == null) return;

            var channel = Scale == UiSoundScale.Editor ? AudioChannel.EditorUi : AudioChannel.Ui;
            Play(clip, channel, entry.Gain);
        }

        /// <summary> Plays a clip as an editor preview, handing back the live source the caller
        /// drives. </summary>
        public AudioSource Play(AudioClip clip) => Play(clip, AudioChannel.Preview);

        /// <summary> Plays a clip on one channel at a level inside it, handing back the live
        /// source. Null when the result is inaudible, so nothing is rented for a sound nobody
        /// hears. </summary>
        // The gain MULTIPLIES into the channel rather than replacing it: the player's fader still
        // decides how loud the interface is, and the catalog's number only says where one role
        // sits inside it. A preview passes 1 and is therefore exactly the channel.
        public AudioSource Play(AudioClip clip, AudioChannel channel, float gain = 1f)
        {
            if (clip == null) return null;

            var volume = VolumeOf(channel) * Mathf.Clamp01(gain);
            if (volume <= 0f) return null;

            var source = _pool.Get();
            source.transform.SetParent(_root, false);
            source.clip = clip;
            source.loop = false;
            source.volume = volume;

            // The track prefab is authored 3D, since it is the level's own music source. Nothing
            // here has a position in the level, so every non-level sound is flat.
            source.spatialBlend = 0f;
            source.pitch = 1f;

            source.Play();
            _active.Add(source);
            return source;
        }

        public void Pause(AudioSource source) => source.Pause();
        public void Resume(AudioSource source) => source.UnPause();

        public void Stop(AudioSource source)
        {
            if (!_active.Remove(source)) return;
            Release(source);
        }

        // AudioSource has no completion callback, so this is the only signal available from the
        // outside: a source that ran to the end resets time to 0, while one that is merely paused
        // keeps its last position.
        public void Tick()
        {
            for (var i = _active.Count - 1; i >= 0; i--)
            {
                var source = _active[i];
                if (source.isPlaying) continue;
                if (source.time > 0f) continue; // paused mid-clip (time retained) - leave it alone

                _active.RemoveAt(i);
                Release(source);
            }
        }

        private float VolumeOf(AudioChannel channel)
        {
            var audio = _data.Settings.Audio;
            if (audio == null) return 0f;

            var value = channel switch
            {
                AudioChannel.Ui => audio.UI,
                AudioChannel.EditorUi => audio.EditorUI,
                AudioChannel.Preview => audio.Game,
                _ => 0f
            };

            // Clamped rather than trusted, for AudioApplier's own reason: the sliders cannot leave
            // [0, 1], a hand-edited settings.json can.
            return Mathf.Clamp01(value);
        }

        private void Release(AudioSource source)
        {
            source.Stop();
            source.clip = null;
            _pool.Release(source);
            _finished.OnNext(source);
        }

        // A source may already be destroyed HERE ONLY: Play mode ending unloads objects in no fixed order,
        // and `Stop()` on one would throw. The Unity null check belongs in teardown alone - in `Release` it
        // would hide a real leak.

        public void Dispose()
        {
            foreach (var source in _active)
            {
                if (!source) continue;

                source.Stop();
                source.clip = null;
            }

            _active.Clear();
            _finished.Dispose();

            if (_root) Object.Destroy(_root.gameObject);
        }
    }
}