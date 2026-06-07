using System;
using BH.Core;
using BH.GamePlayer.Jobs;
using BH.GamePlayer.Models;
using UniRx;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace BH.GamePlayer.Providers
{
    public class OverlapDetectionProvider : IDisposable
    {
        private readonly Subject<PlayerCollisionResult> _isCollided = new();
        
        public IObservable<PlayerCollisionResult> IsCollided => _isCollided;
        public bool IsPlayerDirty { get; private set; }
        public PlayerCollisionData PlayerData { get; private set; }
        
        public OverlapDetectionProvider()
        {
            
        }
        public void Dispose()
        {
            _isCollided.Dispose();
        }
        
        public void UpdateOverlap(float2 position, float radius)
        {
            var newPlayerData = new PlayerCollisionData(position, radius);
            IsPlayerDirty = !PlayerData.Equals(newPlayerData);
            PlayerData = newPlayerData;
        }
        public void UpdateData(ref LevelState state, ref LevelFrameState levelState)
        {
            if (!IsPlayerDirty) return;
            var collisionResult = CalculateTextures(ref state, ref levelState);
            if (collisionResult.IsCollided) _isCollided.OnNext(collisionResult);
        }
        public void ForceUpdateData(ref LevelState state, ref LevelFrameState levelState)
        {
            IsPlayerDirty = false;
            var collisionResult = CalculateTextures(ref state, ref levelState);
            if (collisionResult.IsCollided) _isCollided.OnNext(collisionResult);
        }
        
        private PlayerCollisionResult CalculateTextures(ref LevelState state, ref LevelFrameState levelState)
        {
            if (!PlayerData.IsValid()) return default;
            
            var shouldStop = new NativeReference<int>(0, Allocator.TempJob);
            var collisionPoint = new NativeReference<float2>(float2.zero, Allocator.TempJob);
            var job = new CollisionTextureJob
            {
                PlayerData = PlayerData,
                IdsFrame = levelState.FrameIds,
                Colliders = state.Colliders,
                InstancesFrame = levelState.FrameInstances,
                TextureInstancesFrame = levelState.FrameTextureInstances,
                ShouldStop = shouldStop,
                CollisionPoint = collisionPoint,
            };
            var handle = job.Schedule(levelState.FrameIds.TextureInstanceCount, 32);
            handle.Complete();
            
            var isCollided = shouldStop.Value == 1;
            var result = new PlayerCollisionResult(isCollided, collisionPoint.Value);
            shouldStop.Dispose();
            collisionPoint.Dispose();
            return result;
        }
    }
}