using System;
using System.Linq;
using System.Threading;
using BH.Core;
using BH.Core.Models;
using BH.Core.Services.Registries;
using BH.GamePlayer.Models;
using BH.GamePlayer.Models.Audio;
using BH.GamePlayer.Utils;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Models.SettingGroups.Graphics;
using BH.SDK.Rules;
using BH.Shared.Collections;
using BH.Shared.Logging;
using BH.Shared.Primitives;
using Cysharp.Threading.Tasks;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Audio;
using Object = UnityEngine.Object;

namespace BH.GamePlayer.Providers
{
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
#endif
    public class AudioProvider : IDisposable
    {
        private readonly AudioRegistry _audioRegistry;
        private readonly AudioSource _prefab;
        private AudioSource[] _sources;
        private readonly AudioMixer[] _mixers;
        private readonly AudioMixerGroup[] _mixerGroups;
        private NativeArray<AudioId> _audioIds;
        private NativeArray<AudioResourceId> _resourceIds;
        private NativeArray<bool> _played;
        private NativeArray<TrackTimeControl> _timeControls;
        private NativeArray<FixedBitArray64> _masks;

        // Bumped whenever a pending scrub burst must no longer fire: a newer scrub replaced it, real
        // playback started, or the slot's clip/track/source changed under it. Managed (not native)
        // because only the main thread and the UniTask continuation ever touch it.
        private int[] _scrubVersions;

        private readonly Transform _root;
        private readonly bool _useScrubTime;
        private readonly float _scrubTime;
        private readonly TrackSyncSettings _syncSettings;
        private readonly CancellationTokenSource _cts = new();
        private int _currentCount;

        public AudioProvider(AudioGraphicsSettings audioSettings, GameResources gameResources,
            AudioRegistry audioRegistry, FrameCapacities capacities)
        {
            _audioRegistry = audioRegistry;
            var maxCount = capacities.Tracks;
            _prefab = gameResources.TrackPrefab;
            _useScrubTime = audioSettings.UseScrub;
            _scrubTime = audioSettings.ScrubTime;
            _syncSettings = new TrackSyncSettings(audioSettings.ResyncJumpTime,
                audioSettings.SyncDeadZone, audioSettings.PitchCorrection);

            _sources = new AudioSource[maxCount];
            _mixers = gameResources.AudioMixers.ToArray();
            _mixerGroups = gameResources.AudioMixerGroups.ToArray();
            _scrubVersions = new int[maxCount];
            _audioIds = new NativeArray<AudioId>(maxCount, Allocator.Persistent);
            _resourceIds = new NativeArray<AudioResourceId>(maxCount, Allocator.Persistent);
            _played = new NativeArray<bool>(maxCount, Allocator.Persistent);
            _timeControls = new NativeArray<TrackTimeControl>(maxCount, Allocator.Persistent);
            _masks = new NativeArray<FixedBitArray64>(maxCount, Allocator.Persistent);

            _root = new GameObject("Tracks").transform;
            CreateSources(0, maxCount);
        }

        /// <summary> Matches the AudioSource pool to the frame state's current track capacity. </summary>
        public void EnsureCapacity(FrameCapacities capacities)
        {
            var maxCount = capacities.Tracks;
            if (maxCount == _sources.Length) return;

            if (maxCount < _currentCount) SetSourcesActive(maxCount);

            var previousCount = _sources.Length;
            for (var trackIndex = maxCount; trackIndex < previousCount; trackIndex++)
            {
                // The source is about to stop existing, so anything still waiting to touch it must
                // not run - see _scrubVersions.
                CancelScrub(trackIndex);
                var source = _sources[trackIndex];
                if (source) Object.Destroy(source.gameObject);
            }

            Array.Resize(ref _sources, maxCount);
            Array.Resize(ref _scrubVersions, maxCount);
            NativeArrayUtils.Resize(ref _audioIds, maxCount);
            NativeArrayUtils.Resize(ref _resourceIds, maxCount);
            NativeArrayUtils.Resize(ref _played, maxCount);
            NativeArrayUtils.Resize(ref _timeControls, maxCount);
            NativeArrayUtils.Resize(ref _masks, maxCount);

            if (maxCount > previousCount) CreateSources(previousCount, maxCount);
        }

        private void CreateSources(int fromIndex, int toIndex)
        {
            for (var trackIndex = fromIndex; trackIndex < toIndex; trackIndex++)
            {
                var source = Object.Instantiate(_prefab, Vector3.zero, Quaternion.identity, _root);

                _audioIds[trackIndex] = AudioId.Null;
                _resourceIds[trackIndex] = AudioResourceId.Null;
                _sources[trackIndex] = source;
                source.enabled = false;
            }
        }
        public void Dispose()
        {
            _cts.Cancel();
            _cts.Dispose();

            _audioIds.Dispose();
            _resourceIds.Dispose();
            _played.Dispose();
            _timeControls.Dispose();
            _masks.Dispose();
            if (_root) Object.Destroy(_root.gameObject);
        }

