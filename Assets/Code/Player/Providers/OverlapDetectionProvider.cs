using System;
using BH.Player.Jobs;
using BH.Player.Models;
using Core;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace BH.Player.Providers
{
    public class OverlapDetectionProvider : IDisposable
    {
        private NativeReference<bool> _isCollided;
        public bool IsCollided => _isCollided.Value;
        public PlayerCollisionData PlayerData { get; private set; }
        
        public OverlapDetectionProvider()
        {
            _isCollided = new NativeReference<bool>(false, Allocator.Persistent);
        }
        public void Dispose()
        {
            _isCollided.Dispose();
        }
        
        public void UpdateOverlap(float2 position, float radius)
        {
            PlayerData = new PlayerCollisionData(position, radius);
            _isCollided.Value = false;
        }

        public void Update(ref LevelState state, ref LevelFrameState levelState, LevelPlayer.FrameData data)
        {
            var job = new CollisionTextureJob
            {
                PlayerData = PlayerData,
                IdsFrame = levelState.FrameIds,
                Colliders = state.Colliders,
                InstancesFrame = levelState.FrameInstances,
                TextureInstancesFrame = levelState.FrameTextureInstances,
                IsCollided = _isCollided,
            };
            var handle = job.Schedule(levelState.FrameIds.TextureInstanceCount, 32);
            handle.Complete();
        }
    }
}