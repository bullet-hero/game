using System;
using BH.Core;
using BH.GamePlayer.Jobs;
using BH.GamePlayer.Models;
using BH.Shared;
using UniRx;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace BH.GamePlayer.Providers
{
    public class OverlapDetectionProvider : IDisposable
    {
        private readonly Subject<CollisionResult> _isCollided = new();
        
        public IObservable<CollisionResult> IsCollided => _isCollided;
        public bool IsPlayerDirty { get; private set; }
        public CircleCollisionData CircleData { get; private set; }
        
        public OverlapDetectionProvider()
        {
            
        }
        public void Dispose()
        {
            _isCollided.Dispose();
        }
        
        public void UpdateOverlap(float2 position, float radius)
        {
            var newPlayerData = new CircleCollisionData(position, radius);
            IsPlayerDirty = !CircleData.Equals(newPlayerData);
            CircleData = newPlayerData;
        }
        public void UpdateData(ref LevelState state, ref LevelFrameState levelState)
        {
            if (!IsPlayerDirty) return;
            var collisionResult = CollideTextures(CircleData, ref state, ref levelState);
            if (collisionResult.IsCollided) _isCollided.OnNext(collisionResult);
        }
        public void ForceUpdateData(ref LevelState state, ref LevelFrameState levelState)
        {
            IsPlayerDirty = false;
            var collisionResult = CollideTextures(CircleData, ref state, ref levelState);
            if (collisionResult.IsCollided) _isCollided.OnNext(collisionResult);
        }
        
        public static CollisionResult CollideTextures(float2 point, float radius,
            ref LevelState levelState, ref LevelFrameState levelFrameState)
        {
            var circleData = new CircleCollisionData(point, radius);
            return CollideTextures(circleData, ref levelState, ref levelFrameState);
        }
        private static CollisionResult CollideTextures(CircleCollisionData circleData,
            ref LevelState levelState, ref LevelFrameState levelFrameState)
        {
            if (!circleData.IsValid()) return default;
            
            var hitCounterRef = new NativeReference<int>(0, Allocator.TempJob);
            var resultRef = new NativeReference<CollisionResult>(Allocator.TempJob);
            
            var job = new CollisionCircleTextureJob
            {
                CircleData = circleData,
                
                Ids = levelFrameState.FrameIds.Ids,
                TextureIndex2Index = levelFrameState.FrameIds.TextureIndex2Index,
                CompositeShapes = levelState.Colliders.CompositeShapes,
                GlobalTransforms = levelFrameState.FrameInstances.GlobalTransforms,
                ColliderIds = levelFrameState.FrameTextureInstances.ColliderIds,
                
                HitCounter = hitCounterRef,
                Result = resultRef,
            };
            var handle = job.Schedule(levelFrameState.FrameIds.TextureInstanceCount, constants.jobInnerBatchCount);
            handle.Complete();
            
            var result = resultRef.Value;
            hitCounterRef.Dispose();
            resultRef.Dispose();
            return result;
        }
        
        public static CollisionResult CollideTextures(float2 point,
            ref LevelState levelState, ref LevelFrameState levelFrameState)
        {
            var hitCounterRef = new NativeReference<int>(0, Allocator.TempJob);
            var resultRef = new NativeReference<CollisionResult>(Allocator.TempJob);
            
            var job = new CollisionPointTextureJob
            {
                PositionData = point,
                
                Ids = levelFrameState.FrameIds.Ids,
                TextureIndex2Index = levelFrameState.FrameIds.TextureIndex2Index,
                CompositeShapes = levelState.Colliders.CompositeShapes,
                GlobalTransforms = levelFrameState.FrameInstances.GlobalTransforms,
                ColliderIds = levelFrameState.FrameTextureInstances.ColliderIds,
                
                HitCounter = hitCounterRef,
                Result = resultRef,
            };
            var handle = job.Schedule(levelFrameState.FrameIds.TextureInstanceCount, constants.jobInnerBatchCount);
            handle.Complete();

            var result = resultRef.Value;
            hitCounterRef.Dispose();
            resultRef.Dispose();
            return result;
        }
        
        public static int CollideAll(float2 point, ref LevelFrameState levelFrameState, NativeArray<CollisionResult> buffer)
        {
            var resultsCountRef = new NativeReference<int>(0, Allocator.TempJob);
            
            var job = new CollisionPointMultipleJob
            {
                PositionData = point,
                
                Ids = levelFrameState.FrameIds.Ids,
                GlobalTransforms = levelFrameState.FrameInstances.GlobalTransforms,
                
                CollisionResults = buffer,
                ResultsCount = resultsCountRef,
            };
            var handle = job.Schedule(levelFrameState.FrameIds.InstanceCount, constants.jobInnerBatchCount);
            handle.Complete();

            var result = resultsCountRef.Value;
            
            resultsCountRef.Dispose();
            return result;
        }
    }
}