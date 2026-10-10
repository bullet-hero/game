using System.Runtime.CompilerServices;
using BH.GamePlayer.Bots.Reflex;
using BH.SDK.Rules;
using BH.SDK.Transforms;
using Unity.Mathematics;

namespace BH.GamePlayer.Bots.Warm
{
    // Every pure function the bake and its jobs share. It does NOT restate ReflexMath: cell indexing, uv
    // mapping, the clearance encoding, the sampling margin and the edge term are read from there, so both
    // bots plan against the SAME field. Here: how the level is cut into slots, and what a cell is worth.

    /// <summary> Pure math for the warm bot's bake. </summary>
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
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

        // A slot is FRAMES, not seconds: a bake plans the LEVEL, and a route in level frames is what
        // survives a speed change at runtime (the reflex horizon is real seconds). WARM_BOT.md section 3.

        /// <summary> How many planning slots a level of this length needs at this stride. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int SlotCount(int frameDuration, int stride)
            => frameDuration <= 0 || stride <= 0 ? 0 : (frameDuration + stride - 1) / stride;

        // Anchored on the level's FIRST frame (FrameRules.MinFrame), where a frame becomes an array index:
        // anchoring at zero would leave the last legal frame one slot past the end of the arrays.

        /// <summary> The level frame a slot plans for. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int SlotToFrame(int slot, int stride) => slot * stride + FrameRules.MinFrame;

        /// <summary> The slot a level frame falls in, rounded DOWN - the slot whose plan is already
        /// in force at that frame. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int FrameToSlot(int frame, int stride)
            => stride <= 0 || frame <= FrameRules.MinFrame ? 0 : (frame - FrameRules.MinFrame) / stride;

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

        // A slot must be long enough to cross a cell, or the bot freezes (the only reachable cell is the one
        // it stands in). One cell DIAGONAL, so all eight neighbours are reachable. WARM_BOT.md section 3.

        /// <summary> Frames one slot must span before the avatar can reach a neighbouring cell at
        /// all. Below this the plan can only ever stand still. </summary>
        public static int StrideForCell(float2 cellSize, float walkSpeed, int framerate)
        {
            if (walkSpeed <= 0f || framerate <= 0) return 1;

            var diagonal = math.length(math.abs(cellSize));
            var perFrame = walkSpeed / framerate;
            if (perFrame <= 1e-6f) return MaxResolvedStride;

            return math.clamp((int)math.ceil(diagonal / perFrame), 1, MaxResolvedStride);
        }

        // The cap is a ceiling the stride gives way to; the largest of THREE floors wins (author, geometry,
        // memory). The result is reported: a coarse plan is a weaker promise. WARM_BOT.md section 3.

        /// <summary> The finest stride this level can actually be planned at: the author's own, raised
        /// to what the grid and the memory budget each demand. </summary>
        public static int ResolveStride(int frameDuration, int cellCount, int preferredStride,
            int maxMemoryMb, int geometryStride = 1)
        {
            var stride = math.max(math.max(preferredStride, 1), math.max(geometryStride, 1));
            if (frameDuration <= 0 || cellCount <= 0) return stride;

            var budget = (long)math.max(maxMemoryMb, 1) * 1024L * 1024L;
            var perSlot = (long)cellCount * BytesPerCell;

            // Solved, not stepped by doubling, which would overshoot the stride by up to a factor of two.
            var affordable = (int)math.min(budget / math.max(perSlot, 1L), int.MaxValue);
            if (affordable <= 0) return MaxResolvedStride;

            var required = (frameDuration + affordable - 1) / affordable;
            return math.clamp(math.max(stride, required), 1, MaxResolvedStride);
        }

        #endregion

        #region Cost

        // What a plan trades: a hit costs HitPenalty, anything else a clearance DEFICIT bounded by the
        // influence radius, so HitPenalty above a whole level of maximum discomfort means no route buys a hit
        // with comfort. Above the comfort ceiling a cell costs NOTHING (else the plan migrates forever).

        // TWO clearances go in: only a COLLIDER can damage the avatar, the camera border cannot (it is
        // clamped back inside). The border decides COMFORT only; charging a hit for it makes the bot flee it.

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

