using System;
using BH.Core;
using BH.Core.Models;
using BH.Core.Services;
using BH.GamePlayer.Models;
using BH.GamePlayer.Providers;
using BH.SDK.Models;
using BH.Shared.Utils;
using Unity.Mathematics;

namespace BH.GamePlayer
{
    public class LevelPlayer : IDisposable
    {
        public LevelFrameState LevelFrameState;
        public readonly OverlapDetectionProvider OverlapDetectionProvider;
        public readonly TextCharacterCache TextCharacterCache;

        private readonly LevelFrameStateBuilder _frameStateBuilder;
        private readonly TexturesProvider _texturesProvider;
        private readonly EffectsProvider _effectsProvider;
        private readonly TextsProvider _textsProvider;
        private readonly AudioProvider _audioProvider;
        
        private FrameData _current = new(0f, -1, false, 1f, TimeData.Default);
        
        public LevelPlayer(UserSettings userSettings, ResourceSettings resourceSettings,
            GameResources gameResources, LevelFrameStateSettings stateSettings,
            RegistryManager registryManager, FontCharacterCache fontCharacterCache)
        {
            LevelFrameState = new LevelFrameState(stateSettings);
            TextCharacterCache = new TextCharacterCache(resourceSettings, gameResources, registryManager.Fonts, fontCharacterCache);
            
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
            TextCharacterCache.Dispose();
            
            _frameStateBuilder.Dispose();
            _texturesProvider.Dispose();
            _effectsProvider.Dispose();
            _textsProvider.Dispose();
            _audioProvider.Dispose();
            OverlapDetectionProvider.Dispose();
        }

        public void Simulate(ref LevelState state, FrameData data)
        {
            // Step 1 - build frame
            _frameStateBuilder.Build(ref LevelFrameState, ref state, data);

            // Step 2 - apply frame
            _texturesProvider.Apply(ref LevelFrameState);
            _effectsProvider.Apply(ref LevelFrameState, data);
            _textsProvider.Apply(ref LevelFrameState);
            
            if (!UtilsMath.Approximately(data.Time, _current.Time)
                || !UtilsMath.Approximately(data.Speed, _current.Speed) || data.Play != _current.Play)
            {
                // special case only for audio because "time", "play" and "speed" is important for sources, especially in pause
                
                _audioProvider.Apply(ref LevelFrameState, data);
            }
            
            if (LevelFrameState.FramePlayerData.Value.Collision)
                OverlapDetectionProvider.ForceUpdateData(ref state, ref LevelFrameState);
            
            _current = data;
        }
        public void ClearLevel()
        {
            TextCharacterCache.ClearCache();
            _audioProvider.Clear();
        }
    }
}