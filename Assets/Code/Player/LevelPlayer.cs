using System;
using BH.Player.Providers;
using BH.Shared.Utils;
using Core;
using Core.Models.Groups;
using Core.Services;
using Core.Utils;

namespace BH.Player
{
    public class LevelPlayer : IDisposable
    {
        public LevelFrameState FrameState;
        public readonly OverlapDetectionProvider OverlapDetectionProvider;

        private readonly LevelFrameStateBuilder _frameStateBuilder;
        private readonly TextCharacterCache _textCharacterCache;
        
        private readonly TexturesProvider _texturesProvider;
        private readonly EffectsProvider _effectsProvider;
        private readonly TextsProvider _textsProvider;
        private readonly AudioProvider _audioProvider;

        private FrameData _current = new(0f, -1, false, 1f);
        
        public LevelPlayer(LevelPlayerSettings playerSettings, ResourceSettings resourceSettings,
            GameResources gameResources, LevelFrameStateSettings frameStateSettings,
            RegistryManager registryManager, FontCharacterCache fontCharacterCache)
        {
            FrameState = new LevelFrameState(frameStateSettings);
            _textCharacterCache = new TextCharacterCache(playerSettings, resourceSettings, registryManager.Fonts, fontCharacterCache);
            
            _frameStateBuilder = new LevelFrameStateBuilder(frameStateSettings);
            _texturesProvider = new TexturesProvider(playerSettings, gameResources, frameStateSettings);
            _effectsProvider = new EffectsProvider(playerSettings, frameStateSettings, registryManager.Textures);
            _textsProvider = new TextsProvider(playerSettings, frameStateSettings, registryManager.Fonts);
            _audioProvider = new AudioProvider(playerSettings, gameResources, frameStateSettings, registryManager.Audios);
            OverlapDetectionProvider = new OverlapDetectionProvider();
        }
        public void Dispose()
        {
            FrameState.Dispose();
            _textCharacterCache.Dispose();
            
            _frameStateBuilder.Dispose();
            _texturesProvider.Dispose();
            _effectsProvider.Dispose();
            _textsProvider.Dispose();
            _audioProvider.Dispose();
            OverlapDetectionProvider.Dispose();
        }

        public void Start()
        {
            _textCharacterCache.UpdateCache();
        }
        public void Simulate(ref LevelState state, FrameData data)
        {
            // TODO split build process: for level-frame build and real-frame build.
            // TODO Lerp values must update each real-frame, ids must update each level-frame
            if (data.Frame != _current.Frame)
            {
                _current = data;

                // Step 1 - build frame
                _frameStateBuilder.Build(ref FrameState, ref state, data);

                // Step 2 - apply frame
                _texturesProvider.Apply(ref FrameState);
                _effectsProvider.Apply(ref FrameState);
                _textsProvider.Apply(ref FrameState);
                _audioProvider.Apply(ref FrameState, data);
                
                OverlapDetectionProvider.ForceUpdateData(ref state, ref FrameState);
            }
            else if (data.Play != _current.Play || !UtilsMath.Approximately(data.Speed, _current.Speed))
            {
                // special case only for audio because "play" and "speed" is important for sources, especially in pause
                // also don't need to rebuild frame, because frame isn't changed if execution is here
                
                _current = data;
                
                // Step 1 - apply frame, only audio
                _audioProvider.Apply(ref FrameState, data);
            }
        }

        public void UpdateData(ref LevelState state)
        {
            OverlapDetectionProvider.UpdateData(ref state, ref FrameState);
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