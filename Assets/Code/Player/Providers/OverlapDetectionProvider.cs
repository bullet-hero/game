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
        public bool IsCollided { get; private set; }
        public bool IsPlayerDirty { get; private set; }
        public PlayerCollisionData PlayerData { get; private set; }
        
        public OverlapDetectionProvider()
        {
            
        }
        public void Dispose()
        {
            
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
            UpdateImpl(ref state, ref levelState);
        }
        public void ForceUpdateData(ref LevelState state, ref LevelFrameState levelState)
        {
            UpdateImpl(ref state, ref levelState);
            IsPlayerDirty = false;
        }

        private void UpdateImpl(ref LevelState state, ref LevelFrameState levelState)
        {
            IsCollided = CalculateTextures(ref state, ref levelState);
            // TODO add effects
        }

        private bool CalculateTextures(ref LevelState state, ref LevelFrameState levelState)
        {
            var shouldStop = new NativeReference<int>(0, Allocator.TempJob);
            var job = new CollisionTextureJob
            {
                PlayerData = PlayerData,
                IdsFrame = levelState.FrameIds,
                Colliders = state.Colliders,
                InstancesFrame = levelState.FrameInstances,
                TextureInstancesFrame = levelState.FrameTextureInstances,
                ShouldStop = shouldStop,
            };
            var handle = job.Schedule(levelState.FrameIds.TextureInstanceCount, 32);
            handle.Complete();

            var result = shouldStop.Value == 1;
            shouldStop.Dispose();
            return result;
        }
    }
}