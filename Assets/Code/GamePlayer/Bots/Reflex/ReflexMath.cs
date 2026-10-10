using System.Runtime.CompilerServices;
using BH.GamePlayer.Bots.Reflex.Jobs;
using BH.Shared;
using BH.SDK.Rules;
using BH.SDK.Transforms;
using BH.Shared.Utils;
using Unity.Mathematics;

namespace BH.GamePlayer.Bots.Reflex
{
    // Every formula the bot is built out of, stateless and free of native collections, so all of it is
    // reachable from an EditMode test. A grid lives in its own camera's NORMALIZED uv, and a slot is
    // sampled through the transform it was rasterized against. Distances are WORLD units (uv is anisotropic).

    /// <summary>
    /// The bot's pure math: grid spaces, clearance, the decay window, reachability and the tie-breaks.
    /// </summary>
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
    public static class ReflexMath
    {
        /// <summary> Below this a playback speed is not slow, it is stopped - the ring goes frozen and
        /// stops building futures that are all the present. </summary>
        public const float FrozenSpeed = 0.0001f;

        /// <summary> A slot may never step further than this, however fast the level plays. Past it the
        /// window samples so coarsely that a bullet could cross the screen between two slots. </summary>
        public const int MaxStride = 16;

        /// <summary> A camera axis thinner than this is degenerate; every mapping through it would
        /// divide by ~0, so the caller is told to skip the slot instead. </summary>
        public const float MinCameraExtent = 0.0001f;

        #region Grid space

        /// <summary> Is this camera one a grid can be laid over at all? </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsUsableCamera(in RectTransform2D camera)
        {
            var full = math.abs(camera.FullSize);
            return full.x > MinCameraExtent && full.y > MinCameraExtent;
        }

        /// <summary> World point to this camera's normalized space. The centre comes from
        /// GetCenterPoint rather than from `position`, which is the PIVOT - the same point
        /// CollisionUtils.LocalToGlobalFast maps collider triangles through, so a grid and the
        /// colliders inside it cannot drift apart. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 WorldToUv(float2 point, in RectTransform2D camera)
        {
            var local = (point - camera.GetCenterPoint()).RotateVector(-camera.rotation);
            return local / camera.FullSize + 0.5f;
        }

        /// <summary> The inverse of <see cref="WorldToUv"/>. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 UvToWorld(float2 uv, in RectTransform2D camera)
        {
            var local = ((uv - 0.5f) * camera.FullSize).RotateVector(camera.rotation);
            return local + camera.GetCenterPoint();
        }

        // uv_from -> world and world -> uv_to are both affine: one 2x2 plus a translation per slot, not a
        // transform per (cell, slot) pair. M = diag(1/fTo) * R(rotFrom - rotTo) * diag(fFrom);
        // T = 0.5 - M*0.5 + R(-rotTo) * (cFrom - cTo) / fTo (c centre, f full size, R rotation).

        /// <summary> Composes "the world point this uv means in <paramref name="from"/>, read out of
        /// <paramref name="to"/>'s grid" into one affine map. </summary>
        /// <returns> False when either camera is degenerate and no map exists. </returns>
        public static bool ComposeSlotMap(in RectTransform2D from, in RectTransform2D to,
            out float2x2 m, out float2 t)
        {
            m = float2x2.identity;
            t = float2.zero;
            if (!IsUsableCamera(from) || !IsUsableCamera(to)) return false;

            var fFrom = from.FullSize;
            var fTo = to.FullSize;

            math.sincos(from.rotation - to.rotation, out var sin, out var cos);
            m = new float2x2(
                cos * fFrom.x / fTo.x, -sin * fFrom.y / fTo.x,
                sin * fFrom.x / fTo.y, cos * fFrom.y / fTo.y);

            var offset = (from.GetCenterPoint() - to.GetCenterPoint()).RotateVector(-to.rotation) / fTo;
            t = 0.5f - math.mul(m, new float2(0.5f, 0.5f)) + offset;
            return true;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 ApplySlotMap(in float2x2 m, float2 t, float2 uv) => math.mul(m, uv) + t;

        #endregion

        #region Cells

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int CellIndex(int2 cell, int2 resolution) => cell.y * resolution.x + cell.x;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int2 CellOf(int index, int2 resolution)
            => new(index % resolution.x, index / resolution.x);

        /// <summary> Centre of a cell, in uv. Cells are sampled at their centres so a shape's own
        /// bounds can never decide the answer by half a cell. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 CellCentreUv(int2 cell, int2 resolution)
            => ((float2)cell + 0.5f) / resolution;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int2 UvToCell(float2 uv, int2 resolution)
            => (int2)math.floor(uv * (float2)resolution);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int2 ClampCell(int2 cell, int2 resolution)
            => math.clamp(cell, int2.zero, resolution - 1);

        #endregion

        #region Clearance

        // The default metric is the ORIENTED BOX, which contains the shape and so UNDERESTIMATES clearance:
        // pessimistic is the right direction for a dodger, at one rotation instead of a triangle loop per
        // cell. UseTriangleDistance refines it, with this as an exact lower bound (REFLEX_BOT.md section 2).

        /// <summary> Distance from a point to a rotated box, 0 inside it. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float BoxDistance(float2 point, float2 centre, float2 halfExtents, float rotation)
        {
            var local = (point - centre).RotateVector(-rotation);
            var outside = math.abs(local) - math.abs(halfExtents);
            return math.length(math.max(outside, 0f));
        }

        // Inside a collider an unsigned distance is 0 everywhere ("equally bad"): the argmax has nothing to
        // climb and the bot stays put. Negative depth gives a gradient to the nearest edge.

        /// <summary> Signed distance to a rotated box: positive outside, NEGATIVE INSIDE, growing with
        /// depth. The standard box SDF. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float SignedBoxDistance(float2 point, float2 centre, float2 halfExtents,
            float rotation)
        {
            var local = (point - centre).RotateVector(-rotation);
            var outside = math.abs(local) - math.abs(halfExtents);

            var beyond = math.length(math.max(outside, 0f));
            var within = math.min(math.max(outside.x, outside.y), 0f);
            return beyond + within;
        }

