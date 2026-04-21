using System;
using System.Linq;
using BH.Player.Models.Audio;
using BH.Player.Utils;
using BH.Shared.Collections;
using Core.Services;
using Core.Utils;
using Cysharp.Threading.Tasks;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Audio;
using Object = UnityEngine.Object;

namespace BH.Player.Providers
{
    public class AudioProvider : IDisposable
    {
        private readonly ResourceManager _resourceManager;
        
        private readonly AudioSource[] _sources;
        private readonly AudioMixer[] _mixers;
        private readonly AudioMixerGroup[] _mixerGroups;
        private NativeArray<int> _resourceIds;
        private NativeArray<bool> _played;
        private NativeArray<TrackTimeControl> _timeControls;
        private NativeArray<FixedBitArray64> _masks;

        private readonly Transform _root;
        private readonly bool _useScrubTime;
        private readonly float _scrubTime;
        private readonly float _maxDiffTime;
        private int _currentCount;
        
        public AudioProvider(LevelPlayerSettings settings, ResourceManager resourceManager)
        {
            _resourceManager = resourceManager;
            var maxCount = settings.FrameStateSettings.MaxFrameTracks;
            var prefab = settings.TrackPrefab;
            _useScrubTime = settings.UseScrubTime;
            _scrubTime = settings.ScrubTime;
            _maxDiffTime = settings.MaxDiffTime;
            
            _sources = new AudioSource[maxCount];
            _mixers = settings.StateSettings.AudioMixers.ToArray();
            _mixerGroups = settings.StateSettings.AudioMixerGroups.ToArray();
            _resourceIds = new NativeArray<int>(maxCount, Allocator.Persistent);
            _played = new NativeArray<bool>(maxCount, Allocator.Persistent);
            _timeControls = new NativeArray<TrackTimeControl>(maxCount, Allocator.Persistent);
            _masks = new NativeArray<FixedBitArray64>(maxCount, Allocator.Persistent);
            
            _root = new GameObject("Tracks").transform;
            for (var trackIndex = 0; trackIndex < maxCount; trackIndex++)
            {
                var source = Object.Instantiate(prefab, Vector3.zero, Quaternion.identity, _root);
                
                _resourceIds[trackIndex] = ResourceStatic.UndefinedResourceId;
                _sources[trackIndex] = source;
                source.enabled = false;
            }
        }
        public void Dispose()
        {
            Object.Destroy(_root);
            _resourceIds.Dispose();
            _played.Dispose();
            _timeControls.Dispose();
            _masks.Dispose();
        }

        public void Apply(ref LevelFrameState state, LevelFrameData frameData)
        {
            SetSourcesActive(state.FrameIds.TrackCount);
            UpdateTime(frameData);
            UpdateContent(ref state);
            UpdateProperties(ref state, frameData);
            UpdateSources(ref state, frameData);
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
        private void UpdateTime(LevelFrameData frameData)
        {
            for (var trackIndex = 0; trackIndex < _currentCount; trackIndex++)
            {
                var timeControl = _timeControls[trackIndex];
                timeControl.UpdateTime(frameData, _maxDiffTime);
                _timeControls[trackIndex] = timeControl;
            }
        }
        private void UpdateContent(ref LevelFrameState state)
        {
            for (var trackIndex = 0; trackIndex < _currentCount; trackIndex++)
            {
                var prevResourceId = _resourceIds[trackIndex];
                var nextResourceId = state.FrameAudio.AudioResourceIds[trackIndex];
                var prevValid = ResourceStatic.IsValidId(prevResourceId);
                var nextValid = ResourceStatic.IsValidId(nextResourceId);
                var source = _sources[trackIndex];

                if (prevValid)
                {
                    if (nextValid)
                    {
                        if (prevResourceId != nextResourceId)
                        {
                            RemoveClip(source, trackIndex);
                            AddClip(source, trackIndex, nextResourceId);
                        }
                    }
                    else
                    {
                        RemoveClip(source, trackIndex);
                    }
                }
                else
                {
                    if (nextValid)
                    {
                        AddClip(source, trackIndex, nextResourceId);
                    }
                    else
                    {
                        throw new Exception($"Can't reach here");
                    }
                }
            }
        }
        private void UpdateProperties(ref LevelFrameState state, LevelFrameData frameData)
        {
            for (var trackIndex = 0; trackIndex < _currentCount; trackIndex++)
            {
                var source = _sources[trackIndex];
                source.pitch = frameData.Speed;
                source.volume = state.FrameAudio.Volumes[trackIndex];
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
        private void UpdateSources(ref LevelFrameState state, LevelFrameData frameData)
        {
            for (var trackIndex = 0; trackIndex < _currentCount; trackIndex++)
            {
                var source = _sources[trackIndex];
                // Debug.Log($"index: {trackIndex}, prev: {IsPlaying(trackIndex)}, next: {frameData.Play}");
                
                // special case if AudioSource want to Stop() by itself
                if (!source.isPlaying && ValidLocalTime(ref state, source, trackIndex))
                {
                    source.Play();
                    UpdateLocalTime(ref state, source, trackIndex);
                    Pause(source, trackIndex);
                }
                
                if (IsPlaying(trackIndex))
                {
                    if (!frameData.Play)
                    {
                        Pause(source, trackIndex);
                    }
                }
                else
                {
                    if (frameData.Play)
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
            var length = source.clip.length;
            var localTime = state.FrameAudio.AudioLocalTimes[trackIndex];
            localTime = math.clamp(localTime, 0, length);
            
            // Debug.Log($"index: {trackIndex}, source: {source.time:F4}, predicted: {localTime:F4}");
            source.time = localTime;
        }

        private bool ValidLocalTime(ref LevelFrameState state, AudioSource source, int trackIndex)
        {
            var length = source.clip.length;
            var localTime = state.FrameAudio.AudioLocalTimes[trackIndex];
            return localTime >= 0 && localTime < length;
        }
        
        private bool IsPlaying(int trackIndex) => _played[trackIndex];
        private bool IsPaused(int trackIndex) => !_played[trackIndex];
        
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

        private void AddClip(AudioSource source, int trackIndex, int resourceId)
        {
            _resourceIds[trackIndex] = resourceId;
            _played[trackIndex] = false;
            var clip = _resourceManager.GetAudio(resourceId);
            
            source.clip = clip;
            source.time = 0f;
            source.Play();
            source.Pause();
        }
        private void RemoveClip(AudioSource source, int trackIndex)
        {
            _resourceIds[trackIndex] = ResourceStatic.UndefinedResourceId;
            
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
            _resourceIds[trackIndex] = ResourceStatic.UndefinedResourceId;
            var source = _sources[trackIndex];
            
            source.Stop();
            source.clip = null;
            source.outputAudioMixerGroup = null;
            source.enabled = false;
        }
    }
}