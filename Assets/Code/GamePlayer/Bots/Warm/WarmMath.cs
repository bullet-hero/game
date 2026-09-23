using System.Runtime.CompilerServices;
using BH.GamePlayer.Bots.Reflex;
using BH.SDK.Rules;
using BH.SDK.Transforms;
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

        // A SLOT IS FRAMES, NOT SECONDS, and that is not the choice the reflex bot made. Its horizon
        // is fixed in REAL seconds because it reacts in real time and its window has to mean the same
        // thing at every playback speed. A bake has no playback speed: it plans the LEVEL, which is a
        // fixed number of frames whatever anyone later plays it at, and a route in level frames is
        // exactly what survives a speed change at runtime.

        /// <summary> How many planning slots a level of this length needs at this stride. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int SlotCount(int frameDuration, int stride)
            => frameDuration <= 0 || stride <= 0 ? 0 : (frameDuration + stride - 1) / stride;

        // THE LATTICE IS ANCHORED ON THE LEVEL'S FIRST FRAME, not on zero, and it is the one place
        // in the project where a frame really does become an array index. Slot 0 plans for
        // FrameRules.MinFrame; leaving the anchor at zero would put every slot boundary one frame
        // early and, since SlotCount sizes the arrays off a frame COUNT, leave the last legal frame
        // one slot past the end of them.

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

        // A SLOT HAS TO BE LONG ENOUGH TO CROSS A CELL, AND GETTING THIS WRONG FREEZES THE BOT
        // COMPLETELY. The layer transition can only ever step to a cell the avatar could actually
        // reach inside one slot; if the walk covers less than one cell, the ONLY reachable cell is
        // the one it is standing in, every layer, all level. The plan is then perfectly correct and
        // perfectly useless - a route of identical waypoints - and on screen it reads as the bot
        // standing still rather than as a bug.
        //
        // The numbers are not marginal. Levels here play on cameras tens of world units across -
        // weathergirl's frame is 107 - so a 64-cell grid has cells of 1.67 units, while a move speed
        // of 10 at 60 fps covers 0.33 in a two-frame slot. Five times too short, and it gets worse
        // the wider the camera.
        //
        // THE DIAGONAL RATHER THAN THE SIDE, because a plan that can only step along the axes moves
        // like a rook and reads as jerky. Requiring the diagonal makes all eight neighbours reachable
        // and costs a factor of root two in stride.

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

        // THE CAP IS A CEILING, NOT AN INTENTION, and the stride is what gives way to it. The
        // alternative - refusing to bake a level that does not fit - would make the bot silently
        // unavailable on exactly the long levels a baked route is most worth having on, and the
        // alternative to THAT, dropping the grids and rebuilding them for the plan, doubles a sweep
        // that is already the whole cost.
        //
        // THREE FLOORS, AND THE LARGEST WINS: what the author asked for, what the geometry needs
        // before the plan can move at all, and what the memory allows. The geometry one is not a
        // preference - a stride below it produces a route of identical waypoints - so it is a floor
        // rather than a suggestion, and it usually MAKES the bake cheaper: a coarser slot means
        // fewer of them.
        //
        // The number it lands on is reported rather than hidden: a coarse plan on a long level is a
        // weaker promise, and the bake says so instead of quietly making one it cannot keep.

        /// <summary> The finest stride this level can actually be planned at: the author's own, raised
        /// to what the grid and the memory budget each demand. </summary>
        public static int ResolveStride(int frameDuration, int cellCount, int preferredStride,
            int maxMemoryMb, int geometryStride = 1)
        {
            var stride = math.max(math.max(preferredStride, 1), math.max(geometryStride, 1));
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

        // GRACE IS A TIE-BREAK, AND IT HAS TO STAY ONE. Comfort is a CEILING - above it a cell is
        // not a better place to stand, only a different one - so in any open stretch every reachable
        // cell costs exactly the same, and a plan with nothing to choose between them picks whichever
        // the scan reached first. That is not a stalemate the player sees as calm; it is the bot
        // sitting in whichever corner the loop order favours, for as long as the stretch lasts.
        //
        // So three continuous terms shape the flat regions, and every one of them is scaled to be
        // SMALLER THAN THE SMALLEST REAL DISCOMFORT. They decide between cells that are equally safe
        // and can never decide between one that is safe and one that is not:
        //
        //   OPENNESS - prefer room, uncapped by comfort. What makes the route drift away from a wall
        //              that is not yet dangerous rather than waiting until it is.
        //   CAMERA   - prefer a place in the frame worth idling at. The same term the reflex bot has,
        //              for the same reason: the middle of the frame has the most ways out of it.
        //   WANDER   - a slow drift hashed from the level's own seed, which is what turns "nothing is
        //              happening" from a freeze into movement. Deterministic, so it replays.
        //
        // The whole of it is bounded by GraceCeiling below, and that bound is the contract: a plan can
        // never buy a hit, or even a tight cell, with any amount of grace.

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

        // WHY MOVING COSTS ANYTHING AT ALL, when the whole previous round of work was about making
        // the bot stop standing still. It is not a reluctance to move - it is a TIE-BREAK, and the tie
        // is real: above the comfort ceiling every reachable cell costs exactly the same, so the scan
        // picks whichever it reached first, which is a corner of the kernel. Two slots whose fields
        // differ in the last decimal then pick opposite corners and the route shivers between them.
        //
        // It is bounded by a fraction of ONE SLOT'S REACH rather than by a world distance, so it means
        // the same thing on a camera 20 units across and one 107 across; and it is an order of
        // magnitude under the grace terms, so a genuine reason to drift still wins.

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

        // CLAMPED AT ZERO, and the reason is the grace terms rather than caution. Grace is
        // SUBTRACTED from a cell's cost, so a route that is clear for its whole length accumulates a
        // small NEGATIVE total - and floor() of a small negative is -1, which is how a perfectly
        // clean plan came to report "hits plan -1" in the bake line. A negative count is not a
        // rounding detail there; it is the one number a reader checks first.

        /// <summary> How many hits a total cost carries, which is what the plan's own answer says
        /// before anything has been verified against real geometry. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int PredictedHits(float totalCost, float hitPenalty)
            => hitPenalty <= 0f ? 0 : math.max((int)math.floor(totalCost / hitPenalty), 0);

        #endregion

        #region Sweep

        // A SLOT IS AN INTERVAL AND ONE SAMPLE IS A SNAPSHOT OF ITS FIRST FRAME. Everything that moves
        // inside a slot - which is everything a bullet-hell is made of, and every track carrying a
        // randomized value - is invisible to a plan built that way, and the failure is not a route
        // that looks wrong: it is a route the per-frame verifier keeps rejecting while the re-planner
        // keeps proposing it again, because both read the same blind grid.
        //
        // The samples are spread across the slot INCLUSIVE OF BOTH ENDS, so two samples are its first
        // and last frame rather than its first and middle - the boundary between two slots is where
        // the plan hands over, and leaving it unsampled is the one gap that cannot be covered by the
        // neighbour either.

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

        // THE GRID IS A DISTANCE FIELD, SO IT KNOWS MORE THAN THE CELL IT IS STORED IN, and on a wide
        // camera that difference is the whole playable space. The plan reads cell CENTRES and inflates
        // the avatar by half a cell diagonal so a centre may stand for its cell (ReflexMath
        // .SamplingMargin) - which is right, and on volcano's 178-unit camera means a 2.78-unit cell
        // and, at the twelve sampling radii that setting once carried, an effective radius of 2.17
        // against the 0.2 hitbox that shipped beside them. Ten times too fat: every gap narrower than
        // about four units reads as solid, which is why the plan reported twelve hits on a level a
        // human clears. Both halves have moved since - the hitbox is 0.15 and the radii are down to
        // where the half-cell cap no longer binds - so read those two numbers as the MEASUREMENT that
        // produced this pass, not as what the plan inflates by today.
        //
        // The answer is NOT a finer grid - that costs cubically, and was measured and reverted. It is
        // to keep the coarse decision and then place the actual waypoint CONTINUOUSLY, reading the
        // field between its samples. A rasterized distance field interpolates honestly: where two
        // obstacles leave a corridor, both cell centres read low and the interpolated field has a
        // ridge down the middle of it, which is exactly the line a player takes.
        //
        // This never overrules the plan. It moves a waypoint INSIDE what the plan already chose.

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

        // A DASH IS TWO THINGS AND THE PLAN ONLY EVER USED ONE OF THEM. Reach is the obvious half -
        // on the shipped avatar a dash covers five times what a slot of walking does. The half that
        // matters in the hard places is the i-frames: for dashInvulnerabilityTime the avatar cannot be
        // hit at all, so a stretch the plan calls lethal costs the route NOTHING to cross. The
        // verifier has honoured that from the first version; the planner never asked for it, so the
        // bot went through whole corpus levels without dashing once.
        //
        // ROUNDED DOWN, and the launch slot is not counted. The dash starts somewhere inside its own
        // slot, so only whole slots after it are certainly covered - claiming the partial one would
        // let the plan walk into something on the strength of protection that had already lapsed. The
        // plan may only ever under-claim this window.
        //
        // THE WINDOW IS NOT A CONSTANT ANY MORE, which is why it stays a parameter rather than being
        // read from AvatarRules here. A dash is one shape scaled by AvatarMovement.DashFraction and
        // the i-frames scale with it, so the caller passes DashInvulnerabilityTime times the fraction
        // of the dash IT PLANNED - a planner that asked for the full constant while the game launched
        // a third of a dash would cross a lethal stretch on protection that was never granted.

        /// <summary> How many whole planning slots after the launch a dash is certainly untouchable
        /// for. <paramref name="invulnerabilityTime"/> is THIS dash's window, already scaled by its
        /// own fraction. Zero means the dash buys reach and nothing else at this stride. </summary>
        public static int InvulnerableSlots(float invulnerabilityTime, float slotSeconds)
            => invulnerabilityTime <= 0f || slotSeconds <= 0f
                ? 0
                : (int)math.floor(invulnerabilityTime / slotSeconds);

        // STRICTLY PAST THE COOLDOWN, WHICH IS WHY THIS IS floor + 1 RATHER THAN ceil. The two agree
        // everywhere except where the cooldown divides the slot exactly, and there ceil lands ON it -
        // which used to be enough and no longer is: a dash now also waits for a frame to have been
        // SAMPLED while touchable since the last one (AvatarMovement.ExposedSinceDash), so the
        // earliest legal dash is one verified frame past the cooldown rather than on it. A plan that
        // asked for the exact boundary would have that dash swallowed by the verifier, and a route
        // that assumed a dash it does not get walks into what it meant to cross. This pass may only
        // ever under-claim.

        /// <summary> How many slots must pass before another dash is taken rather than swallowed.
        /// Rounded UP, and past an exact boundary rather than onto it. </summary>
        public static int CooldownSlots(float cooldown, float slotSeconds)
            => slotSeconds <= 0f
                ? int.MaxValue
                : (int)math.floor(math.max(cooldown, 0f) / slotSeconds) + 1;

        #endregion

        #region Repair

        // HOW FAR BACK A FAILED STRETCH IS RE-PLANNED FROM, AND WHY IT WIDENS. A hit is usually the
        // consequence of a decision taken well before it - the route committed to the wrong side of
        // something a second earlier - so a hypothesis confined to the slots immediately in front of
        // the hit is rearranging deck chairs against a wall it cannot avoid. Each attempt therefore
        // reaches one whole RepairSlotsBefore further back than the last, which is what makes it a
        // different question rather than the same one asked twice.
        //
        // AND IT IS BOUNDED, twice over: by the author's own ceiling and by the start of the level.
        // Without a bound one stubborn hit would re-plan an ever larger prefix of the level, and every
        // flight of it costs a rebuild of every frame it covers.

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

        // HOW FAR ONE SLOT GETS YOU, in world units, and the COST FIELD is relaxed over the walk
        // alone. A cooldown is a state dimension and multiplying every layer of a whole-level DP by
        // it is exactly the memory this design cannot afford - so the backward relaxation assumes no
        // dash, and the forward walk spends one only where it lands on a cell that field already
        // calls cheaper. Assuming a dash in the field and not getting it would be the dangerous
        // direction; this is the safe one.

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

        #region Following

        // WHERE THE FOLLOWER AIMS, AND IT IS ONE FUNCTION BECAUSE THERE ARE TWO FOLLOWERS. The bake's
        // own verifier and the runtime driver read the same route through different containers, and a
        // verifier aiming anywhere other than where the driver aims certifies a run nobody makes.
        //
        // A WALKED LEG IS PACED, A DASHED LEG IS NOT, and that difference is forced by the dash the
        // game actually grants. A cursor dash is scaled to the distance it is asked for
        // (AvatarMovement.ResolveDashFraction), and a target lerped along the leg sits a fraction of a
        // walk away at the moment the dash would launch - a sliver of the reach, i.e. a dash a sliver
        // long that spends the cooldown and crosses nothing (on the launch frame itself, a target
        // ON the avatar is no dash at all). Aiming at the leg's far end for the whole of a dashing slot
        // is what makes the dash the plan spent the one the game launches, and it costs nothing when the
        // dash is swallowed: the far end lies on the same straight line the pacing walked along, so a
        // refused dash simply walks that line at walking speed.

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