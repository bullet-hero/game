using System.Threading;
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

namespace BH.GamePlayer.Jobs
{
    // The editor's object picker: what is drawn is what is clicked (shape or collider, an effect's particle
    // bounds, else the rect); inactive objects are skipped. The rules: Providers/CLAUDE.md (PickAll).
#if BH_USE_BURST
    [Unity.Burst.BurstCompile(Unity.Burst.FloatPrecision.Low, Unity.Burst.FloatMode.Fast, OptimizeFor = Unity.Burst.OptimizeFor.Performance)]
#endif
    public struct PickObjectsJob : IJobParallelFor
    {
        [ReadOnly] public float2 PositionData;

        /// <summary> Pick every object by its rect alone, silhouettes ignored. </summary>
        [ReadOnly] public bool PickInvisibleAABB;

        [ReadOnly] public NativeArray<ObjectId> Ids;
        [ReadOnly] public NativeArray<RectTransform2D> GlobalTransforms;
        [ReadOnly] public NativeArray<bool> GlobalActiveMasks;

        // Keyed by ObjectId out of LevelState: the frame carries the collider id alone, the drawn one is
        // already a batch mesh id and no triangle of it survives into the frame state.

        /// <summary> What a ShapeObject draws. Its presence is also what makes an object a shape. </summary>
        [ReadOnly] public NativeHashMap<ObjectId, ShapeId> ShapeIds;
        /// <summary> What a ShapeObject is hit by. </summary>
        [ReadOnly] public NativeHashMap<ObjectId, ShapeId> ColliderIds;
        [ReadOnly] public NativeListedHashMap<ShapeId, TriangleShapeState> CompositeShapes;

        // An EFFECT answers with its particles' box, and an ENTRY HERE says so (as ShapeIds' entry makes a
        // shape). Filled per click by EffectsProvider.CollectBounds; an effect with nothing on screen falls
        // back to its rect.

        /// <summary> Where an effect's particles actually are, world space. </summary>
        [ReadOnly] public NativeHashMap<ObjectId, AABB2D> EffectBounds;

        [NativeDisableParallelForRestriction] public NativeArray<PickResult> Results;
        [NativeDisableParallelForRestriction] public NativeReference<int> ResultsCount;

        public void Execute(int index)
        {
            var objectId = Ids[index];
            if (!objectId.IsValid()) return; // no inframe and reserved

            if (!GlobalActiveMasks[index]) return;

            var transform = GlobalTransforms[index];

            // Before the rect, and instead of it: an effect's rect is zero unless somebody authored a
            // size onto it, so testing it first would reject every effect before this branch is
            // reached. Nothing else is tested for it either - particles have no silhouette to walk.
            if (EffectBounds.TryGetValue(objectId, out var particleBounds))
            {
                if (!particleBounds.Contains(PositionData)) return;
            }
            else
            {
                var aabb = transform.GetAABB();
                if (!aabb.Contains(PositionData)) return;

                if (!PickInvisibleAABB && !HitsShape(objectId, transform)) return;
            }

            // The count is incremented even once the buffer is full, so the caller can tell "this is
            // everything" from "this is as much as fit" - the write is what is guarded, not the
            // counter. The caller clamps before reading (see OverlapDetectionProvider.PickAll).
            var lastCount = Interlocked.Increment(ref ResultsCount.GetUnsafeRef()) - 1;
            if (lastCount < Results.Length)
            {
                Results[lastCount] = new PickResult(objectId, transform.layer);
            }
        }

        /// <summary> Does this object's own silhouette contain the point - or does it have no
        /// silhouette to answer with, in which case the rect that got us here stands? </summary>
        private bool HitsShape(ObjectId objectId, RectTransform2D transform)
        {
            if (!ShapeIds.TryGetValue(objectId, out var shapeId)) return true; // not a ShapeObject
            // default rather than ShapeId.Null: a static readonly is a managed load Burst has to
            // special-case, and the two are the same value (Guid.Empty).
            if (!ColliderIds.TryGetValue(objectId, out var colliderId)) colliderId = default;

            math.sincos(transform.rotation, out var sin, out var cos);

            var hasGeometry = false;
            if (HitsGeometry(shapeId, transform, sin, cos, ref hasGeometry)) return true;
            // The two ids are the same value on most objects - the shape is its own hitbox - and
            // re-walking the identical triangle soup would double the cost of every ordinary click.
            if (colliderId != shapeId && HitsGeometry(colliderId, transform, sin, cos, ref hasGeometry)) return true;

            return !hasGeometry;
        }

        // hasGeometry is raised by an id that resolves to real triangles, hit or not: it separates "missed
        // the silhouette" from "no silhouette". A dangling id counts as absent (nothing is drawn for it
        // either).
        private bool HitsGeometry(ShapeId shapeId, RectTransform2D transform,
            float sin, float cos, ref bool hasGeometry)
        {
            if (!shapeId.IsEnabled()) return false;
            if (!CompositeShapes.TryGetSlice(shapeId, out var triangles) || triangles.Length == 0) return false;

            hasGeometry = true;

            foreach (var triangle in triangles)
            {
                var globalTriangle = transform.LocalToGlobalFast(triangle, sin, cos);

                var collided = CollisionDetection.PointTriangle(
                    PositionData.x, PositionData.y,
                    globalTriangle.point1.x, globalTriangle.point1.y,
                    globalTriangle.point2.x, globalTriangle.point2.y,
                    globalTriangle.point3.x, globalTriangle.point3.y);

                if (collided) return true;
            }

            return false;
        }
    }
}
