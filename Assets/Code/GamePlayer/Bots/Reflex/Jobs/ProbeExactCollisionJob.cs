using BH.Core.Models.Groups;
using BH.Core.Models.States;
using BH.GamePlayer.Models;
using BH.GamePlayer.Utils;
using BH.SDK.Models.Primitives;
using BH.Shared.Collections;
using BH.Shared.Extensions;
using BH.SDK.Transforms;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using vertoker.CollisionDetection2D;

namespace BH.GamePlayer.Bots.Reflex.Jobs
{
    // The exact narrowphase, laid over the grid for a HANDFUL of points (one job for M points, not a call
    // per point). The recipe is copied from CollisionCircleShapeJob so the two cannot disagree about
    // "hit". Why the grid cannot answer it: Docs/Bots/REFLEX_BOT.md section 5.

#if BH_USE_BURST
    [Unity.Burst.BurstCompile(Unity.Burst.FloatPrecision.Low, Unity.Burst.FloatMode.Fast, OptimizeFor =
 Unity.Burst.OptimizeFor.Performance)]
#endif
    public struct ProbeExactCollisionJob : IJobParallelFor
    {
        /// <summary> World points to test, each with the avatar's own circle around it. </summary>
        [ReadOnly] public NativeArray<float2> Points;

        /// <summary> The avatar's REAL collision radius - never the grid's inflated one. The whole
        /// value of this pass is that it measures what the collision system measures. </summary>
        [ReadOnly] public float Radius;

        [ReadOnly] public ShapeIndexSpace ShapeSpace;
        [ReadOnly] public NativeArray<int> ShapeIndex2Index;
        [ReadOnly] public NativeListedHashMap<ShapeId, TriangleShapeState> CompositeShapes;
        [ReadOnly] public NativeArray<RectTransform2D> GlobalTransforms;
        [ReadOnly] public NativeArray<ShapeId> ColliderIds;
        [ReadOnly] public NativeArray<bool> GlobalActiveMasks;

        [WriteOnly] public NativeArray<bool> Blocked;

        // Parallel over POINTS rather than over shapes, which is the opposite of the collision job and
        // is right for the opposite reason: there is one circle there and many here, and a point's
        // answer is its own - no atomics, no shared counter, no early-out to coordinate.

        public void Execute(int index)
        {
            var circle = new CircleCollisionData(Points[index], Radius);
            if (!circle.IsValid())
            {
                Blocked[index] = false;
                return;
            }

            var count = ShapeSpace.ScheduleCount;
            for (var shapeIndex = 0; shapeIndex < count; shapeIndex++)
            {
                // The two pools sit at opposite ends of one index space, so the slots between them
                // are not objects - see ShapeIndexSpace.
                if (!ShapeSpace.IsLive(shapeIndex)) continue;

                var colliderId = ColliderIds[shapeIndex];
                if (!colliderId.IsEnabled()) continue;

                var instanceIndex = ShapeIndex2Index[shapeIndex];
                if (!GlobalActiveMasks[instanceIndex]) continue;

                var transform = GlobalTransforms[instanceIndex];
                if (!transform.GetAABB().Overlaps(circle.AABB)) continue;

                var compositeShape = CompositeShapes.GetSlice(colliderId);
                math.sincos(transform.rotation, out var sin, out var cos);

                foreach (var triangle in compositeShape)
                {
                    var global = transform.LocalToGlobalFast(triangle, sin, cos);
                    if (!CollisionDetection.CircleTriangle(
                            circle.Position.x, circle.Position.y, circle.Radius,
                            global.point1.x, global.point1.y,
                            global.point2.x, global.point2.y,
                            global.point3.x, global.point3.y)) continue;

                    Blocked[index] = true;
                    return;
                }
            }

            Blocked[index] = false;
        }
    }
}
