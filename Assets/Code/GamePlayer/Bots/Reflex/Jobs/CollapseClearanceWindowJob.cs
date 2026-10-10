using BH.GamePlayer.Bots.Reflex;
using BH.GamePlayer.Bots.Reflex.Models;
using BH.GamePlayer.Utils;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace BH.GamePlayer.Bots.Reflex.Jobs
{
    // The ring's K slots folded into one grid: per cell the WORST over the horizon, a far frame forgiven
    // more than a near one, addressed in the HEAD slot's uv and reached in every other slot through its
    // affine map. A cell leaving the frame is a negative EDGE, never a hit (REFLEX_BOT.md section 5).

    // Gated on BH_USE_BURST like every job here: Burst code is what a debugger cannot step into -
    // NOT for the VFX bug that BuildInstancesJob's TODO blamed for years, which is fixed - so a job
    // that ignores the define cannot be stepped into. REFLEX_BOT.md section 5: 22 ms managed, 0.6 compiled.
#if BH_USE_BURST
    [Unity.Burst.BurstCompile(Unity.Burst.FloatPrecision.Low,
        Unity.Burst.FloatMode.Fast, OptimizeFor = Unity.Burst.OptimizeFor.Performance)]
#endif
    public struct CollapseClearanceWindowJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<int> Ring;
        [ReadOnly] public NativeArray<ReflexSlotMap> Slots;

        [ReadOnly] public int SlotCount;
        [ReadOnly] public int2 Resolution;

        /// <summary> Subtracted from every clearance, so a cell is safe for the whole avatar rather
        /// than for the point at its centre. </summary>
        [ReadOnly] public float AvatarRadius;

        /// <summary> How much the camera's own edge counts as an obstacle: 1 treats the frame border
        /// exactly like a bullet, 0 removes it from the answer entirely. </summary>
        [ReadOnly] public float EdgeWeight;

        /// <summary> Where clearance saturates - also what an unweighted edge and an unknown cell both
        /// resolve to, since both mean "nothing here is a consideration". </summary>
        [ReadOnly] public float InfluenceRadius;

        [WriteOnly] public NativeArray<float> Collapsed;

        // Answered with the PADDED radius: FirstHit is what `cornered` is made of, and splitting the
        // padding off was measured and reverted (REFLEX_BOT.md section 5). `cornered` relaxes the
        // dash's landing check rather than waiving it - see PickReflexTargetJob.

        /// <summary> Earliest slot at which this cell is inside a collider, or int.MaxValue. Only ever
        /// read when the collapsed clearance is negative - it is the "survive longer" tie-break, not a
        /// second opinion about safety. </summary>
        [WriteOnly] public NativeArray<int> FirstHit;

        public void Execute(int index)
        {
            var headUv = ReflexMath.CellCentreUv(ReflexMath.CellOf(index, Resolution), Resolution);

            var worst = float.MaxValue;
            var firstHit = int.MaxValue;

            for (var slot = 0; slot < SlotCount; slot++)
            {
                var map = Slots[slot];
                var uv = ReflexMath.ApplySlotMap(map.M, map.T, headUv);

                // Off this slot's grid entirely: the ring knows nothing about that point, so it is
                // read as clear and the edge term below is left to say what it really means.
                var outside = uv.x < 0f || uv.y < 0f || uv.x > 1f || uv.y > 1f;
                var obstacle = outside
                    ? InfluenceRadius
                    : ReflexMath.DecodeClearance(Ring[map.Base + CellIndexOf(uv)], InfluenceRadius);

                obstacle -= AvatarRadius;
                if (obstacle < 0f && slot < firstHit) firstHit = slot;

                // SATURATED inside, RAW outside (ReflexMath.EdgeClearance): the border must not be an
                // attractor, yet a border the camera is about to sweep the bot with is a real wall.
                var edge = ReflexMath.EdgeClearance(
                    ReflexMath.SignedRectDistance(uv, map.CameraFullSize) - AvatarRadius,
                    EdgeWeight, InfluenceRadius);

                // Forgiven, never absolved: a slot far enough ahead counts for less, but a cell the
                // bot would be KILLED in may not be lifted past zero however far away it is. See
                // ReflexMath.Forgive - getting this wrong is what made the horizon decorative.
                worst = math.min(worst, ReflexMath.Forgive(math.min(obstacle, edge), map.Slack));
            }

            Collapsed[index] = SlotCount > 0 ? worst : InfluenceRadius;
            FirstHit[index] = firstHit;
        }

        private int CellIndexOf(float2 uv)
            => ReflexMath.CellIndex(ReflexMath.ClampCell(ReflexMath.UvToCell(uv, Resolution), Resolution),
                Resolution);
    }
}