using System;
using BH.Player.Rendering;
using BH.Shared.Utils;
using Core.Models;
using Unity.Jobs;
using UnityEngine;

namespace BH.Player
{
    public class LevelPlayer : IDisposable
    {
        private readonly LevelInstance _level;
        private readonly TextureInstanceRenderer _textureInstanceRenderer;
        
        private readonly LevelPlayerData _data;
        private readonly JobConstructor _jobConstructor;
        
        public LevelPlayer(LevelInstance level, int maxInstances)
        {
            _level = level;
            _data = new LevelPlayerData(maxInstances, _level.Seed);
            _jobConstructor = new JobConstructor();
        }
        public void Dispose()
        {
            _data.Dispose();
        }

        public void Simulate(float time, bool play)
        {
            var frame = FrameUtils.ToFrame(time, _level.Framerate);
            
            
            // Step 1 - recalculate frame state

            _level.Frame2InstanceId.Query(frame, ref _data.Ids);
            var idsCount = _data.Ids.Length;
            
            if (idsCount == 0)
                return;
            
            var job = _jobConstructor.CreateTransformInstancesJob(_level, frame, time, _data);
            job.Schedule(idsCount, 32).Complete();

            Debug.Log(_data.Pos[0]);
            
            
            // Step 2 - render frame state
            
            // What needs to simulate (in order)
            // 1. TextureObject
            // 2. EffectObject
            // 3. TextObject
            // 4. Audio
        }
    }
}