        /// <summary> Distance to the nearest camera edge in world units: positive inside the frame,
        /// negative outside it. Resolved analytically per slot rather than baked into the grid - a
        /// baked copy would cost a write per cell and be wrong at every resolution. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float SignedRectDistance(float2 uv, float2 cameraFullSize)
        {
            var inset = (0.5f - math.abs(uv - 0.5f)) * math.abs(cameraFullSize);
            if (inset.x >= 0f && inset.y >= 0f) return math.min(inset.x, inset.y);
            return -math.length(math.max(-inset, 0f));
        }

        // The weight may soften a preference, NEVER flip a verdict's sign: a point beyond the border is
        // somewhere the avatar CANNOT BE. Floored at -R to stay commensurable with the obstacle field (an
        // unfloored term SWAMPS it in the collapse's min). REFLEX_BOT.md section 2 holds the measurements.

        /// <summary> How much room the camera's own border leaves at this point: the signed distance
        /// while outside, floored at one influence radius, and an interpolation towards "no constraint
        /// at all" while inside. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float EdgeClearance(float signedDistance, float edgeWeight, float influenceRadius)
            => signedDistance < 0f
                ? math.max(signedDistance, -influenceRadius)
                : math.min(math.lerp(influenceRadius, signedDistance, edgeWeight), influenceRadius);

        // Clearance rides the ring as an int so a rasterizer can min into it with one CompareExchange. The
        // sign bit is the whole trap: negative zero and every negative would win every comparison, so it
        // is stored OFFSET by R ([0, 2R]), deeper than -R saturates onto 0 and a NaN lands there too.

        // The field is only as true as its sample spacing: a cell holds its CENTRE's clearance, worse by up
        // to half the diagonal. Added to the AVATAR'S RADIUS, not subtracted per cell (same number, once
        // per tick); the one correction that makes the field PESSIMISTIC. REFLEX_BOT.md section 2.

        // CAPPED: half a cell diagonal is the honest worst case but a bound that large is blindness at
        // this cell size, and the cap (SamplingMarginRadii, shipped at 1) decides, not the grid.
        // Measurements and the 2026-09-17 re-measurement: REFLEX_BOT.md sections 3, 5 and 7.

        /// <summary> How far the sampled field can be wrong in world units - half a cell's diagonal,
        /// clamped to <paramref name="cap"/>. A cap of 0 disables it. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float SamplingMargin(float2 cameraFullSize, int2 resolution, float cap)
        {
            if (cap <= 0f) return 0f;
            var cell = math.abs(cameraFullSize) / math.max((float2)resolution, 1f);
            return math.min(math.length(cell) * 0.5f, cap);
        }

        // WIDENING THE FLOOR PAST -R IS REFUTED: IsBetter compares a SCORE (Eroded(), a minimum over the
        // neighbourhood), so a safe cell beside a thick collider would score below zero and fire the
        // lethal rung between two safe cells. Numbers: REFLEX_BOT.md section 5.

