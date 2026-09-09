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
    public struct CollisionPointShapeJob : IJobParallelFor
    {
        [ReadOnly] public float2 PositionData;
        
        [ReadOnly] public NativeArray<ObjectId> Ids;
        [ReadOnly] public ShapeIndexSpace ShapeSpace;
        [ReadOnly] public NativeArray<int> ShapeIndex2Index;
        [ReadOnly] public NativeListedHashMap<ShapeId, TriangleShapeState> CompositeShapes;
        [ReadOnly] public NativeArray<RectTransform2D> GlobalTransforms;
        [ReadOnly] public NativeArray<ShapeId> ColliderIds;

        // See CollisionCircleShapeJob for why collision reads Active: the flag it replaced gated
        // drawing only, so a hidden object went on killing the player.
        [ReadOnly] public NativeArray<bool> GlobalActiveMasks;
        
        [NativeDisableParallelForRestriction] public NativeReference<int> HitCounter;
        [NativeDisableParallelForRestriction] public NativeReference<CollisionResult> Result;
        
        public void Execute(int shapeIndex)
        {
            // The two pools sit at opposite ends of one index space, so the slots
            // between them are not objects - see ShapeIndexSpace.
            if (!ShapeSpace.IsLive(shapeIndex)) return;

            if (HitCounter.Value > 0) return;
            
            var colliderId = ColliderIds[shapeIndex];
            if (!colliderId.IsEnabled()) return;
            
            var index = ShapeIndex2Index[shapeIndex];
            if (!GlobalActiveMasks[index]) return;

            var transform = GlobalTransforms[index];
            
            var aabb = transform.GetAABB();
            if (!aabb.Contains(PositionData)) return;

            var compositeShape = CompositeShapes.GetSlice(colliderId);

            math.sincos(transform.rotation, out var sin, out var cos);
            foreach (var triangle in compositeShape)
            {
                var globalTriangle = transform.LocalToGlobalFast(triangle, sin, cos);
                
                var collided = CollisionDetection.PointTriangle(
                    PositionData.x, PositionData.y,
                    globalTriangle.point1.x, globalTriangle.point1.y,
                    globalTriangle.point2.x, globalTriangle.point2.y,
                    globalTriangle.point3.x, globalTriangle.point3.y);

                if (!collided) continue;
                
                if (Interlocked.Increment(ref HitCounter.GetUnsafeRef()) == 1)
                {
                    // The same resolution CollisionCircleShapeJob makes, and its header is where
                    // the reasoning lives. Here it is not an edge case at all: PointTriangle only
                    // reports a hit for a point INSIDE the triangle, so the closest point on it is
                    // always the query point and the centre is always what a caller gets.
                    var point = TriangleUtils.GetClosestPointOnTriangle(PositionData,
                        globalTriangle.point1, globalTriangle.point2, globalTriangle.point3);
                    if (math.length(point - PositionData) <= math.EPSILON)
                        point = transform.GetCenterPoint();

                    Result.Value = new CollisionResult(Ids[index], point);
                }
                return;
            }
        }
    }
}