        // Grace is a TIE-BREAK and must stay one: three continuous terms (openness, camera, wander) scaled
        // below the smallest real discomfort, bounded by GraceCeiling, so no amount of grace buys a hit or
        // even a tight cell. Why open stretches need it: WARM_BOT.md section 3, "Plan".

        /// <summary> The most the three grace terms can move one cell's cost, in world units. </summary>
        public static float GraceCeiling(float opennessWeight, float influenceRadius,
            float cameraBiasWeight, float wanderWeight)
            => math.max(opennessWeight, 0f) * math.max(influenceRadius, 0f)
               + math.max(cameraBiasWeight, 0f)
               + math.max(wanderWeight, 0f);

        /// <summary> What the three grace terms take off a cell's cost. Never negative on the whole,
        /// and never larger than <see cref="GraceCeiling"/>. </summary>
        public static float GraceReward(float clearance, float influenceRadius, float2 uv,
            float opennessWeight, float cameraBiasWeight, float cameraSweetSpot,
            float2 wanderDirection, float wanderWeight)
        {
            var openness = math.max(opennessWeight, 0f)
                           * math.clamp(clearance, 0f, math.max(influenceRadius, 0f));

            var camera = math.max(cameraBiasWeight, 0f)
                         * ReflexMath.CameraBias(uv, cameraSweetSpot);

            // Centred, so the drift rewards one side of the frame and penalises the other by the same
            // amount - a term that only ever added would move nothing.
            var wander = math.max(wanderWeight, 0f)
                         * math.dot(uv - 0.5f, wanderDirection);

            return openness + camera + wander;
        }

        // Moving costs something only as a TIE-BREAK: above the comfort ceiling every reachable cell ties and
        // two slots differing in the last decimal would pick opposite corners. Bounded by a fraction of ONE
        // SLOT'S REACH (zoom-independent) and an order under the grace terms, so a real reason to drift wins.

        /// <summary> What travelling <paramref name="distance"/> of a slot's <paramref name="reach"/>
        /// adds to a cell's cost. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float StepPenalty(float distance, float reach, float bias)
            => reach <= 0f || bias <= 0f
                ? 0f
                : math.max(bias, 0f) * math.saturate(math.abs(distance) / reach);

        /// <summary> Whether a cost this large means the route is hit at least once. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsHit(float cost, float hitPenalty) => cost >= hitPenalty;

        // Clamped at zero: grace is SUBTRACTED, so a clean route totals slightly negative and floor() of it
        // gave "hits plan -1" in the bake line.

        /// <summary> How many hits a total cost carries, which is what the plan's own answer says
        /// before anything has been verified against real geometry. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int PredictedHits(float totalCost, float hitPenalty)
            => hitPenalty <= 0f ? 0 : math.max((int)math.floor(totalCost / hitPenalty), 0);

        #endregion

        #region Sweep

        // A slot is an INTERVAL and one sample is a snapshot of its first frame: a bullet crossing a cell
        // inside one is invisible, and the verifier keeps rejecting what the planner keeps proposing. Samples
        // span the slot INCLUSIVE of both ends: the hand-over boundary is the gap no neighbour covers.

        /// <summary> The level frame one sub-sample of a slot lands on. </summary>
        public static int SubSampleFrame(int slot, int stride, int sample, int samples)
        {
            var start = SlotToFrame(slot, stride);
            var span = math.max(stride - 1, 0);
            var count = math.max(samples, 1);

            if (count <= 1 || span <= 0) return start;

            var index = math.clamp(sample, 0, count - 1);
            return start + (int)math.round(index * span / (float)(count - 1));
        }

        #endregion

        #region Sub-cell

        // The grid is a distance field, so it knows more than its cell: keep the coarse decision, then place
        // the waypoint CONTINUOUSLY (a corridor between obstacles has a ridge down the middle). A finer grid
        // costs cubically and was reverted. Never overrules the plan: it moves a waypoint INSIDE its choice.

