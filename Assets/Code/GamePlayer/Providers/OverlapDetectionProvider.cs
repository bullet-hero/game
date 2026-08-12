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
            var collisionResult = CollideShapes(CircleData, ref state, ref levelState);
            if (collisionResult.IsCollided) _isCollided.OnNext(collisionResult);
        }
        public void ForceUpdateData(ref LevelState state, ref LevelFrameState levelState)
        {
            IsPlayerDirty = false;
            var collisionResult = CollideShapes(CircleData, ref state, ref levelState);
            if (collisionResult.IsCollided) _isCollided.OnNext(collisionResult);
        }
        
        public static CollisionResult CollideShapes(float2 point, float radius,
            ref LevelState levelState, ref LevelFrameState levelFrameState)
        {
            var circleData = new CircleCollisionData(point, radius);
            return CollideShapes(circleData, ref levelState, ref levelFrameState);
        }
        private static CollisionResult CollideShapes(CircleCollisionData circleData,
            ref LevelState levelState, ref LevelFrameState levelFrameState)
        {
            if (!circleData.IsValid()) return default;
            
            var hitCounterRef = new NativeReference<int>(0, Allocator.TempJob);
            var resultRef = new NativeReference<CollisionResult>(Allocator.TempJob);
            
            var job = new CollisionCircleShapeJob
            {
                CircleData = circleData,
                
                Ids = levelFrameState.FrameIds.Ids,
                // Without this the job's own ShapeSpace stays default, and IsLive answers false for
                // every index - the pass schedules, walks the whole range and reports no hit ever.
                ShapeSpace = levelFrameState.FrameIds.ShapeSpace,
                ShapeIndex2Index = levelFrameState.FrameIds.ShapeIndex2Index,
                CompositeShapes = levelState.CompositeShapes.CompositeShapes,
                GlobalTransforms = levelFrameState.FrameInstances.GlobalTransforms,
                GlobalActiveMasks = levelFrameState.FrameInstances.GlobalActiveMasks,
                ColliderIds = levelFrameState.FrameShapeInstances.ColliderIds,
                
                HitCounter = hitCounterRef,
                Result = resultRef,
            };
            var handle = job.Schedule(levelFrameState.FrameIds.ShapeSpace.ScheduleCount, constants.jobInnerBatchCount);
            handle.Complete();
            
            var result = resultRef.Value;
            hitCounterRef.Dispose();
            resultRef.Dispose();
            return result;
        }
        
        public static CollisionResult CollideShapes(float2 point,
            ref LevelState levelState, ref LevelFrameState levelFrameState)
        {
            var hitCounterRef = new NativeReference<int>(0, Allocator.TempJob);
            var resultRef = new NativeReference<CollisionResult>(Allocator.TempJob);
            
            var job = new CollisionPointShapeJob
            {
                PositionData = point,
                
                Ids = levelFrameState.FrameIds.Ids,
                // Without this the job's own ShapeSpace stays default, and IsLive answers false for
                // every index - the pass schedules, walks the whole range and reports no hit ever.
                ShapeSpace = levelFrameState.FrameIds.ShapeSpace,
                ShapeIndex2Index = levelFrameState.FrameIds.ShapeIndex2Index,
                CompositeShapes = levelState.CompositeShapes.CompositeShapes,
                GlobalTransforms = levelFrameState.FrameInstances.GlobalTransforms,
                GlobalActiveMasks = levelFrameState.FrameInstances.GlobalActiveMasks,
                ColliderIds = levelFrameState.FrameShapeInstances.ColliderIds,
                
                HitCounter = hitCounterRef,
                Result = resultRef,
            };
            var handle = job.Schedule(levelFrameState.FrameIds.ShapeSpace.ScheduleCount, constants.jobInnerBatchCount);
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