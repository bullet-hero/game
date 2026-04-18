using System;
using System.Collections.Generic;
using System.Linq;
using Core.Services;
using Unity.Collections;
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
        private NativeArray<bool> _played;
        
        private int _currentCount;
        
        public AudioRenderer(LevelPlayerSettings settings, ResourceManager resourceManager)
        {
            _resourceManager = resourceManager;
            var maxCount = settings.FrameStateSettings.MaxFrameTracks;
            var prefab = settings.TrackPrefab;
            
            _sources = new AudioSource[maxCount];
            _mixerGroups = settings.StateSettings.AudioMixers.Select(mixer => mixer.outputAudioMixerGroup).ToArray();
            _played = new NativeArray<bool>(maxCount, Allocator.Persistent);
            
            var root = new GameObject("Tracks").transform;
            for (var trackIndex = 0; trackIndex < maxCount; trackIndex++)
            {
                var source = Object.Instantiate(prefab, Vector3.zero, Quaternion.identity, root);
                _sources[trackIndex] = source;
                Disable(trackIndex);
            }
        }
        public void Dispose()
        {
            _played.Dispose();
        }

        public void Render(ref LevelFrameState state, LevelFrameData frameData)
        {
            SetTracksEnabled(state.FrameIds.TrackCount);
            // UpdateProperties
            Simulate(ref state, frameData);
        }
        
        // Steps
        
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
        
        private void Simulate(ref LevelFrameState state, LevelFrameData frameData)
        {
            for (var trackIndex = 0; trackIndex < _currentCount; trackIndex++)
            {
                var source = _sources[trackIndex];
                source.outputAudioMixerGroup = _mixerGroups[trackIndex];
                // source.clip = ?
                // source.time = state.FrameAudio.Timestamps[trackIndex];
                
                var played = _played[trackIndex];
                if (!played && frameData.Play)
                {
                    _played[trackIndex] = true;
                    source.UnPause();
                }
                else if (played && !frameData.Play)
                {
                    _played[trackIndex] = false;
                    source.Pause();
                }
            }
        }
        
        // Utils
        
        // Audio
        
        private void Enable(int trackIndex)
        {
            _played[trackIndex] = false;
            var source = _sources[trackIndex];
            source.Play();
            source.Pause();
            source.time = 0f;
            source.enabled = true;
        }
        private void Disable(int trackIndex)
        {
            _played[trackIndex] = false;
            var source = _sources[trackIndex];
            source.Stop();
            source.clip = null;
            source.enabled = false;
        }
    }
}