        /// <summary> Where a uv falls in the grid's cell-CENTRE lattice: the lower-left of the four
        /// cells around it, and how far between them it sits. </summary>
        public static void SampleCoord(float2 uv, int2 resolution, out int2 cell, out float2 t)
        {
            var point = uv * (float2)resolution - 0.5f;
            var floor = math.floor(point);

            cell = (int2)floor;
            t = math.saturate(point - floor);
        }

        /// <summary> Bilinear blend of the four cell values around a sample. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Bilinear(float c00, float c10, float c01, float c11, float2 t)
            => math.lerp(math.lerp(c00, c10, t.x), math.lerp(c01, c11, t.x), t.y);

        #endregion

        #region Dash

        // A dash is reach AND i-frames; the i-frames are what make a lethal stretch free to cross. Rounded
        // DOWN, launch slot not counted: the plan may only under-claim. The window is a PARAMETER (constant
        // times the planned dash fraction), never read from AvatarRules here. WARM_BOT.md section 3.

        /// <summary> How many whole planning slots after the launch a dash is certainly untouchable
        /// for. <paramref name="invulnerabilityTime"/> is THIS dash's window, already scaled by its
        /// own fraction. Zero means the dash buys reach and nothing else at this stride. </summary>
        public static int InvulnerableSlots(float invulnerabilityTime, float slotSeconds)
            => invulnerabilityTime <= 0f || slotSeconds <= 0f
                ? 0
                : (int)math.floor(invulnerabilityTime / slotSeconds);

        // Strictly PAST the cooldown, so floor + 1 rather than ceil: a dash also waits for a frame SAMPLED
        // while touchable (AvatarMovement.ExposedSinceDash), and the plan may only ever under-claim.

        /// <summary> How many slots must pass before another dash is taken rather than swallowed.
        /// Rounded UP, and past an exact boundary rather than onto it. </summary>
        public static int CooldownSlots(float cooldown, float slotSeconds)
            => slotSeconds <= 0f
                ? int.MaxValue
                : (int)math.floor(math.max(cooldown, 0f) / slotSeconds) + 1;

        #endregion

        #region Repair

        // A failed stretch is re-planned from further back each attempt (the cause is usually a decision well
        // before the hit), bounded by the author's ceiling and the level's start (every flight is a rebuild).

        /// <summary> The furthest back any hypothesis for a hit at <paramref name="hitSlot"/> will
        /// reach. Exactly as deep as the last attempt needs and no deeper - it is the range the base
        /// route has to be snapshotted over. </summary>
        public static int RepairFloor(int hitSlot, int before, int beforeMax, int passes)
        {
            var reach = math.min(math.max(beforeMax, 0),
                math.max(before, 0) * math.max(passes, 1));
            return math.max(hitSlot - reach, 0);
        }

        /// <summary> Where attempt <paramref name="attempt"/> re-plans from. Attempt 0 is the original
        /// plan, measured over the same stretch the first hypothesis will change. </summary>
        public static int RepairAnchor(int hitSlot, int attempt, int before, int floor)
        {
            var back = math.max(before, 0) * math.max(attempt + 1, 1);
            return math.max(hitSlot - back, math.max(floor, 0));
        }

        #endregion

        #region Reach

        // How far one slot gets you, in world units. The COST FIELD is relaxed over the walk alone: the dash
        // is spent only by the forward walk, never assumed in the field (WARM_BOT.md section 3, "Plan").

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

        // The camera moves between slots, so every conversion names the slot's OWN camera and goes through
        // world space; carrying cell indices across slots drifts with the camera.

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

        #region Following

        // Where the follower aims, as ONE function because there are two followers (the bake's verifier and
        // the runtime driver). A walked leg is PACED, a DASHED leg aims at its far end for the whole slot,
        // since a paced target would launch a sliver of a dash or none. WARM_BOT.md section 3, "Trace".

        /// <summary> Where the avatar should be aimed on <paramref name="frame"/>, travelling the leg
        /// that leaves <paramref name="from"/>. </summary>
        public static float2 RouteTarget(float2 from, float2 to, int fromFrame, int toFrame,
            int frame, bool dash)
        {
            if (dash) return to;

            var span = math.max(toFrame - fromFrame, 1);
            var t = math.saturate((frame - fromFrame) / (float)span);
            return math.lerp(from, to, t);
        }

        #endregion
    }
}