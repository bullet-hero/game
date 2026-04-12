using System;
using BH.Player.Controllers;
using BH.Player.Jobs;
using BH.Shared.Utils;
using Core;
using Core.Math;
using Core.Models;
using Unity.Jobs;
using Unity.Mathematics;

namespace BH.Player
{
    public class LevelPlayer : IDisposable
    {
        public LevelPlayerData PlayerData;
        public LevelFrameData FrameData;
        
        private readonly LevelState _level;
        private readonly LevelPlayerSettings _settings;
        
        private readonly BatchMaterialRegistry _batchMaterialRegistry;
        private readonly TextureController _textureController;
        private readonly EffectController _effectController;

        private int _currentFrame = -1;
        
        public LevelPlayer(LevelState level, LevelPlayerSettings settings)
        {
            _level = level;
            _settings = settings;
            PlayerData = new LevelPlayerData(settings, _level.Seed);
            FrameData = new LevelFrameData(settings);

            _batchMaterialRegistry = new BatchMaterialRegistry(settings.TextureMaterial);
            PlayerData.BuildTextures(_batchMaterialRegistry, settings);
            
            _textureController = new TextureController(settings);
            _effectController = new EffectController(settings);
        }
        public void Dispose()
        {
            _batchMaterialRegistry.Dispose();
            _textureController.Dispose();
            
            PlayerData.Dispose();
            FrameData.Dispose();
        }
        
        public void Simulate(float time, bool play)
        {
            var frame = FrameUtils.ToFrame(time, _level.Framerate);
            if (frame == _currentFrame) return;
            _currentFrame = frame;
            
            // Step 1 - build frame

            // TODO make FrameJob
            FrameData.IdsGroup.Build(ref _level.IdsGroup, frame);
            FrameData.BuildTheme(_level, frame, time);
            FrameData.BuildCamera(_level, ref PlayerData, _settings, frame, time);
            FrameData.BuildInstancesJob(_level, ref PlayerData, _settings, frame, time);
            
            // Step 2 - render frame
            
            _textureController.Simulate(ref FrameData);
            _effectController.Simulate(ref FrameData, time);
            
            // What needs to simulate (in order)
            // 1. TextureObject
            // 2. EffectObject
            // 3. TextObject
            // 4. Audio
        }
    }
}