        // THE POOL DIES WITH _root AND NOTHING TELLS THIS PROVIDER: play-mode exit destroys scene objects in
        // an undefined order, so both entry points ask _root first (one null check stands in for the pool),
        // or Disable's Stop() throws out of LevelPlayer.ClearLevel.

        public void Apply(ref LevelFrameState state, FrameData data) =>
            Apply(ref state, data, AudioSettings.dspTime);

        /// <summary> Apply against a DSP time the caller already sampled - the one its own clock was
        /// read at (LevelPlayer's audio clock), so the position predicted and the instant it is
        /// predicted for cannot fall on two sides of an audio buffer. </summary>
        public void Apply(ref LevelFrameState state, FrameData data, double dspTime)
        {
            if (!_root) return;

            // OFF RELEASES EVERY SLOT through the same path a level unload takes, so turning it back
            // on needs nothing of its own: the next Apply re-enables the slots, UpdateContent hands
            // them their clips again and every one of them seeks to where the level clock is.
            if (!Render)
            {
                SetSourcesActive(0);
                return;
            }

            SetSourcesActive(state.FrameIds.AudioTrackCount);
            UpdateContent(ref state);
            UpdateProperties(ref state);
            UpdateSources(ref state, data, dspTime);
        }
        public void Clear()
        {
            if (!_root) return;
            if (!_resourceIds.IsCreated) return;
            SetSourcesActive(0);
        }

        // UpdateContent's "prev == next resourceId" check cannot see the same id now pointing at a different
        // AudioClip instance (ReimportAudio registers a fresh one). Called after a reimport to reassign those
        // tracks.
        public void RefreshClip(AudioResourceId audioResourceId)
        {
            for (var trackIndex = 0; trackIndex < _resourceIds.Length; trackIndex++)
            {
                if (_resourceIds[trackIndex] != audioResourceId) continue;
                CancelScrub(trackIndex);
                _audioRegistry.TryGetClip(audioResourceId, out var clip);
                _sources[trackIndex].clip = clip;
                // A fresh clip instance carries no position of its own - the old source.time means
                // nothing against it, so the next UpdateSources must place it explicitly.
                RequestSeek(trackIndex);
            }
        }

        // Steps

        private void SetSourcesActive(int count)
        {
            if (_currentCount < count) // to enable
            {
                for (var trackIndex = _currentCount; trackIndex < count; trackIndex++)
                {
                    Enable(trackIndex);
                }
            }
            else if (_currentCount > count) // to disable
            {
                for (var trackIndex = _currentCount - 1; trackIndex >= count; trackIndex--)
                {
                    Disable(trackIndex);
                }
            }
            _currentCount = count;
        }

        // Slots are keyed by a DENSE frame index filled in interval-tree query order, so the track in slot N
        // changes as tracks enter and leave. AudioResourceId alone cannot tell two tracks sharing a clip from
        // a swap.
        private void UpdateContent(ref LevelFrameState state)
        {
            for (var trackIndex = 0; trackIndex < _currentCount; trackIndex++)
            {
                var source = _sources[trackIndex];
                var nextAudioId = state.FrameIds.AudioIds[trackIndex];
                var nextResourceId = state.FrameAudio.AudioResourceIds[trackIndex];

                var trackChanged = _audioIds[trackIndex] != nextAudioId;
                var resourceChanged = _resourceIds[trackIndex] != nextResourceId;
                if (!trackChanged && !resourceChanged) continue;

                _audioIds[trackIndex] = nextAudioId;
                CancelScrub(trackIndex);

                if (resourceChanged)
                {
                    RemoveClip(source, trackIndex);
                    AddClip(source, trackIndex, nextResourceId);
                }
                else
                {
                    // Same clip, different track: the position it is standing on belongs to the
                    // track that just left this slot.
                    RequestSeek(trackIndex);
                }
            }
        }
        // Editor-only override: forces every track silent without touching FrameAudio.Volumes, so unmuting
        // needs no re-simulation. EditorAudioMuteService resets it on Dispose, so it never outlives the level
        // editor.
        public bool Muted { get; set; }

        /// <summary> Mirrors GraphicsSettings.Audio.Render - false releases every source and skips the
        /// whole per-frame audio pass, so every level plays silent. </summary>
        public bool Render { get; set; } = true;

        // A MULTIPLIER, never a write: the level's keyframed Volume (BuildAudioJob) is authored content, so
        // the player's setting only scales it. Pushed by AudioApplier through LevelPlayer.GameVolume; 1 = as
        // authored.

