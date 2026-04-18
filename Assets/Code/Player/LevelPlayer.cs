using System;
using BH.Player.Renderers;
using Core;
using Core.Services;

namespace BH.Player
{
    public class LevelPlayer : IDisposable
    {
        public LevelFrameState FrameState;

        private readonly LevelFrameStateBuilder _frameStateBuilder;
        private readonly TexturesRenderer _texturesRenderer;
        private readonly EffectsRenderer _effectsRenderer;
        // place for _textRenderer
        private readonly AudioRenderer _audioRenderer;

        private int _currentFrame = -1;
        
        public LevelPlayer(LevelPlayerSettings settings, TextureRegistry textureRegistry, ResourceManager resourceManager)
        {
            FrameState = new LevelFrameState(settings.FrameStateSettings);
            
            _frameStateBuilder = new LevelFrameStateBuilder(settings.FrameStateSettings);
            _texturesRenderer = new TexturesRenderer(settings);
            _effectsRenderer = new EffectsRenderer(settings, textureRegistry);
            _audioRenderer = new AudioRenderer(settings, resourceManager);
        }
        public void Dispose()
        {
            FrameState.Dispose();
            
            _frameStateBuilder.Dispose();
            _texturesRenderer.Dispose();
            _effectsRenderer.Dispose();
            _audioRenderer.Dispose();
        }
        
        public void Simulate(ref LevelState state, LevelFrameData data)
        {
            if (data.Frame == _currentFrame) return;
            _currentFrame = data.Frame;
            
            // Step 1 - build frame
            
            _frameStateBuilder.BuildFrame(ref FrameState, ref state, data);
            
            // Step 2 - render frame
            
            _texturesRenderer.Render(ref FrameState);
            _effectsRenderer.Render(ref FrameState);
            // place for text
            _audioRenderer.Render(ref FrameState, data);
            
            // What needs to simulate (in order)
            // 1. TextureObject
            // 2. EffectObject
            // 3. TextObject
            // 4. Audio
        }
    }
}