        /// <summary> Packs a signed clearance into the int the ring stores. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int EncodeClearance(float clearance, float influenceRadius)
            => math.asint(math.max(clearance + influenceRadius, 0f));

        /// <summary> Unpacks what <see cref="EncodeClearance"/> stored. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float DecodeClearance(int encoded, float influenceRadius)
            => math.asfloat(encoded) - influenceRadius;

        // The forgiveness a far slot is owed. A lethal cell is NEVER forgiven past 0: the magnitude of a
        // future hit means nothing, only its date does, and FirstHit carries the date. The flattening onto
        // zero is deliberate and measured (scaling instead cost 11 hits against 5): REFLEX_BOT.md section 2.

        /// <summary> One slot's clearance as the window should count it, given how far ahead it is. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Forgive(float clearance, float slack)
        {
            var ceiling = clearance < 0f ? 0f : float.MaxValue;
            return math.min(clearance + slack, ceiling);
        }

        #endregion

        #region The window

        /// <summary> How much a slot that far ahead still counts for. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float DecayWeight(float aheadSeconds, float decaySeconds)
        {
            if (decaySeconds <= 0f) return aheadSeconds <= 0f ? 1f : 0f;
            return math.exp(-math.max(aheadSeconds, 0f) / decaySeconds);
        }

        // Decay is ADDITIVE: dividing by the weight is wrong at clearance 0, where 0/w is 0 for every
        // weight and a far graze reads as alarming as standing inside now. Bounded by construction.

        /// <summary> What a slot that far ahead is forgiven, in world units. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float SlotSlack(float aheadSeconds, float decaySeconds, float influenceRadius)
            => (1f - DecayWeight(aheadSeconds, decaySeconds)) * influenceRadius;

        /// <summary> How far ahead in REAL seconds a slot sits. Zero while frozen: every slot is the
        /// same frame, so nothing about it is in the future. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float SlotAheadSeconds(int slot, int stride, int framerate, float speed)
        {
            var absSpeed = math.abs(speed);
            if (stride == 0 || framerate <= 0 || absSpeed <= FrozenSpeed) return 0f;
            return slot * math.abs(stride) / (framerate * absSpeed);
        }

        // The horizon is pinned in real seconds, so the stride floats with speed and the COST stays flat:
        // slots per tick is RingSlots / (HorizonSeconds * displayFps). A CEILING, not an equality: below
        // half speed the floor takes over, the peak is just under 1.5x (about 1.5 builds in a tick).

        /// <summary> Frames between two ring slots, signed by the direction of time. 0 means the level
        /// is frozen and the ring collapses onto its head slot. </summary>
        public static int ResolveStride(float horizonSeconds, int framerate, float speed, int slots)
        {
            if (slots <= 0 || framerate <= 0 || horizonSeconds <= 0f) return 0;

            var absSpeed = math.abs(speed);
            if (absSpeed <= FrozenSpeed) return 0;

            var magnitude = (int)math.round(horizonSeconds * framerate * absSpeed / slots);
            magnitude = math.clamp(magnitude, 1, MaxStride);
            return speed < 0f ? -magnitude : magnitude;
        }

        // The stride comes off a quantized scrub label, so a change of one frame is noise; the sign and
        // the crossing into or out of frozen are different MODES, never noise.

        // The window's phase belongs to the LEVEL, not the launch: snapping the anchor down to a multiple
        // of the stride makes the sampled frames a function of the timeline. REFLEX_BOT.md section 2.

        /// <summary> The anchor a ring starting at this frame should use: the same one every time the
        /// level reaches it. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int SnapAnchor(int frame, int stride)
        {
            if (stride == 0) return frame;

            // Measured from the level's FIRST frame, so the lattice lines up with the timeline the
            // author sees rather than with a zero that is no longer a frame.
            var elapsed = frame - FrameRules.MinFrame;
            var remainder = elapsed % stride;
            if (remainder != 0 && remainder < 0 != stride < 0) remainder += stride;
            return frame - remainder;
        }

        /// <summary> Should a newly resolved stride be taken, or is it the current one wearing noise? </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool StrideChanged(int current, int resolved)
        {
            if (current == resolved) return false;
            if (current == 0 || resolved == 0) return true;
            if (math.sign(current) != math.sign(resolved)) return true;
            return math.abs(current - resolved) > 1;
        }

        #endregion

        #region Reachability

        /// <summary> How far the avatar can walk within the horizon. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float WalkRadius(float walkSpeed, float horizonSeconds)
            => math.max(walkSpeed, 0f) * math.max(horizonSeconds, 0f);

