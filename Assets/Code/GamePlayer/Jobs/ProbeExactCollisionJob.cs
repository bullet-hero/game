using BH.Core.Models.Groups;
using BH.Core.Models.States;
using BH.GamePlayer.Models;
using BH.GamePlayer.Utils;
using BH.SDK.Models.Primitives;
using BH.Shared.Collections;
using BH.Shared.Extensions;
using BH.Shared.Transforms;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using vertoker.CollisionDetection2D;

namespace BH.GamePlayer.Jobs
{
    // THE NARROWPHASE THE BOT NEVER HAD. Everything else it knows comes from a grid, and a grid
    // answers about REGIONS: on these levels the camera reaches 178 units across, so one cell is 5.6
    // world units - fourteen times the avatar's own radius. That is fine for "which way is there room"
    // and useless for "is this exact circle touching that exact triangle right now", which is the
    // question the last two metres are made of. Both corpus levels ended up failing on it.
    //
    // Four attempts to answer it with the grid are recorded in BOT_HISTORY §11 and all four made the
    // bot WORSE, for one reason: it clears as much as it does because the field is optimistic about
    // gaps far smaller than one sample, and every form of conservatism removes those gaps without
    // seeing what actually hit it. Sharpening the grid does not work either - halving the cell still
    // leaves it six times the avatar and doubles the cost.
    //
    // So this is a second, exact source of truth for a HANDFUL of points, laid over the grid rather
    // than replacing it. It is exactly the broadphase/narrowphase split the collision system itself
    // uses, and the recipe below is copied from CollisionCircleShapeJob so the two cannot disagree
    // about what "hit" means.
    //
    // ONE JOB FOR M POINTS, not one call per point. The original plan rejected
    // OverlapDetectionProvider.CollideShapes here because each call allocates two TempJob references
    // and dispatches a job - true, and the reason it was right to reject it for thousands of queries
    // is exactly why it does not apply to thirty-five. Batching them turns "more probe points" from a
    // per-point dispatch into a few more iterations of a loop that is already running, which is what
    // makes the point count a tunable rather than a budget.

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
