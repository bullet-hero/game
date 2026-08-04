using System;
using System.Linq;
using BH.Core;
using BH.Core.Models;
using BH.Core.Services.Registries;
using BH.GamePlayer.Models;
using BH.GamePlayer.Models.Audio;
using BH.GamePlayer.Utils;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Models.SettingGroups.Graphics;
using BH.SDK.Rules;
using BH.Shared.Collections;
using BH.Shared.Primitives;
using Cysharp.Threading.Tasks;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Audio;
using Object = UnityEngine.Object;

namespace BH.GamePlayer.Providers
{
    public class AudioProvider : IDisposable
    {
        private readonly AudioRegistry _audioRegistry;
        private readonly AudioSource _prefab;
        private AudioSource[] _sources;
        private readonly AudioMixer[] _mixers;
        private readonly AudioMixerGroup[] _mixerGroups;
        private NativeArray<AudioResourceId> _resourceIds;
        private NativeArray<bool> _played;
        private NativeArray<TrackTimeControl> _timeControls;
        private NativeArray<FixedBitArray64> _masks;

        private readonly Transform _root;
        private readonly bool _useScrubTime;
        private readonly float _scrubTime;
        private readonly float _maxDiffTime;
        private int _currentCount;
        
        public AudioProvider(AudioGraphicsSettings audioSettings, GameResources gameResources,
            AudioRegistry audioRegistry, FrameCapacities capacities)
        {
            _audioRegistry = audioRegistry;
            var maxCount = capacities.Tracks;
            _prefab = gameResources.TrackPrefab;
            _useScrubTime = audioSettings.UseScrub;
            _scrubTime = audioSettings.ScrubTime;
            _maxDiffTime = audioSettings.MaxDiffTime;

            _sources = new AudioSource[maxCount];
            _mixers = gameResources.AudioMixers.ToArray();
            _mixerGroups = gameResources.AudioMixerGroups.ToArray();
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
                var source = _sources[trackIndex];
                if (source) Object.Destroy(source.gameObject);
            }

            Array.Resize(ref _sources, maxCount);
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