        // A reach filter compared against cell centres cannot mean less than a cell, or it says "you may
        // not leave this cell". The floor is in CELLS so it follows the zoom.

        /// <summary> A world-unit radius, floored at <paramref name="cells"/> cells of the grid it
        /// will be compared against. Zero cells leaves it exactly as it was. </summary>
        public static float AtLeastCells(float radius, float2 cameraFullSize, int2 resolution,
            float cells)
        {
            if (cells <= 0f) return radius;

            var cell = math.abs(cameraFullSize) / math.max((float2)resolution, 1f);
            return math.max(radius, math.length(cell) * cells);
        }

        // The only cells that can matter, so the scan skips the rest of the grid. A cell is measured on its
        // SMALLER axis plus one: rounding can only make the box too big, never too small.

        /// <summary> The cell rectangle a reach of <paramref name="reach"/> world units can touch. </summary>
        public static void ReachWindow(int2 avatarCell, float reach, float2 cameraFullSize,
            int2 resolution, out int2 lo, out int2 hi)
        {
            var cell = math.abs(cameraFullSize) / math.max((float2)resolution, 1f);
            var cells = (int)math.ceil(reach / math.max(math.cmin(cell), 1e-4f)) + 1;

            lo = math.max(avatarCell - cells, 0);
            hi = math.min(avatarCell + cells, resolution - 1);
        }

        /// <summary> How far it can get if it spends the dash. A dash REPLACES walking for its own
        /// length rather than adding to it, and can never come out shorter than walking. </summary>
        public static float DashRadius(float walkSpeed, float dashSpeed, float dashTime,
            float horizonSeconds)
        {
            var walk = WalkRadius(walkSpeed, horizonSeconds);
            if (dashTime <= 0f || horizonSeconds <= 0f) return walk;

            var dashPortion = math.min(dashTime, horizonSeconds);
            var walkPortion = math.max(horizonSeconds - dashPortion, 0f);
            var dashed = math.max(walkSpeed, 0f) * walkPortion + math.max(dashSpeed, 0f) * dashPortion;
            return math.max(dashed, walk);
        }

        #endregion

        #region Steering

        // Three causes of a twitching bot, each needing its own fix: a bang-bang OUTPUT (ArrivalMagnitude
        // lands with a short vector), a target SNAPPING between centres (RefineTarget), and no smoothing
        // of the turn (SmoothingAlpha). REFLEX_BOT.md section 2.

        /// <summary> How fast to move, given how far the target still is: full speed while far,
        /// tapering inside the arrival radius, exactly zero inside the deadband. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float ArrivalMagnitude(float distance, float arriveRadius, float deadband)
        {
            if (distance <= deadband) return 0f;
            if (arriveRadius <= deadband) return 1f;

            return math.saturate((distance - deadband) / (arriveRadius - deadband));
        }

        // Frame-rate independent exponential smoothing. A plain lerp by a constant per frame makes the
        // bot turn faster at a higher frame rate, which would make it play differently on two machines
        // - and this engine already fought that fight over the audio clock.

        /// <summary> Blend factor for smoothing towards a new value over a given response time. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float SmoothingAlpha(float responseSeconds, float deltaTime)
        {
            if (responseSeconds <= 0f || deltaTime <= 0f) return 1f;
            return 1f - math.exp(-deltaTime / responseSeconds);
        }

        // Smoothing is a steering limit, NOT a brake: the decision's own length is the throttle, so only a
        // UNIT HEADING carries across ticks and the length is taken unsmoothed (it also survives a tick
        // spent in the deadband). REFLEX_BOT.md section 2.

        /// <summary> Turns the held heading towards what the decision asks for. Always unit length,
        /// or zero before the first decision. </summary>
        // It turns by an ANGLE: lerping the vector has a fixed point at 180 degrees (a reversal returns the
        // old heading), worst exactly when the threat comes from where the bot walks. For small angles the
        // two agree, so the response time keeps its meaning. REFLEX_BOT.md section 5.

        /// <summary> Turns the held heading towards what the decision asks for. Always unit length,
        /// or zero before the first decision. </summary>
        public static float2 SmoothHeading(float2 current, float2 desired, float alpha)
        {
            var speed = math.length(desired);
            if (speed <= math.EPSILON) return current;

            var goal = desired / speed;

            var held = math.length(current);
            if (held <= math.EPSILON) return goal;

            var from = current / held;

            // The signed angle between the two, so the turn keeps its direction - a 2D cross product
            // against the dot is what atan2 needs to cover the whole circle rather than half of it.
            var turn = math.atan2(from.x * goal.y - from.y * goal.x, math.dot(from, goal))
                       * math.saturate(alpha);

            math.sincos(turn, out var sin, out var cos);
            return new float2(from.x * cos - from.y * sin, from.x * sin + from.y * cos);
        }

