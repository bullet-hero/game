using System;
using System.Collections.Generic;
using System.Linq;
using BH.Shared.Utils;
using BHSDK.Models.Audio;
using Core.Services;
using Core.Utils;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Audio;
using Object = UnityEngine.Object;

namespace BH.Player.Renderers
{
    public class AudioRenderer : IDisposable
    {
        private readonly ResourceManager _resourceManager;
        
        private readonly AudioSource[] _sources;
        private readonly AudioMixerGroup[] _mixerGroups;
        private NativeArray<int> _resourceIds;
        private NativeArray<bool> _played;

        private readonly float _maxDiffTime;
        private int _currentCount;
        
        public AudioRenderer(LevelPlayerSettings settings, ResourceManager resourceManager)
        {
            _resourceManager = resourceManager;
            var maxCount = settings.FrameStateSettings.MaxFrameTracks;
            var prefab = settings.TrackPrefab;
            _maxDiffTime = settings.AudioMaxDiffTime;
            
            _sources = new AudioSource[maxCount];
            _mixerGroups = settings.StateSettings.AudioMixers.Select(mixer => mixer.outputAudioMixerGroup).ToArray();
            _resourceIds = new NativeArray<int>(maxCount, Allocator.Persistent);
            _played = new NativeArray<bool>(maxCount, Allocator.Persistent);
            
            var root = new GameObject("Tracks").transform;
            for (var trackIndex = 0; trackIndex < maxCount; trackIndex++)
            {
                var source = Object.Instantiate(prefab, Vector3.zero, Quaternion.identity, root);
                
                _resourceIds[trackIndex] = ResourceUtils.UndefinedId;
                _sources[trackIndex] = source;
                source.enabled = false;
            }
        }
        public void Dispose()
        {
            _resourceIds.Dispose();
            _played.Dispose();
        }

        public void Render(ref LevelFrameState state, LevelFrameData frameData)
        {
            UpdateTime(frameData);
            SetTracksEnabled(state.FrameIds.TrackCount);
            UpdateContent(ref state);
            UpdateProperties(ref state, frameData);
            Simulate(ref state, frameData);
        }
        
        // Steps
        
        private float _lastGameTime;
        private float _lastTime;
        private bool _hasTimeDiff;
        
        private void UpdateTime(LevelFrameData frameData)
        {
            var hasTimeDiff = true;
            if (frameData.Play && frameData.Speed != 0f)
            {
                var gameDeltaTime = Time.time - _lastGameTime;
                var predictedDeltaTime = math.abs((frameData.Time - _lastTime) / frameData.Speed);
                hasTimeDiff = !UtilsMath.EqualsEpsilon(gameDeltaTime, predictedDeltaTime, _maxDiffTime);
                Debug.Log($"Game: {gameDeltaTime:F4}, Predicted: {predictedDeltaTime:F4}, diff: {hasTimeDiff}");
                // change only if any difference
            }
            
            _lastGameTime = Time.time;
            _lastTime = frameData.Time;
            _hasTimeDiff = hasTimeDiff;
        }
        
        private void SetTracksEnabled(int count)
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
                var nextResourceId = state.FrameAudio.ResourceIds[trackIndex];
                var prevValid = ResourceUtils.IsValidId(prevResourceId);
                var nextValid = ResourceUtils.IsValidId(nextResourceId);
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
            }
        }
        private void Simulate(ref LevelFrameState state, LevelFrameData frameData)
        {
            for (var trackIndex = 0; trackIndex < _currentCount; trackIndex++)
            {
                var source = _sources[trackIndex];
                var played = _played[trackIndex];
                Debug.Log($"index: {trackIndex}, prev: {played}, next: {frameData.Play}");

                if (played)
                {
                    if (!frameData.Play)
                    {
                        Pause(source, trackIndex);
                    }
                    else if (!source.isPlaying) // special case if AudioSource want to Stop() by itself
                    {
                        source.Play();
                        UpdateTime(ref state, source, trackIndex);
                        UnPause(source, trackIndex);
                    }
                }
                else
                {
                    if (frameData.Play)
                    {
                        UnPause(source, trackIndex);
                    }
                }

                if (_hasTimeDiff)
                {
                    if (!_played[trackIndex])
                    {
                        
                    }
                    UpdateTime(ref state, source, trackIndex);
                }
            }
        }

        // Utils

        private void UpdateTime(ref LevelFrameState state, AudioSource source, int trackIndex)
        {
            var length = source.clip.length;
            
            var localTime = state.FrameAudio.LocalTimes[trackIndex];
            localTime = math.clamp(localTime, 0, length);
            
            Debug.Log($"index: {trackIndex}, source: {source.time}, predicted: {localTime}");
            source.time = localTime;
        }
        
        // Audio
        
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
            _resourceIds[trackIndex] = ResourceUtils.UndefinedId;
            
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
            _resourceIds[trackIndex] = ResourceUtils.UndefinedId;
            var source = _sources[trackIndex];
            
            source.Stop();
            source.clip = null;
            source.outputAudioMixerGroup = null;
            source.enabled = false;
        }
    }
}