        /// <summary> Scales every track's own volume. 1 leaves the level exactly as authored.
        /// </summary>
        public float GameVolume { get; set; } = 1f;

        // Pitch is deliberately NOT set here: it needs this frame's sync decision, which UpdateSources
        // is the one that has.
        private void UpdateProperties(ref LevelFrameState state)
        {
            for (var trackIndex = 0; trackIndex < _currentCount; trackIndex++)
            {
                var source = _sources[trackIndex];
                source.volume = GetVolume(trackIndex, ref state);
                source.panStereo = state.FrameAudio.StereoPans[trackIndex];

                var mixer = _mixers[trackIndex];
                var properties = state.FrameAudio.AudioProperties[trackIndex];

                var prevMask = _masks[trackIndex];
                var nextMask = state.FrameAudio.AudioMasks[trackIndex];
                // enableMask is nextMask, because active PrevValue and active NextValue may be different
                var disableMask = prevMask & ~nextMask;

                ResetOverrides(mixer, disableMask);
                SetOverrides(mixer, ref properties, nextMask);
                _masks[trackIndex] = nextMask;
            }
        }
        // dspTime is sampled once for the whole pass, by Apply's caller, so every track is resolved
        // against the same instant - and never per track, since dspTime can step between two reads.
        private void UpdateSources(ref LevelFrameState state, FrameData data, double dspTime)
        {

            for (var trackIndex = 0; trackIndex < _currentCount; trackIndex++)
            {
                var source = _sources[trackIndex];
                if (!source.clip) continue;

                // Level speed and the track's own speed compose into one resample rate. Unity has no
                // API-level pitch limit (its +-3 is an inspector slider), so the product reaching 4 -
                // or a little past it once the sync correction rides on top - is fine.
                var trackSpeed = state.FrameAudio.Speeds[trackIndex];
                var basePitch = data.Speed * trackSpeed;

                var predictedTime = ToClipTime(source, state.FrameAudio.AudioLocalTimes[trackIndex], trackSpeed);
                if (!IsValidLocalTime(source, predictedTime))
                {
                    Pause(source, trackIndex);
                    // Its position freezes here for however long it stays outside the clip. Without
                    // this the track used to come back exactly that far behind.
                    RequestSeek(trackIndex);
                    continue;
                }
                var shouldPlay = data.Play && basePitch != 0f;

                // isPlaying is false for a PAUSED source too, so this must be gated on our own "we
                // believe it is running" flag - otherwise every Apply while paused restarted the
                // source for one buffer, which is audible as a click.
                if (_played[trackIndex] && !source.isPlaying) RequestSeek(trackIndex);

                var decision = Resolve(trackIndex, dspTime, predictedTime, shouldPlay, basePitch);

                if (shouldPlay)
                {
                    source.pitch = basePitch * decision.PitchScale;
                    // No "or it isn't running yet" case: a track without an anchor always resolves
                    // to a seek, which is the same thing said in one place instead of two.
                    if (decision.Seek) Play(source, trackIndex, predictedTime);
                }
                else
                {
                    source.pitch = basePitch;
                    Pause(source, trackIndex);

                    if (!decision.Seek || !_useScrubTime) continue;
                    // Scrubbing a paused timeline is audible through this burst. Reached only by the playhead
                    // actually moving, never by pausing. A stopped level clock zeroes basePitch, so the
                    // track's own speed stands in. The position is written inside the burst: see SeekPlaying.
                    ScrubAsync(source, trackIndex, predictedTime,
                        basePitch != 0f ? basePitch : trackSpeed).Forget();
                }
            }
        }

        // Utils

        private float GetVolume(int trackIndex, ref LevelFrameState state) =>
            Muted ? 0f : state.FrameAudio.Volumes[trackIndex] * GameVolume;

        private void SetOverrides(AudioMixer mixer, ref AudioProperties properties, FixedBitArray64 enableMask)
        {
            if (enableMask.None()) return;
            var enumerator = enableMask.GetEnumerator();

            while (enumerator.MoveNext())
            {
                if (!enumerator.CurrentBit) continue;
                mixer.SetMixer(ref properties, enumerator.CurrentIndex);
            }
        }
        private void ResetOverrides(AudioMixer mixer, FixedBitArray64 disableMask)
        {
            if (disableMask.None()) return;
            var enumerator = disableMask.GetEnumerator();

            while (enumerator.MoveNext())
            {
                if (!enumerator.CurrentBit) continue;
                mixer.ResetMixer(enumerator.CurrentIndex);
            }
        }

