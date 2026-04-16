using System;
using BH.Player.Renderers;
using Core;
using Core.Services;
using UnityEngine;

namespace BH.Player
{
    public class LevelPlayer : IDisposable
    {
        public LevelFrameState FrameState;

        private readonly LevelFrameStateBuilder _frameStateBuilder;
        private readonly TexturesRenderer _texturesRenderer;
        private readonly EffectsRenderer _effectsRenderer;

        private int _currentFrame = -1;
        
        public LevelPlayer(LevelPlayerSettings settings, TextureRegistry textureRegistry)
        {
            FrameState = new LevelFrameState(settings.FrameStateSettings);
            
            _frameStateBuilder = new LevelFrameStateBuilder(settings.FrameStateSettings);
            _texturesRenderer = new TexturesRenderer(settings);
            _effectsRenderer = new EffectsRenderer(settings, textureRegistry);
        }
        public void Dispose()
        {
            FrameState.Dispose();
            
            _frameStateBuilder.Dispose();
            _texturesRenderer.Dispose();
            _effectsRenderer.Dispose();
        }
        
        public void Simulate(ref LevelState state, LevelFrameData data)
        {
            if (data.Frame == _currentFrame) return;
            _currentFrame = data.Frame;
            
            // Step 1 - build frame

            // TODO move parenting stuff to build phase, here (path to normal renderers)
            _frameStateBuilder.BuildFrame(ref FrameState, ref state, data);
            
            // Step 2 - render frame
            
            _texturesRenderer.Render(ref FrameState);
            _effectsRenderer.Render(ref FrameState);
            
            // What needs to simulate (in order)
            // 1. TextureObject
            // 2. EffectObject
            // 3. TextObject
            // 4. Audio
        }
    }
}