        #endregion

        #region Wandering

        // A settled bot stands still, which reads as broken: the wander gives it somewhere to be going, and
        // only breaks ties between cells ALREADY comfortable. Deterministic (HashRandom) and smooth (a coarse
        // angle grid, smoothstepped): a per-frame draw is the twitch this file removes.

        /// <summary> Random track this hashes on. Its own, so it can never collide with a level's. </summary>
        private const int WanderChannel = 9_001;

        /// <summary> A slowly turning unit vector - where the bot drifts when it has no reason to go
        /// anywhere in particular. </summary>
        public static float2 WanderDirection(uint seed, float time, float period)
        {
            if (period <= 0f) return float2.zero;

            var scaled = math.max(time, 0f) / period;
            var step = (int)math.floor(scaled);

            var t = scaled - step;
            t = t * t * (3f - 2f * t);

            var from = WanderAngle(seed, step);
            var to = WanderAngle(seed, step + 1);

            // Shortest arc, so a wrap past 2pi turns the short way rather than unwinding the long way.
            var delta = to - from;
            delta -= math.round(delta / math.PI2) * math.PI2;

            return BHMath.GetVector(from + delta * t);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static float WanderAngle(uint seed, int step)
            => HashRandom.ToFloat01(HashRandom.Hash(seed, step, 0, 0, 0, WanderChannel)) * math.PI2;

        #endregion

        #region Probing

        // The fan the narrowphase tests: index 0 is the heading already chosen (a clear way costs nothing
        // extra), the rest sweep the circle evenly. Count is the whole fan, not the alternatives.

        /// <summary> Direction <paramref name="index"/> of a fan of <paramref name="count"/> rooted at
        /// <paramref name="intended"/>. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 ProbeDirection(float2 intended, int index, int count)
        {
            if (count <= 1 || index <= 0) return intended;
            var angle = index * math.PI2 / count;
            return intended.RotateVector(angle);
        }

        // Lexicographic, and the first rung makes it a SAFETY check: probed steps free along the heading.
        // Only then does the field get a say, and last "closest to where I was going".

        /// <summary> Is deflection A a better way out than deflection B? </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsBetterDeflection(int clearStepsA, float clearanceA, float alignmentA,
            int clearStepsB, float clearanceB, float alignmentB)
        {
            if (clearStepsA != clearStepsB) return clearStepsA > clearStepsB;
            if (math.abs(clearanceA - clearanceB) > math.EPSILON) return clearanceA > clearanceB;
            return alignmentA > alignmentB;
        }

        #endregion

        #region Choosing

        // Neither hugging the border nor parked dead centre. Lives in the score's tie-break tier beside the
        // wander, never in the clearance field, and in uv so "halfway" means the same on both axes.

        /// <summary> How much this point is liked for where it sits in the frame: 1 at the sweet spot,
        /// falling to 0 at the camera's centre and at its border alike. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float CameraBias(float2 uv, float sweetSpot)
        {
            var sweet = math.clamp(sweetSpot, 0.01f, 0.99f);
            var q = 2f * math.cmax(math.abs(uv - 0.5f));
            return math.saturate(1f - math.abs(q - sweet) / math.max(sweet, 1f - sweet));
        }

        // Lexicographic; the first rung applies only when something is lethal: between two cells that both
        // end in a hit, the one hit LATER is better (damage minimisation, no second mode). ZERO IS LETHAL:
        // `< 0` disabled that rung exactly where it was needed, since Forgive caps lethal cells AT zero.

        /// <summary> Is candidate A a better place to stand than candidate B? </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsBetter(float clearanceA, int firstHitA, float distanceA,
            float clearanceB, int firstHitB, float distanceB)
        {
            if ((clearanceA <= 0f || clearanceB <= 0f) && firstHitA != firstHitB)
                return firstHitA > firstHitB;
            if (clearanceA != clearanceB) return clearanceA > clearanceB;
            return distanceA < distanceB;
        }

        // A survival-time rung here is REFUTED (three forms; it also broke the `<= 0` lethality rung below
        // by lifting lethal cells above zero). The numbers and reasoning: REFLEX_BOT.md section 5.

        #endregion
    }
}