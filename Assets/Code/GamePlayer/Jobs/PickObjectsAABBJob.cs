using System.Threading;
using BH.GamePlayer.Models;
using BH.GamePlayer.Utils;
using BH.SDK.Models.Primitives;
using BH.Shared.Extensions;
using BH.Shared.Transforms;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace BH.GamePlayer.Jobs
{
    // The editor's object picker, and the ONE collision pass in this project that is deliberately
    // AABB-only. Everything else here tests real geometry; this must not, for three reasons:
    //
    //   An author clicks the BOX, not the silhouette. The handles, the selection border and every
    //   gizmo already describe the rect, so a click that missed the middle of a ring - or landed
    //   inside the hole of one - would disagree with everything else on screen.
    //   Selectability is not lethality. An object with ColliderId Null kills nobody and is still
    //   ordinary content an author has to be able to reach.
    //   It runs on a click, over every object in the frame, and a rect test is a handful of
    //   instructions - nothing here needs a triangle.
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
    public struct PickObjectsAABBJob : IJobParallelFor
    {
        [ReadOnly] public float2 PositionData;

        [ReadOnly] public NativeArray<ObjectId> Ids;
        [ReadOnly] public NativeArray<RectTransform2D> GlobalTransforms;
        [ReadOnly] public NativeArray<bool> GlobalActiveMasks;

        [NativeDisableParallelForRestriction] public NativeArray<PickResult> Results;
        [NativeDisableParallelForRestriction] public NativeReference<int> ResultsCount;

        public void Execute(int index)
        {
            var objectId = Ids[index];
            if (!objectId.IsValid()) return; // no inframe and reserved

            if (!GlobalActiveMasks[index]) return;

            var transform = GlobalTransforms[index];
            var aabb = transform.GetAABB();
            if (!aabb.Contains(PositionData)) return;

            // The count is incremented even once the buffer is full, so the caller can tell "this is
            // everything" from "this is as much as fit" - the write is what is guarded, not the
            // counter. The caller clamps before reading (see OverlapDetectionProvider.PickAll).
            var lastCount = Interlocked.Increment(ref ResultsCount.GetUnsafeRef()) - 1;
            if (lastCount < Results.Length)
            {
                Results[lastCount] = new PickResult(objectId, transform.layer);
            }
        }
    }
}
