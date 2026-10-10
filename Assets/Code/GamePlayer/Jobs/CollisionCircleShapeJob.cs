using System.Threading;
using BH.Core.Models.Groups;
using BH.Core.Models.States;
using BH.GamePlayer.Models;
using BH.GamePlayer.Models.Groups;
using BH.GamePlayer.Utils;
using BH.SDK.Models.Primitives;
using BH.Shared.Collections;
using BH.Shared.Extensions;
using BH.SDK.Transforms;
using BH.Shared.Utils;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using vertoker.CollisionDetection2D;

namespace BH.GamePlayer.Jobs
{
#if BH_USE_BURST
    [Unity.Burst.BurstCompile(Unity.Burst.FloatPrecision.Low, Unity.Burst.FloatMode.Fast, OptimizeFor = Unity.Burst.OptimizeFor.Performance)]
#endif
    public struct CollisionCircleShapeJob : IJobParallelFor
    {
        [ReadOnly] public CircleCollisionData CircleData;
        
        [ReadOnly] public NativeArray<ObjectId> Ids;
        [ReadOnly] public ShapeIndexSpace ShapeSpace;
        [ReadOnly] public NativeArray<int> ShapeIndex2Index;
        [ReadOnly] public NativeListedHashMap<ShapeId, TriangleShapeState> CompositeShapes;
        [ReadOnly] public NativeArray<RectTransform2D> GlobalTransforms;
        [ReadOnly] public NativeArray<ShapeId> ColliderIds;

        // Active gates collision as well as drawing, composed down the chain by BuildInstancesParentingJob:
        // an inactive parent takes its whole subtree out of collision too.
        [ReadOnly] public NativeArray<bool> GlobalActiveMasks;
        
        [NativeDisableParallelForRestriction] public NativeReference<int> HitCounter;
        [NativeDisableParallelForRestriction] public NativeReference<CollisionResult> Result;
        
        // The field is the DIRECTION to be shoved, not the contact, so the object's CENTRE stands in for the
        // closest point (the query point itself inside a triangle). Why: AVATAR_MOVEMENT.md,
        // MOVEMENT_HISTORY.md.
        private static float2 ResolveKnockbackPoint(float2 closest, float2 origin,
            RectTransform2D transform)
            => math.length(closest - origin) <= math.EPSILON ? transform.GetCenterPoint() : closest;

        public void Execute(int shapeIndex)
        {
            // The two pools sit at opposite ends of one index space, so the slots
            // between them are not objects - see ShapeIndexSpace.
            if (!ShapeSpace.IsLive(shapeIndex)) return;

            if (HitCounter.Value > 0) return;
            
            var colliderId = ColliderIds[shapeIndex];
            if (!colliderId.IsEnabled()) return;
            
            var instanceIndex = ShapeIndex2Index[shapeIndex];
            if (!GlobalActiveMasks[instanceIndex]) return;

            var transform = GlobalTransforms[instanceIndex];
            
            var aabb = transform.GetAABB();
            if (!aabb.Overlaps(CircleData.AABB)) return;

            var compositeShape = CompositeShapes.GetSlice(colliderId);

            math.sincos(transform.rotation, out var sin, out var cos);
            foreach (var triangle in compositeShape)
            {
                var globalTriangle = transform.LocalToGlobalFast(triangle, sin, cos);
                
                var collided = CollisionDetection.CircleTriangle(
                    CircleData.Position.x, CircleData.Position.y, CircleData.Radius,
                    globalTriangle.point1.x, globalTriangle.point1.y,
                    globalTriangle.point2.x, globalTriangle.point2.y,
                    globalTriangle.point3.x, globalTriangle.point3.y);

                if (!collided) continue;
                
                if (Interlocked.Increment(ref HitCounter.GetUnsafeRef()) == 1)
                {
                    var point = TriangleUtils.GetClosestPointOnTriangle(CircleData.Position,
                        globalTriangle.point1, globalTriangle.point2, globalTriangle.point3);
                    Result.Value = new CollisionResult(Ids[instanceIndex],
                        ResolveKnockbackPoint(point, CircleData.Position, transform));
                }
                return;
            }
        }
    }
}