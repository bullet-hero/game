using System;
using System.Linq;
using BH.Player.Rendering;
using BH.Shared;
using BH.Shared.Utils;
using Core.Models;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Player
{
    public class LevelPlayer : IDisposable
    {
        private readonly LevelInstance _level;
        private readonly int _maxInstances;
        private readonly TextureInstanceRenderer _textureInstanceRenderer;
        
        private readonly JobConstructor _jobConstructor;
        private readonly FastNoise _noise;
        
        private NativeArray<float3> _positions;
        private NativeArray<quaternion> _rotations;
        private NativeArray<float3> _scales;
        
        public LevelPlayer(LevelInstance level, int maxInstances)
        {
            _level = level;
            _maxInstances = maxInstances;
            
            _jobConstructor = new JobConstructor();
            _noise = new FastNoise(_level.Seed);
            _positions = new NativeArray<float3>(maxInstances, Allocator.Persistent);
            _rotations = new NativeArray<quaternion>(maxInstances, Allocator.Persistent);
            _scales = new NativeArray<float3>(maxInstances, Allocator.Persistent);
        }
        public void Dispose()
        {
            _positions.Dispose();
            _rotations.Dispose();
            _scales.Dispose();
        }

        public void Simulate(float time, bool play)
        {
            var frame = FrameUtils.ToFrame(time, _level.Framerate);
            
            
            // Step 1 - recalculate frame state

            // TODO unnecessary allocation
            var ids = new NativeArray<int>(_level.Frame2InstanceId.Query(frame).ToArray(), Allocator.TempJob);
            
            if (ids.Length == 0)
            {
                ids.Dispose();
                return;
            }
            
            var job = _jobConstructor.CreateTransformInstancesJob(_level, frame, time, _noise, ids, _positions, _rotations, _scales);
            job.Schedule(ids.Length, 32).Complete();
            ids.Dispose();
            
            Debug.Log(_positions[0]);
            
            
            // Step 2 - render frame state
            
            // What needs to simulate (in order)
            // 1. TextureObject
            // 2. EffectObject
            // 3. TextObject
            // 4. Audio
        }
    }
}