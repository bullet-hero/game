using System;
using BH.Player.Providers;
using Core;
using Core.Services;
using Core.Utils;

namespace BH.Player
{
    public class LevelPlayer : IDisposable
    {
        public LevelFrameState FrameState;

        private readonly LevelFrameStateBuilder _frameStateBuilder;
        private readonly TextCharacterCache _textCharacterCache;
        
        private readonly TexturesProvider _texturesProvider;
        private readonly EffectsProvider _effectsProvider;
        private readonly TextsProvider _textsProvider;
        private readonly AudioProvider _audioProvider;

        private LevelFrameData _current = new(0f, -1, false, 1f);
        
        public LevelPlayer(LevelPlayerSettings settings, RegistryManager registryManager, FontCharacterCache fontCharacterCache)
        {
            FrameState = new LevelFrameState(settings.FrameStateSettings);
            _textCharacterCache = new TextCharacterCache(settings, registryManager.Fonts, fontCharacterCache);
            
            _frameStateBuilder = new LevelFrameStateBuilder(settings.FrameStateSettings);
            _texturesProvider = new TexturesProvider(settings);
            _effectsProvider = new EffectsProvider(settings, registryManager.Textures);
            _textsProvider = new TextsProvider(settings, registryManager.Fonts);
            _audioProvider = new AudioProvider(settings, registryManager.Audios);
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
        }

        public void Start()
        {
            _textCharacterCache.UpdateCache();
        }
        public void Simulate(ref LevelState state, LevelFrameData data)
        {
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
    }
}