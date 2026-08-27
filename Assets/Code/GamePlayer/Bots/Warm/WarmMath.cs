using System.Runtime.CompilerServices;
using BH.GamePlayer.Bots.Reflex;
using BH.Shared.Transforms;
using Unity.Mathematics;

namespace BH.GamePlayer.Bots.Warm
{
    // EVERY PURE FUNCTION THE BAKE AND ITS JOBS SHARE, the same role ReflexMath plays for the other
    // bot - and this file deliberately does NOT restate anything that one already answers. Cell
    // indexing, world/uv mapping, the clearance encoding, the sampling margin and the edge term are
    // all read straight out of ReflexMath: the two bots plan against the SAME field, produced by the
    // same rasterizer, and a second copy of that arithmetic would let them disagree about what a
    // clearance of 3 means while both calling it clearance.
    //
    // What is here is what only a whole-level plan needs: how the level is cut into slots, how much
    // that costs, and what one cell is worth to a plan that must not be hit.

    /// <summary> Pure math for the warm bot's bake. </summary>
    public static class WarmMath
    {
        /// <summary> Bytes one cell costs for the whole bake: the clearance grid it is rasterized
        /// into, plus the cost-to-end the plan relaxes over it. </summary>
        public const int BytesPerCell = sizeof(int) + sizeof(float);

        /// <summary> The coarsest plan that is still a plan. A level long enough to need more than
        /// this on the budget it was given is planned at this and nothing worse - past here the slots
        /// are so far apart that what happens between two of them is anyone's guess, and pretending
        /// otherwise is the failure mode this whole design exists to avoid. </summary>
        public const int MaxResolvedStride = 256;

        #region Slots

        // A SLOT IS FRAMES, NOT SECONDS, and that is not the choice the reflex bot made. Its horizon
        // is fixed in REAL seconds because it reacts in real time and its window has to mean the same
        // thing at every playback speed. A bake has no playback speed: it plans the LEVEL, which is a
        // fixed number of frames whatever anyone later plays it at, and a route in level frames is
        // exactly what survives a speed change at runtime.

        /// <summary> How many planning slots a level of this length needs at this stride. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int SlotCount(int frameDuration, int stride)
            => frameDuration <= 0 || stride <= 0 ? 0 : (frameDuration + stride - 1) / stride;

        /// <summary> The level frame a slot plans for. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int SlotToFrame(int slot, int stride) => slot * stride;

        /// <summary> The slot a level frame falls in, rounded DOWN - the slot whose plan is already
        /// in force at that frame. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int FrameToSlot(int frame, int stride)
            => stride <= 0 ? 0 : (frame < 0 ? 0 : frame / stride);

        /// <summary> How long one slot lasts, in level seconds. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float SlotSeconds(int stride, int framerate)
            => framerate <= 0 ? 0f : stride / (float)framerate;

        #endregion

        #region Memory

        /// <summary> What a bake of this shape would hold, in bytes. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long BakeBytes(int slots, int cellCount)
            => (long)slots * cellCount * BytesPerCell;

        // THE CAP IS A CEILING, NOT AN INTENTION, and the stride is what gives way to it. The
        // alternative - refusing to bake a level that does not fit - would make the bot silently
        // unavailable on exactly the long levels a baked route is most worth having on, and the
        // alternative to THAT, dropping the grids and rebuilding them for the plan, doubles a sweep
        // that is already the whole cost.
        //
        // The number it lands on is reported rather than hidden: a coarse plan on a long level is a
        // weaker promise, and the bake says so instead of quietly making one it cannot keep.

        /// <summary> The coarsest-but-one stride this level fits the memory budget at: the author's
        /// own, raised only as far as it has to be. </summary>
        public static int ResolveStride(int frameDuration, int cellCount, int preferredStride,
            int maxMemoryMb)
        {
            var stride = math.max(preferredStride, 1);
            if (frameDuration <= 0 || cellCount <= 0) return stride;

            var budget = (long)math.max(maxMemoryMb, 1) * 1024L * 1024L;
            var perSlot = (long)cellCount * BytesPerCell;

            // How many slots the budget affords, and therefore how far apart they have to be. Solved
            // rather than stepped: a loop doubling the stride would overshoot by up to a factor of
            // two, which on a device that only just fits is the difference between a plan and a much
            // worse one.
            var affordable = (int)math.min(budget / math.max(perSlot, 1L), int.MaxValue);
            if (affordable <= 0) return MaxResolvedStride;

            var required = (frameDuration + affordable - 1) / affordable;
            return math.clamp(math.max(stride, required), 1, MaxResolvedStride);
        }

        #endregion

        #region Cost