                _resourceIds[trackIndex] = AudioResourceId.Null;
                _sources[trackIndex] = source;
                source.enabled = false;
            }
        }
        public void Dispose()
        {
            _resourceIds.Dispose();
            _played.Dispose();
            _timeControls.Dispose();
            _masks.Dispose();
            if (_root) Object.Destroy(_root.gameObject);
        }

        public void Apply(ref LevelFrameState state, FrameData data)
        {
            SetSourcesActive(state.FrameIds.AudioTrackCount);
            UpdateContent(ref state);
            UpdateProperties(ref state, data);
            UpdateSources(ref state, data);
        }
        public void Clear()
        {
            if (!_resourceIds.IsCreated) return;
            SetSourcesActive(0);
        }

        // The per-track "prev == next resourceId" check in UpdateContent only detects a track
        // switching to a DIFFERENT resource - it can't detect the same AudioResourceId now
        // pointing at a different AudioClip instance (e.g. after LevelResourcesService.ReimportAudio
        // destroys the old clip and registers a fresh one under the same id). Called right after a
        // successful reimport to reassign any track currently playing that resource onto the new clip.
        public void RefreshClip(AudioResourceId audioResourceId)
        {
            for (var trackIndex = 0; trackIndex < _resourceIds.Length; trackIndex++)
            {
                if (_resourceIds[trackIndex] != audioResourceId) continue;
                _sources[trackIndex].clip = _audioRegistry.GetClip(audioResourceId);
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
        private void UpdateContent(ref LevelFrameState state)
        {
            for (var trackIndex = 0; trackIndex < _currentCount; trackIndex++)
            {
                var prevResourceId = _resourceIds[trackIndex];
                var nextResourceId = state.FrameAudio.AudioResourceIds[trackIndex];
                if (prevResourceId == nextResourceId) continue;
                
                var source = _sources[trackIndex];
                ResetTimeControl(trackIndex);
                RemoveClip(source, trackIndex);
                AddClip(source, trackIndex, nextResourceId);
                // Debug.Log($"set clip to index {trackIndex}, prev: {prevResourceId}, next: {nextResourceId}");
            }
        }
        // Editor-only override: forces every track silent regardless of its own keyframed volume,
        // without touching FrameAudio.Volumes itself (so nothing needs to be restored/re-simulated
        // when unmuted - the next UpdateProperties call just reads the real volume again). Set by
        // Services.GameEditor's EditorAudioMuteService, which also resets this to false on its own
        // Dispose so the mute can never leak past the level editor's own lifetime.
        public bool Muted { get; set; }

        private void UpdateProperties(ref LevelFrameState state, FrameData data)
        {
            for (var trackIndex = 0; trackIndex < _currentCount; trackIndex++)
            {
                var source = _sources[trackIndex];
                source.pitch = data.Speed;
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
        private void UpdateSources(ref LevelFrameState state, FrameData data)
        {
            for (var trackIndex = 0; trackIndex < _currentCount; trackIndex++)
            {
                var source = _sources[trackIndex];
                if (!source.clip) continue;
                
                if (!IsValidLocalTime(ref state, source, trackIndex))
                {
                    Pause(source, trackIndex);
                    continue;
                }
                UpdateTimeControl(data, trackIndex);
                
                // Debug.Log($"index: {trackIndex}, prev: {IsPlaying(trackIndex)}, next: {data.Play}");
                
                // special case if AudioSource want to Stop() by itself
                if (!source.isPlaying)
                {
                    UpdateLocalTime(ref state, source, trackIndex);
                    source.Play();
                    Pause(source, trackIndex);
                }
                
                if (IsPlaying(trackIndex))
                {
                    if (!data.Play)
                    {
                        Pause(source, trackIndex);
                    }
                }
                else
                {
                    if (data.Play)
                    {
                        UnPause(source, trackIndex);
                    }
                }
                
                if (_timeControls[trackIndex].HasTimeDiff)
                {
                    UpdateLocalTime(ref state, source, trackIndex);
                    if (_useScrubTime && IsPaused(trackIndex))
                    {
                        UnPause(source, trackIndex);
                        ScrubPauseAsync(source, trackIndex).Forget();
                    }
                }
            }
        }

        // Utils

        private float GetVolume(int trackIndex, ref LevelFrameState state) =>
            Muted ? 0f : state.FrameAudio.Volumes[trackIndex];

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
        
        private void UpdateLocalTime(ref LevelFrameState state, AudioSource source, int trackIndex)
        {
            // var length = source.clip.length;
            var localTime = state.FrameAudio.AudioLocalTimes[trackIndex];
            // if (localTime >= length || localTime < 0) return;
            // localTime = math.clamp(localTime, 0, length);
            
            // Debug.Log($"index: {trackIndex}, source: {source.time:F4}, predicted: {localTime:F4}");
            source.time = localTime;
        }

        private bool IsValidLocalTime(ref LevelFrameState state, AudioSource source, int trackIndex)
        {
            var length = source.clip.length;
            var localTime = state.FrameAudio.AudioLocalTimes[trackIndex];
            return localTime >= 0 && localTime < length;
        }
        
        private bool IsPlaying(int trackIndex) => _played[trackIndex];
        private bool IsPaused(int trackIndex) => !_played[trackIndex];
        
        private void UpdateTimeControl(FrameData data, int trackIndex)
        {
            var timeControl = _timeControls[trackIndex];
            timeControl.UpdateTime(data, _maxDiffTime);
            _timeControls[trackIndex] = timeControl;
        }
        private void ResetTimeControl(int trackIndex)
        {
            var timeControl = _timeControls[trackIndex];
            timeControl.ResetTime();
            _timeControls[trackIndex] = timeControl;
        }
        
        // Audio

        private async UniTaskVoid ScrubPauseAsync(AudioSource source, int trackIndex)
        {
            await UniTask.WaitForSeconds(_scrubTime);
            Pause(source, trackIndex);
        }
        private void Pause(AudioSource source, int trackIndex)
        {
            _played[trackIndex] = false;
            source.Pause();
        }
        private void UnPause(AudioSource source, int trackIndex)
        {
            _played[trackIndex] = true;
            source.UnPause();
        }

        private void AddClip(AudioSource source, int trackIndex, AudioResourceId audioResourceId)
        {
            _resourceIds[trackIndex] = audioResourceId;
            _played[trackIndex] = false;
            var clip = _audioRegistry.GetClip(audioResourceId);
            
            source.clip = clip;
            source.time = 0f;
            source.Play();
            source.Pause();
        }
        private void RemoveClip(AudioSource source, int trackIndex)
        {
            _resourceIds[trackIndex] = AudioResourceId.Null;
            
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
            _resourceIds[trackIndex] = AudioResourceId.Null;
            var source = _sources[trackIndex];
            
            source.Stop();
            source.clip = null;
            source.outputAudioMixerGroup = null;
            source.enabled = false;
        }
    }
}