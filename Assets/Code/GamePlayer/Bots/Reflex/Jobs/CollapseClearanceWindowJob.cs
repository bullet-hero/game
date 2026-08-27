using BH.GamePlayer.Bots.Reflex;
using BH.GamePlayer.Bots.Reflex.Models;
using BH.GamePlayer.Utils;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace BH.GamePlayer.Bots.Reflex.Jobs
{
    // The ring's K slots folded into one grid the bot can read: for every cell, the WORST it gets
    // across the horizon, with a far frame forgiven more than a near one.
    //
    // Cells are addressed in the HEAD slot's uv space and reached in every other slot through that
    // slot's own affine map, so a camera that pans, zooms or rotates across the window still resolves
    // to the same world point in each slot. Doing it the long way - world transform per cell per slot -
    // is tens of thousands of transforms per tick for an answer this gets in one multiply-add.
    //
    // The camera EDGE is resolved here rather than baked into the ring, and that is why it stays
    // exact: it is analytic in uv, so it costs nothing per slot and does not quantize to the grid.
    // A cell that leaves the frame at slot k is therefore a negative EDGE, never a hit - being pushed
    // off screen is not damage, and letting it fire FirstHit would make the bot flee the border as if
    // it were a bullet.

    // THE GATE IS A DEBUGGING SWITCH, AND THESE JOBS OBEY IT LIKE EVERY OTHER ONE. Exempting them was
    // tried and reverted: the number it produced was right and the shape was wrong. `BH_USE_BURST` is
    // renamed out in ProjectSettings because Burst-compiled code is what a debugger cannot step into -
    // NOT for the VFX bug that BuildInstancesJob's TODO blamed for years, which is fixed - so a job
    // that ignores the define is a job the author cannot step into on the day they need to.
    //
    // What the exemption measured is worth keeping, because it is the difference between the two
    // configurations and it is enormous: on weathergirl this job costs 2.8 us per cell managed and
    // about a fortieth of that compiled - `raster max 22.20 ms` against `0.56`, on the same 7500-cell
    // tick. A SHIPPED BUILD HAS BURST ON, so a frame budget argued from a define-off measurement is
    // off by a factor of forty. See Docs/Bots/REFLEX_BOT.md.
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

        // ANSWERED WITH THE PADDED RADIUS, AND SPLITTING THAT OFF WAS MEASURED AND REVERTED. The
        // argument for splitting is good and the measurement disagrees with it: `AvatarRadius` carries
        // the sampling margin because a cell's clearance is sampled at its CENTRE, which reads like
        // the right pessimism for "how much room" and the wrong one for "when does this become
        // lethal". Answering the date with the avatar's real body instead cost volcano five hits and
        // weathergirl one.
        //
        // The reason is that FirstHit is not only a date - it is what `cornered` is made of, and
        // `cornered` is what arms the escape dash and lifts the route's veto. Narrowing it made the
        // bot far less alarmed: escape dashes over a volcano run went from 48 to 19 and `impact` read
        // as infinity through stretches that killed it. The padding is doing real work here too.
        //
        // What the tight-space problem actually needed was the other half of that change, which
        // stands: `cornered` RELAXES the dash's landing check rather than waiving it. See
        // PickReflexTargetJob.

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

                // SATURATED while inside, RAW while outside - see ReflexMath.EdgeClearance for why the
                // asymmetry is the whole point. Saturation is what stops the border being an attractor
                // (its distance peaks in the middle of the frame, so an uncapped term is a pyramid with
                // its apex at the centre); the raw negative branch is what makes a border the camera is
                // about to sweep the bot with count as the wall it really is.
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