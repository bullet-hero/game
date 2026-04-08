using System;
using BH.Player.Controllers;
using BH.Player.Jobs;
using BH.Player.Math;
using BH.Shared.Utils;
using Core;
using Unity.Jobs;
using UnityEngine;

namespace BH.Player
{
    public class LevelPlayer : IDisposable
    {
        private readonly LevelInstance _level;
        private readonly LevelPlayerData _data;
        
        private readonly TextureRegistry _textureRegistry;
        private readonly TextureInstanceController _textureInstanceController;

        private int _currentFrame = -1;
        
        public LevelPlayer(LevelInstance level, LevelPlayerSettings settings)
        {
            _level = level;
            _data = new LevelPlayerData(settings, _level.Seed);

            _textureRegistry = new TextureRegistry(settings.TextureMaterial);
            InitTextures(settings);
            
            _textureInstanceController = new TextureInstanceController(settings);
        }
        public void Dispose()
        {
            _textureInstanceController.Dispose();
            _textureRegistry.Dispose();
            
            _data.Dispose();
        }

        public void InitTextures(LevelPlayerSettings settings)
        {
            foreach (var texturePreset in settings.TexturePresets)
            {
                var batchMaterialID = _textureRegistry.Register(texturePreset);
                _data.TextureIndex2MaterialId.Add((int)batchMaterialID.value);
            }
        }

        public void Simulate(float time, bool play)
        {
            var frame = FrameUtils.ToFrame(time, _level.Framerate);
            if (frame == _currentFrame) return;
            _currentFrame = frame;
            
            // Step 1 - calculate frame state

            CalculateIndexes(frame);
            CalculateTheme(frame, time);
            
            if (_data.HasIds)
            {
                var job = new FrameInstancesJob(_data, _level, frame, time);
                job.Schedule(_data.FrameCount, 32).Complete();
            }
            
            // Step 2 - render frame state
            
            _textureInstanceController.Simulate(_data);
            
            // What needs to simulate (in order)
            // 1. TextureObject
            // 2. EffectObject
            // 3. TextObject
            // 4. Audio
        }

        // TODO optimize it in the future, really not optimal
        private void CalculateIndexes(int frame)
        {
            _level.Frame2Id.Query(frame, ref _data.FrameIds);
            
            _data.FrameMapIndexes.Clear();
            for (var i = 0; i < _data.FrameCount; i++)
                _data.FrameMapIndexes.Add(_data.FrameIds[i], i);
            
            for (var i = 0; i < _data.FrameCount; i++)
            {
                var pid = _level.Id2ParentId[_data.FrameIds[i]];
                _data.FrameParentIndexes[i] = pid == 0 ? -1 : _data.FrameMapIndexes[pid];
            }
        }

        private void CalculateTheme(int frame, float time)
        {
            _data.ThemeMatrix = FrameMath.GetTheme(frame, time, ref _level.ThemeKeys, ref _level.Themes);
        }
    }
}