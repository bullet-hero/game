using System;
using BH.Player.Controllers;
using Core;
using UnityEngine;

namespace BH.Player
{
    public class LevelPlayer : IDisposable
    {
        public LevelFrameState FrameState;

        private readonly LevelFrameStateBuilder _frameStateBuilder;
        private readonly TextureController _textureController;
        private readonly EffectController _effectController;

        private int _currentFrame = -1;
        
        public LevelPlayer(LevelPlayerSettings settings)
        {
            FrameState = new LevelFrameState(settings.FrameStateSettings);
            
            _frameStateBuilder = new LevelFrameStateBuilder(settings.FrameStateSettings);
            _textureController = new TextureController(settings);
            _effectController = new EffectController(settings);
        }
        public void Dispose()
        {
            FrameState.Dispose();
            
            _frameStateBuilder.Dispose();
            _textureController.Dispose();
            _effectController.Dispose();
        }
        
        public void Simulate(ref LevelState state, LevelFrameData data)
        {
            if (data.Frame == _currentFrame) return;
            _currentFrame = data.Frame;
            
            // Step 1 - build frame

            _frameStateBuilder.BuildFrame(ref FrameState, ref state, data);
            
            // Step 2 - render frame
            
            _textureController.Simulate(ref FrameState);
            _effectController.Simulate(ref FrameState);
            
            // What needs to simulate (in order)
            // 1. TextureObject
            // 2. EffectObject
            // 3. TextObject
            // 4. Audio
        }
    }
}