        // WHAT A PLAN IS WILLING TO TRADE, and the whole promise rides on this one comparison. A hit
        // costs HitPenalty; everything else costs a clearance DEFICIT, which is bounded above by the
        // influence radius. So as long as HitPenalty exceeds what a whole level of maximum discomfort
        // can add up to, no route can ever buy one hit with any amount of comfort - which is what
        // "zero damage is the objective, not a preference" has to mean arithmetically.
        //
        // Above the comfort ceiling a cell costs NOTHING rather than a little less. Without the
        // ceiling the plan spends the level migrating towards whatever the roomiest corner happens to
        // be, and oscillates on the boundary wherever the migration is blocked - the reflex bot found
        // that one by playing badly for a week.

        // TWO CLEARANCES GO IN, AND CONFLATING THEM IS A REAL BUG THE REFLEX BOT ALREADY HIT. Only a
        // COLLIDER can damage the avatar; the camera's own border cannot, because the avatar is
        // clamped back inside the frame every simulated frame. So the border decides how COMFORTABLE
        // a cell is - it costs mobility, and a plan that hugs it has nowhere to go when something
        // arrives - while only the obstacle decides whether the cell is a hit. Charging a hit for the
        // border would make the bot flee it like a bullet, and every level with a moving camera would
        // read as unplannable.

        /// <summary> What standing in a cell costs the plan for one slot. </summary>
        /// <param name="obstacle"> Clearance to the nearest COLLIDER, avatar radius already
        /// subtracted. Its sign is the only thing that decides a hit. </param>
        /// <param name="clearance"> The lesser of that and the camera border's own room - what
        /// comfort is measured against. </param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float CellCost(float obstacle, float clearance, float comfort, float hitPenalty)
        {
            if (obstacle <= 0f)
            {
                // The field is signed inside a collider, so a plan that has to cross one still
                // prefers to clip its edge over sitting in its middle. Without the depth term every
                // lethal cell is equally lethal and the least-bad route is chosen by tie-break.
                return hitPenalty - obstacle;
            }

            return math.max(comfort - clearance, 0f);
        }

        /// <summary> Whether a cost this large means the route is hit at least once. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsHit(float cost, float hitPenalty) => cost >= hitPenalty;

        /// <summary> How many hits a total cost carries, which is what the plan's own answer says
        /// before anything has been verified against real geometry. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int PredictedHits(float totalCost, float hitPenalty)
            => hitPenalty <= 0f ? 0 : (int)math.floor(totalCost / hitPenalty);

        #endregion

        #region Reach

        // HOW FAR ONE SLOT GETS YOU, in world units, and it is deliberately the WALK speed alone. The
        // dash belongs to the repair pass - see WarmBotSettings.RepairWithDash for why a cooldown
        // cannot ride in the whole-level plan - so a main-plan edge the avatar could only cross by
        // dashing is an edge the follower cannot actually fly.

        /// <summary> How far the avatar can walk in one slot. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float WalkReach(float walkSpeed, float slotSeconds)
            => math.max(walkSpeed, 0f) * math.max(slotSeconds, 0f);

        /// <summary> How far it gets by spending the dash for part of that slot, and walking the
        /// rest. </summary>
        public static float DashReach(float walkSpeed, float dashSpeed, float dashTime,
            float slotSeconds)
        {
            var dashing = math.min(math.max(dashTime, 0f), math.max(slotSeconds, 0f));
            var walking = math.max(slotSeconds - dashing, 0f);
            return math.max(dashSpeed, 0f) * dashing + math.max(walkSpeed, 0f) * walking;
        }

        /// <summary> The world size of one cell under a camera. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 CellSize(float2 cameraFullSize, int2 resolution)
            => math.abs(cameraFullSize) / math.max((float2)resolution, 1f);

        #endregion

        #region Mapping

        // THE CAMERA MOVES BETWEEN SLOTS, so a cell index means a different world point in each of
        // them. Every conversion therefore names the slot's OWN camera, and a plan that carried cell
        // indices from one slot into another without going through world space would drift with the
        // camera - which reads on screen as the bot walking off a route that was correct.

        /// <summary> Where a slot's cell sits in the world. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 CellToWorld(int2 cell, int2 resolution, in RectTransform2D camera)
            => ReflexMath.UvToWorld(ReflexMath.CellCentreUv(cell, resolution), camera);

        /// <summary> Which of a slot's cells a world point falls in, clamped onto the grid. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int2 WorldToCell(float2 point, int2 resolution, in RectTransform2D camera)
            => ReflexMath.ClampCell(
                ReflexMath.UvToCell(ReflexMath.WorldToUv(point, camera), resolution), resolution);

        #endregion
    }
}
