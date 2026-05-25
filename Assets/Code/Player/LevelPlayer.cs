using System;
using BH.Core;
using BH.Core.Models.Groups;
using BH.Core.Services;
using BH.Core.Utils;
using BH.Player.Providers;
using BH.SDK.Models;
using BH.Shared.Utils;
using UnityEngine;

namespace BH.Player
{
    public class LevelPlayer : IDisposable
    {
        public LevelFrameState LevelFrameState;
        public readonly OverlapDetectionProvider OverlapDetectionProvider;

        private readonly LevelFrameStateBuilder _frameStateBuilder;
        private readonly TextCharacterCache _textCharacterCache;
        
        private readonly TexturesProvider _texturesProvider;
        private readonly EffectsProvider _effectsProvider;
        private readonly TextsProvider _textsProvider;
        private readonly AudioProvider _audioProvider;
        
        private FrameData _current = new(0f, -1, false, 1f);
        
        public LevelPlayer(UserSettings userSettings, ResourceSettings resourceSettings,
            GameResources gameResources, LevelFrameStateSettings stateSettings,
            RegistryManager registryManager, FontCharacterCache fontCharacterCache)
        {
            LevelFrameState = new LevelFrameState(stateSettings);
            _textCharacterCache = new TextCharacterCache(resourceSettings, gameResources, registryManager.Fonts, fontCharacterCache);
            
            _frameStateBuilder = new LevelFrameStateBuilder(stateSettings);
            _texturesProvider = new TexturesProvider(gameResources, stateSettings);
            _effectsProvider = new EffectsProvider(userSettings.Graphics, gameResources, stateSettings, registryManager.Textures);
            _textsProvider = new TextsProvider(gameResources, stateSettings, registryManager.Fonts);
            _audioProvider = new AudioProvider(userSettings.Graphics.Audio, gameResources, stateSettings, registryManager.Audios);
            OverlapDetectionProvider = new OverlapDetectionProvider();
        }
        public void Dispose()
        {
            LevelFrameState.Dispose();
            _textCharacterCache.Dispose();
            
            _frameStateBuilder.Dispose();
            _texturesProvider.Dispose();
            _effectsProvider.Dispose();
            _textsProvider.Dispose();
            _audioProvider.Dispose();
            OverlapDetectionProvider.Dispose();
        }

        public void Init()
        {
            _textCharacterCache.UpdateCache();
        }
        public void Simulate(ref LevelState state, FrameData data)
        {
            if (!UtilsMath.Approximately(data.Time, _current.Time))
            {
                _current = data;

                // Step 1 - build frame
                _frameStateBuilder.Build(ref LevelFrameState, ref state, data);

                // Step 2 - apply frame
                _texturesProvider.Apply(ref LevelFrameState);
                _effectsProvider.Apply(ref LevelFrameState, data);
                _textsProvider.Apply(ref LevelFrameState);
                _audioProvider.Apply(ref LevelFrameState, data);
                
                OverlapDetectionProvider.ForceUpdateData(ref state, ref LevelFrameState);
            }
            else if (data.Play != _current.Play || !UtilsMath.Approximately(data.Speed, _current.Speed))
            {
                // special case only for audio because "play" and "speed" is important for sources, especially in pause
                // also don't need to rebuild frame, because frame isn't changed if execution is here
                
                _current = data;
                
                // Step 1 - apply frame, only audio
                _audioProvider.Apply(ref LevelFrameState, data);
            }
        }
        public void Simulate2(ref LevelState state, FrameData data)
        {
            if (data.Frame != _current.Frame)
            {
                _current = data;

                // Step 1 - build frame
                _frameStateBuilder.Build(ref LevelFrameState, ref state, data);

                // Step 2 - apply frame
                _texturesProvider.Apply(ref LevelFrameState);
                _effectsProvider.Apply(ref LevelFrameState, data);
                _textsProvider.Apply(ref LevelFrameState);
                _audioProvider.Apply(ref LevelFrameState, data);
                
                OverlapDetectionProvider.ForceUpdateData(ref state, ref LevelFrameState);
            }
            else if (data.Play != _current.Play || !UtilsMath.Approximately(data.Speed, _current.Speed))
            {
                // special case only for audio because "play" and "speed" is important for sources, especially in pause
                // also don't need to rebuild frame, because frame isn't changed if execution is here
                
                _current = data;
                
                // Step 1 - apply frame, only audio
                _audioProvider.Apply(ref LevelFrameState, data);
            }
        }
        public void UpdateData(ref LevelState state)
        {
            OverlapDetectionProvider.UpdateData(ref state, ref LevelFrameState);
        }
        
        public struct FrameData : IEquatable<FrameData>
        {
            public float Time;
            public int Frame;
            public float Speed;
            public bool Play;

            public FrameData(float time, bool play, float speed, ref SettingsGroup settings)
            {
                Time = time;
                Frame = FrameUtils.ToFrame(time, settings.Framerate);
                Speed = speed;
                Play = play && speed != 0;
            }
            public FrameData(float time, int frame, bool play, float speed)
            {
                Time = time;
                Frame = frame;
                Speed = speed;
                Play = play && speed != 0;
            }

            public bool Equals(FrameData other)
            {
                return Time.Equals(other.Time)
                       && Frame == other.Frame
                       && Speed.Equals(other.Speed)
                       && Play == other.Play;
            }
            public override bool Equals(object obj) => obj is FrameData other && Equals(other);
            public override int GetHashCode() => HashCode.Combine(Time, Frame, Speed, Play);
        }
    }
}