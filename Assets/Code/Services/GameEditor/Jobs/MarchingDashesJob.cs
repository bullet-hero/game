using BH.Core.Models.KeyStates;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Models;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Jobs
{
    // Rebuilds every marching-ants dash's transform for the current frame, one worker per LINE (not
    // per dash) - a line owns a contiguous run of dash slots, so the inner loop stays sequential and
    // cache-local while lines fan out across cores.
    //
    // Every write is a plain indexed store into the flat storage behind LevelState's
    // NativeListedHashMaps, using indices MarchingLinesPool resolved once per structural change (see
    // MarchingDashSlot). Two things follow from that, and both are the point of this job existing:
    // the per-dash hash lookups disappear entirely, and the writes can run in parallel at all -
    // going through SetElement would serialize every worker on the same hash map.
    //
    // Distinct dashes are distinct inframe objects, so their four indices are pairwise distinct and
    // no two workers ever touch the same element. The parallel-for range restriction still has to be
    // waived because a worker writes at its dashes' indices, not at its own line index.
#if BH_USE_BURST
    [Unity.Burst.BurstCompile(Unity.Burst.FloatPrecision.Low, Unity.Burst.FloatMode.Fast, OptimizeFor = Unity.Burst.OptimizeFor.Performance)]
#endif
    public struct MarchingDashesJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<MarchingLine> Lines;
        [ReadOnly] public NativeArray<MarchingDashSlot> Dashes;

        [NativeDisableParallelForRestriction] public NativeArray<Float2KeyState> Positions;
        [NativeDisableParallelForRestriction] public NativeArray<FloatKeyState> Rotations;
        [NativeDisableParallelForRestriction] public NativeArray<Float2KeyState> Sizes;

        // Colors only alternate when the crawl crosses a whole cell - roughly once per
        // 1/MarchingLineSpeed seconds - so on almost every frame this whole array goes untouched.
        [NativeDisableParallelForRestriction] public NativeArray<Color4X4KeyState> Colors;
        public bool WriteColors;

        public void Execute(int lineIndex)
        {
            var line = Lines[lineIndex];
            if (!line.IsAlive) return;

            var layout = new DashLayout(line.PointA, line.PointB, line.StepLength, line.Offset);

            // The pool resizes the segment whenever the count changes, so these agree by the time
            // the job runs - clamped anyway so a stale segment can only under-draw, never overrun.
            var count = math.min(layout.Count, line.Segment.Length);

            for (var i = 0; i < count; i++)
            {
                var slot = Dashes[line.Segment.Offset + i];
                if (slot.ObjectId == ObjectId.Null || !slot.IsResolved) continue;

                var (pointA, pointB) = layout.GetSpan(i);
                var (position, rotation, size) = LineChildrenData.BuildSpan(pointA, pointB, line.Thickness);

                Positions[slot.PositionIndex] = new Float2KeyState(position);
                Rotations[slot.RotationIndex] = new FloatKeyState(rotation);
                Sizes[slot.SizeIndex] = new Float2KeyState(size);

                if (!WriteColors) continue;

                var color = ((slot.DashIndex + line.PhaseStep) & 1) == 0 ? line.ColorA : line.ColorB;
                Colors[slot.ColorIndex] = Color4X4KeyState.GetDefault(color);
            }
        }
    }
}
