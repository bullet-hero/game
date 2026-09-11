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
    // IT IS THE EDITOR'S OLD PREVIEW POOL, PROMOTED. `EditorAudioService` was this pool minus the
    // interface half, registered in `EditorScope` - so previewing a clip worked on one screen and
    // nothing else in the game could make a sound at all. Its whole mechanism is kept verbatim
    // (the ObjectPoolFactory pool over GameResources.TrackPrefab, the ITickable sweep, `Finished`),
    // because the three preview consumers depend on its exact contract: `Play` hands back the live
    // AudioSource and they drive Pause/Resume/Stop through it.
    //
    // IT LIVES IN RootScope, NOT IN A SCREEN, and that is what the promotion is for beyond sharing
    // code: a pool owned by a screen dies with it, so the sound of leaving that screen would be cut
    // off by the screen leaving. The one scene in the project holds the AudioListener, so nothing
    // here needs DontDestroyOnLoad.
    //
    // VOLUME IS PULLED AT THE MOMENT OF PLAYING, NEVER PUSHED. Every other volume in the game is
    // pushed by `AudioApplier` because its destinations are stateful - AudioListener.volume and
    // LevelPlayer.GameVolume are written once and stay written. A one-shot has no such state: it
    // reads the number as it starts and is over. Pulling also makes the sliders live, since the
    // push path is debounced behind the settings.json write - dragging the UI slider would
    // otherwise be silent about its own effect until the author let go.
    //
    // MASTER IS ALREADY APPLIED. AudioListener.volume attenuates everything audible, so a source's
    // own volume here is the CATEGORY alone; multiplying the master in as well would square it.
    public sealed class AppAudioService : ITickable, IDisposable
    {
        private readonly GameData _data;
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

        // THE PRESET MAP IS BUILT HERE RATHER THAN READ OUT OF RegistryManager.Audios, which holds
        // exactly the same pairs. That registry is populated by PlayerService.InitGame, which
        // RootEntryPoint reaches after two awaits - so a sound made during the boot, or by a screen
        // that came up first, would find it empty. GameResources is a plain asset reference and is
        // complete the moment the container is built.
        public AppAudioService(GameResources gameResources, GameData data)
        {
            _data = data;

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
        /// unmapped or muted. </summary>
        public void PlayUi(UiSound sound, UiSoundOrigin origin = UiSoundOrigin.Outcome)
        {
            // The gate is here rather than in the router because the router is not the only caller
            // - the shared modals, the busy slot and the editor's delete all reach this directly,
            // from both scales. Asked first, so a role the live screen does not make costs nothing
            // and does not consume its own throttle window.
            if (!UiSoundPolicy.IsAllowed(Scale, sound, origin)) return;

            // A SILENT ROLE IS ASKED BEFORE THE THROTTLE, not after, so it never consumes a window
            // it would only have wasted. Hover is the shipped example: Null in the catalog rather
            // than a missing entry, which would read as an oversight, or a deleted role, which
            // would take the router's hover handling with it.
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

        // A SOURCE MAY ALREADY BE DESTROYED HERE, AND ONLY HERE. Play mode ending (and a scene
        // unloading) tears the scene's objects down in an unspecified order, so the pooled sources
        // can be gone by the time the root scope's OnDestroy reaches this - `Stop()` on one of them
        // then throws MissingReferenceException and takes the rest of the disposal chain with it.
        // The Unity null check is what says "already destroyed" as opposed to "never existed", and
        // it belongs in the teardown alone: `Release` runs on a live source by construction, and a
        // check there would hide a real leak instead.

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