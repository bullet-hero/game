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
    // The editor's object picker. It used to be AABB-only by decision (PickObjectsAABBJob), on the
    // argument that an author clicks the BOX the handles are drawn around rather than the silhouette
    // inside it. Real geometry made that argument fail in the other direction: a 497-shape library
    // is mostly slices, rings and inversions, so the rect of a quarter-arc or a thin ring is largely
    // empty, and stacked content became unreachable - the click landed on whatever object's padding
    // happened to sit in front. What is drawn is now what is clicked.
    //
    // The rule per object, and the shape of the whole job:
    //
    //   Not a ShapeObject (a bare rect, a text, an effect, a prefab placement) - nothing carries a
    //   silhouette, so the rect IS the object and the AABB stands.
    //   A ShapeObject - its DRAWN shape and its COLLIDER are tested, and either one answers. Neither
    //   derives from the other (see ShapeObject in the SDK), so a telegraph beam drawn but harmless
    //   and an invisible wall with a real hitbox are both reachable by clicking what they are.
    //   A ShapeObject with neither - both ids Null, or dangling with no geometry registered - falls
    //   back to the AABB. Selectability is not lethality and never was: an object carrying no
    //   geometry at all is still ordinary content the author has to be able to reach, and it has
    //   nothing else to be clicked by.
    //
    //   An EFFECT, when the pool could say where its particles are - the box they occupy answers
    //   for it and its rect is not consulted at all. An effect's rect went to zero when an empty
    //   Sizes track stopped reading as a unit square, and a zero rect cannot be clicked; the rect was
    //   never what an author aims at there anyway, which is the older complaint this settles. An
    //   effect the pool could NOT answer for - hidden, culled, or holding no live particles - has no
    //   entry and falls through to its rect like anything else.
    //
    // THAT ONE BRANCH MAKES PICKING A FUNCTION OF WHAT IS ON SCREEN rather than of the level alone:
    // bounds come from the simulation's current state, so the same frame reached two different ways
    // can pick differently. It is already true of how an effect LOOKS in this editor (see
    // EffectTimeData and the provider's scrub handling), so it is consistent rather than new - but
    // every other rule above is a pure function of the model, and this one is not.
    //
    // PickInvisibleAABB (GameEditorSettings, off by default) restores the old behaviour wholesale,
    // for an author who wants the padding back - it is the whole rect for everything, tested before
    // any geometry is looked at. It does NOT rescue the types whose rect is zero: a bare rect and a
    // prefab placement are group nodes and are selected from the hierarchy or a timeline instead.
    //
    // The AABB is still the prefilter in every branch, and that is exact rather than conservative:
    // shape geometry is fitted to its own bounding box and lives inside [-0.5, 0.5] (see
    // ShapeCatalogService), so nothing can be hit outside the rect that contains it.
    //
    // It reads GlobalActiveMasks for the same reason the damage jobs do: Active composes down the
    // parent chain, and an object switched off - or living under a parent that is - is not on
    // screen. Picking one would hand the author an object they cannot see, out of a click on
    // whatever is genuinely under the cursor.
    //
    // Layer, not the contact point, is what a hit carries: what the picker does with a stack is
    // order it front to back, which the contact point cannot answer (see PickResult).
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

        // Keyed by ObjectId out of LevelState rather than read off the frame's own shape index space,
        // because the frame carries the collider id alone - the drawn one is resolved to a batch mesh
        // id by then (BuildInstancesJob) and no triangle of it survives into the frame state. Two map
        // lookups on a click is nothing; growing the per-frame shape group by a second ShapeId array
        // for the editor's sake is not.

        /// <summary> What a ShapeObject draws. Its presence is also what makes an object a shape. </summary>
        [ReadOnly] public NativeHashMap<ObjectId, ShapeId> ShapeIds;
        /// <summary> What a ShapeObject is hit by. </summary>
        [ReadOnly] public NativeHashMap<ObjectId, ShapeId> ColliderIds;
        [ReadOnly] public NativeListedHashMap<ShapeId, TriangleShapeState> CompositeShapes;

        // An effect answers with the box its particles are in, and an ENTRY HERE IS WHAT SAYS SO -
        // the same way ShapeIds' entry is what makes an object a shape, so the job needs no second
        // discriminator. Filled per click by the caller out of the live pool
        // (EffectsProvider.CollectBounds); an effect with nothing on screen has no entry and falls
        // back to its rect, which for an effect is usually nothing at all.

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

        // hasGeometry is raised by an id that resolves to real triangles, whether or not they were
        // hit, and that is what separates "missed the silhouette" from "there is no silhouette".
        // A dangling id - enabled but registered nowhere - counts as absent on purpose: nothing is
        // drawn for it either (BuildInstancesJob resolves it to mesh 0), so falling back to the rect
        // is the only thing that keeps such an object reachable.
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
