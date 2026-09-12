using System;
using BH.Core;
using BH.GamePlayer.Jobs;
using BH.GamePlayer.Models;
using BH.SDK;
using BH.SDK.Models.Primitives;
using BH.Shared;
using BH.Shared.Profiling;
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
            JobHandle handle;
            using (Profile.OverlapJobs())
            {
                handle = job.Schedule(levelFrameState.FrameIds.ShapeSpace.ScheduleCount, constants.jobInnerBatchCount);
                handle.Complete();
            }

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
            JobHandle handle;
            using (Profile.OverlapJobs())
            {
                handle = job.Schedule(levelFrameState.FrameIds.ShapeSpace.ScheduleCount, constants.jobInnerBatchCount);
                handle.Complete();
            }

            var result = resultRef.Value;
            hitCounterRef.Dispose();
            resultRef.Dispose();
            return result;
        }

        // Ordered front to back before it is handed over, because that order is a property of the
        // ANSWER rather than of whoever asked: two callers sorting it themselves is two chances to
        // sort it differently, and the picker's click-again-to-go-deeper only means anything against
        // a stable one. Sorted over the live prefix alone - the buffer behind it is stale.

        /// <summary> Every ACTIVE object under the point, nearest layer first - by its own drawn
        /// shape or collider where it has one, by its rect otherwise (see PickObjectsJob). Returns
        /// how many were written; the buffer bounds it. </summary>
        /// <param name="pickInvisibleAABB">Ignore silhouettes and pick every object by its whole
        /// rect - the author's own preference (GameEditorSettings.Selection.PickInvisibleAABB).</param>
        /// <param name="effectBounds">Where each live effect's particles are, from
        /// EffectsProvider.CollectBounds. An entry replaces that object's rect as its target; an
        /// empty map is a legal answer and puts every effect back on its own rect.</param>
        public static int PickAll(float2 point, bool pickInvisibleAABB, ref LevelState levelState,
            ref LevelFrameState levelFrameState, NativeHashMap<ObjectId, AABB2D> effectBounds,
            NativeArray<PickResult> buffer)
        {
            var resultsCountRef = new NativeReference<int>(0, Allocator.TempJob);

            var job = new PickObjectsJob
            {
                PositionData = point,
                PickInvisibleAABB = pickInvisibleAABB,

                Ids = levelFrameState.FrameIds.Ids,
                GlobalTransforms = levelFrameState.FrameInstances.GlobalTransforms,
                GlobalActiveMasks = levelFrameState.FrameInstances.GlobalActiveMasks,

                ShapeIds = levelState.ShapeInstances.Shapes,
                ColliderIds = levelState.ShapeInstances.Colliders,
                CompositeShapes = levelState.CompositeShapes.CompositeShapes,
                EffectBounds = effectBounds,

                Results = buffer,
                ResultsCount = resultsCountRef,
            };
            JobHandle handle;
            using (Profile.OverlapJobs())
            {
                handle = job.Schedule(levelFrameState.FrameIds.InstanceCount, constants.jobInnerBatchCount);
                handle.Complete();
            }

            // The job counts every hit and only writes what fits, so more hits than buffer is the
            // one case where the two disagree - clamp before anything reads the array.
            var result = math.min(resultsCountRef.Value, buffer.Length);
            resultsCountRef.Dispose();

            if (result > 1)
                buffer.GetSubArray(0, result).Sort(new PickResult.FrontToBackComparer());

            return result;
        }
    }
}