        // A reversed track plays the clip end-to-start, so the travelled distance is measured down from the
        // clip's end. The pitch sign (UpdateSources) plays the samples backwards; this only picks the
        // starting point.
        private static float ToClipTime(AudioSource source, float travelledTime, float trackSpeed) =>
            trackSpeed < 0f ? source.clip.length - travelledTime : travelledTime;

        private static bool IsValidLocalTime(AudioSource source, float localTime) =>
            localTime >= 0f && localTime < source.clip.length;

        private TrackSyncDecision Resolve(int trackIndex, double dspTime, float predictedTime,
            bool play, float basePitch)
        {
            var timeControl = _timeControls[trackIndex];
            var decision = timeControl.Resolve(dspTime, predictedTime, play, basePitch, _syncSettings);
            _timeControls[trackIndex] = timeControl;
            return decision;
        }
        private void RequestSeek(int trackIndex)
        {
            var timeControl = _timeControls[trackIndex];
            timeControl.RequestSeek();
            _timeControls[trackIndex] = timeControl;
        }

        // Audio

        // ORDER IS LOAD BEARING, and silent: Play() restarts a playing source from zero and discards a
        // position written just before it, so write-then-Play never moves the source. A running source needs
        // no Play() to seek, which also keeps a re-seek from clicking.
        private static void SeekPlaying(AudioSource source, float localTime)
        {
            if (!source.isPlaying) source.Play();
            source.time = localTime;
        }

        private void Play(AudioSource source, int trackIndex, float localTime)
        {
            CancelScrub(trackIndex);
            SeekPlaying(source, localTime);
            _played[trackIndex] = true;
        }
        // Unconditional, and it cancels any scrub burst in flight: while dragging, every Apply chops the
        // previous burst and starts a fresh one at the new position, so scrubbing follows the cursor.
        private void Pause(AudioSource source, int trackIndex)
        {
            CancelScrub(trackIndex);
            _played[trackIndex] = false;
            source.Pause();
        }

        private async UniTaskVoid ScrubAsync(AudioSource source, int trackIndex, float localTime, float scrubPitch)
        {
            if (scrubPitch == 0f) return;
            var version = ++_scrubVersions[trackIndex];

            source.pitch = scrubPitch;
            SeekPlaying(source, localTime);

            var canceled = await UniTask.WaitForSeconds(_scrubTime, cancellationToken: _cts.Token)
                .SuppressCancellationThrow();
            if (canceled) return;

            // Anything that invalidated this burst (a newer scrub, real playback, a destroyed or reassigned
            // slot) bumped the version. The bounds check comes first: EnsureCapacity may have shrunk the
            // pool.
            if (trackIndex >= _sources.Length || !source || _sources[trackIndex] != source) return;
            if (_scrubVersions[trackIndex] != version) return;

            source.Pause();
            _played[trackIndex] = false;
        }
        private void CancelScrub(int trackIndex) => _scrubVersions[trackIndex]++;

        // A resource whose file failed to load never reaches AudioRegistry (RegistryManager keeps the level
        // open), and a track can outlive its resource: a registry miss is ordinary content, costing that
        // track its sound.
        private void AddClip(AudioSource source, int trackIndex, AudioResourceId audioResourceId)
        {
            _resourceIds[trackIndex] = audioResourceId;
            _played[trackIndex] = false;

            if (!_audioRegistry.TryGetClip(audioResourceId, out var clip))
                BHLogger.LogWarning<AudioProvider>($"No clip registered for {audioResourceId}, " +
                                                   $"track {trackIndex} plays silent");

            source.clip = clip;
            // No time/Play/Pause dance here anymore - it only existed to make UnPause work, and it
            // was what started every newly assigned clip at 0 instead of at its own OffsetTime.
            RequestSeek(trackIndex);
        }
        private void RemoveClip(AudioSource source, int trackIndex)
        {
            _resourceIds[trackIndex] = AudioResourceId.Null;
            _played[trackIndex] = false;

            source.Stop();
            source.clip = null;
        }

        private void Enable(int trackIndex)
        {
            var mixerGroup = _mixerGroups[trackIndex];
            var source = _sources[trackIndex];

            source.outputAudioMixerGroup = mixerGroup;
            source.enabled = true;
        }
        private void Disable(int trackIndex)
        {
            CancelScrub(trackIndex);
            _audioIds[trackIndex] = AudioId.Null;
            _resourceIds[trackIndex] = AudioResourceId.Null;
            _played[trackIndex] = false;
            // The pool outlives a level, so a slot handed to the next one must not start out able to
            // extrapolate from the previous one's anchor. UpdateContent's RequestSeek would cover it,
            // but the invariant belongs where the slot is actually released.
            RequestSeek(trackIndex);
            var source = _sources[trackIndex];

            source.Stop();
            source.clip = null;
            source.outputAudioMixerGroup = null;
            source.enabled = false;
        }
    }
}
