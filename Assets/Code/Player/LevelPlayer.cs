using System;
using BH.Player.Controllers;
using BH.Player.Jobs;
using BH.Shared.Utils;
using Core.Models;
using Unity.Jobs;
using UnityEngine;

namespace BH.Player
{
    public class LevelPlayer : IDisposable
    {
        private readonly LevelInstance _level;
        private readonly TextureInstanceController _textureInstanceController;
        private readonly LevelPlayerData _data;

        private int _currentFrame = -1;
        
        public LevelPlayer(LevelInstance level, LevelPlayerSettings settings)
        {
            _level = level;
            _data = new LevelPlayerData(settings.MaxInstances, _level.Seed);
            _textureInstanceController = new TextureInstanceController(settings, _data);
        }
        public void Dispose()
        {
            _data.Dispose();
        }

        public void Simulate(float time, bool play)
        {
            var frame = FrameUtils.ToFrame(time, _level.Framerate);
            if (frame == _currentFrame) return;
            _currentFrame = frame;
            
            // Step 1 - recalculate frame state

            _level.Frame2InstanceId.Query(frame, ref _data.FrameIds);
            
            if (_data.HasIds)
            {
                var job = new TransformInstancesJob(_data, _level, frame, time);
                job.Schedule(_data.FrameCount, 32).Complete();
                
                // Debug.Log(_data.Pos[0]);
            }
            
            // Step 2 - render frame state
            
            _textureInstanceController.Simulate(_data);
            
            // What needs to simulate (in order)
            // 1. TextureObject
            // 2. EffectObject
            // 3. TextObject
            // 4. Audio
        }
    }
}