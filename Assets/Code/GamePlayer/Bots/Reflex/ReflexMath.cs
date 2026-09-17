using System.Runtime.CompilerServices;
using BH.GamePlayer.Bots.Reflex.Jobs;
using BH.Shared;
using BH.SDK.Rules;
using BH.SDK.Transforms;
using BH.Shared.Utils;
using Unity.Mathematics;

namespace BH.GamePlayer.Bots.Reflex
{
    // Every formula the bot is built out of, with no state and no native collections, so all of it is
    // reachable from an EditMode test. The jobs that use it hold nothing but arrays and a settings
    // struct; anything worth arguing about lives here.
    //
    // Two conventions run through the whole file and are worth reading once:
    //
    //   - A grid lives in its own camera's NORMALIZED space, uv in [0,1]^2, and every slot has its own
    //     camera. That is what lets a cached slot stay correct while the level pans and rotates the
    //     camera under it - a slot is sampled through the transform it was rasterized against, never
    //     through the current one.
    //   - Distances are always in WORLD units. uv is anisotropic (a camera is wider than it is tall),
    //     so a circular test there is an ellipse in the world, and a clearance measured there would
    //     mean two different things on the two axes.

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

        // Sampling one world point across K slots naively means a world transform per (cell, slot)
        // pair - tens of thousands per tick. It is not needed: uv_from -> world and world -> uv_to are
        // both affine, so their composition is one 2x2 and one translation, computed once per slot.
        // Derivation, with c the centre, f the full size and R a rotation:
        //
        //   world(uv) = R(rotFrom) * ((uv - 0.5) * fFrom) + cFrom
        //   uvTo(p)   = R(-rotTo) * (p - cTo) / fTo + 0.5
        //   =>  M = diag(1/fTo) * R(rotFrom - rotTo) * diag(fFrom)
        //       T = 0.5 - M*0.5 + R(-rotTo) * (cFrom - cTo) / fTo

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

        // The default metric is the collider's ORIENTED BOX, not its triangles, and the trade is stated
        // rather than hidden: the box contains the shape, so this UNDERESTIMATES clearance. Being
        // pessimistic is the correct direction for something dodging - it gives obstacles more room
        // than they need, never less - and it costs one rotation and a length instead of a loop over up
        // to 128 triangles per cell. UseTriangleDistance refines it where that matters, using this as
        // an exact lower bound to skip the loop.

        /// <summary> Distance from a point to a rotated box, 0 inside it. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float BoxDistance(float2 point, float2 centre, float2 halfExtents, float rotation)
        {
            var local = (point - centre).RotateVector(-rotation);
            var outside = math.abs(local) - math.abs(halfExtents);
            return math.length(math.max(outside, 0f));
        }

        // Inside a collider the unsigned distance is 0 everywhere, which reads as "equally bad" and
        // leaves the argmax with nothing to climb: a bot standing inside a collider WIDER than its own
        // reach sees a flat field, breaks the tie on distance, and therefore stays exactly where it is.
        // That is the "it lives inside big colliders" failure. Going negative with depth gives the
        // field a gradient that points at the nearest edge, so the bot walks out of what it is in even
        // when it cannot see past it.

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

        // THE WEIGHT MAY SOFTEN A PREFERENCE, IT MAY NEVER FLIP A VERDICT'S SIGN. Being outside the
        // frame is not a matter of taste: the avatar is clamped back into the camera every frame, so a
        // point beyond the border is somewhere it CANNOT BE, and a weight that reports it as clearance
        // hands the bot a plan it will never get to execute. At 0.6 a point one unit outside the frame
        // read as +0.79 of room, which is why a moving camera walked straight over the bot: the future
        // border was resolved per slot, correctly, and then erased by the interpolation.
        //
        // Same shape as Forgive above - the third time this family of bug has landed here, after decay
        // lifting a lethal cell and the weight SCALING the distance instead of interpolating it.
        //
        // AND IT IS FLOORED AT -R, WHICH IS WHAT MAKES IT COMMENSURABLE WITH THE OBSTACLE FIELD. That
        // field cannot go below -InfluenceRadius - the ring's own encoding sees to it - while the raw
        // signed distance to a rectangle is unbounded, so an unfloored edge term does not compete with
        // obstacles, it SWAMPS them: the collapse takes a min, and one huge negative decides every
        // cell it touches.
        //
        // A long horizon is what turns that from theory into a dead bot. The camera on weathergirl
        // pans at about 69 world units a second and is 100 tall, so at a 1.5 s horizon the LAST slot's
        // rectangle does not overlap the first one at all - every cell currently on screen is tens of
        // units outside it. Unfloored, the whole grid collapsed to about -40 with `safe 0` for
        // hundreds of ticks, and a level the bot used to clear untouched cost it six hits.
        //
        // Same reasoning as Forgive's ceiling, one line down the same page: how FAR outside a future
        // frame a point is means nothing, because the avatar cannot be outside it at all. That it is
        // outside is the whole of the information.

        /// <summary> How much room the camera's own border leaves at this point: the signed distance
        /// while outside, floored at one influence radius, and an interpolation towards "no constraint
        /// at all" while inside. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float EdgeClearance(float signedDistance, float edgeWeight, float influenceRadius)
            => signedDistance < 0f
                ? math.max(signedDistance, -influenceRadius)
                : math.min(math.lerp(influenceRadius, signedDistance, edgeWeight), influenceRadius);

        // Clearance rides through the ring as an int so a parallel rasterizer can min into it with one
        // CompareExchange. For NON-NEGATIVE IEEE-754 floats the bit pattern read as a SIGNED int is
        // monotonically non-decreasing, so a min over the ints is a min over the floats. The sign bit
        // is the whole trap: negative zero and every negative map to a negative int and would win every
        // comparison, and a NaN maps to whatever its payload happens to say.
        //
        // Clearance is SIGNED now (see SignedBoxDistance), so it is stored OFFSET by the influence
        // radius rather than clamped at zero: the stored range is [0, 2R] and the whole of it is
        // non-negative, so the int order is still the float order. Everything below -R - deeper inside
        // a collider than the bot's own sight - saturates onto 0, which is simply "as bad as it gets",
        // and a NaN lands there too (math.max returns the non-NaN operand), i.e. pessimistically.

        // THE FIELD IS ONLY AS TRUE AS ITS SAMPLE SPACING. Every cell holds the clearance at its own
        // CENTRE, so the real clearance anywhere inside that cell can be worse by up to the distance
        // from the centre to its furthest corner - half the diagonal. Both levels of the corpus ended
        // up failing on exactly that: the field reported 1.8 to 2.3 world units of room, about one
        // cell, while a small fast bullet passed between two sample points and touched the bot.
        //
        // Added to the AVATAR'S RADIUS rather than subtracted from every cell, which is the same
        // number in the same place and costs one computation per tick instead of one per cell. It also
        // lands on the right side of the ledger: this is the one correction in the whole field that
        // makes it PESSIMISTIC, exactly like the bounding box outside a shape, and a bot that keeps one
        // extra cell of distance is playing the game the field can actually see.
        //
        // The alternatives are a finer grid or a shorter stride, and both multiply the rasterization
        // this costs nothing at all.

        // CAPPED, AND SHIPPED AT ZERO, and the measurement behind that is worth more than the formula.
        // Half a cell's diagonal is the honest worst case; the trouble is how large it is. weathergirl
        // plays on a frame 107 units across, so the shipped 32x18 grid has cells of 3.33 world units -
        // EIGHT TIMES the avatar's own radius. The bot clears that level by threading gaps far smaller
        // than one cell, and it can only do that because the field is optimistic about them.
        //
        // Applied whole, the margin took it from clearing 46% of the level to 13%. Capped at one avatar
        // radius - merely doubling its effective size - it still measured 13%. At this cell size
        // conservatism is not caution, it is blindness: the correction removes every gap the bot used
        // to fit through and offers nothing in exchange, because the thing that hit it was never
        // sampled at all. A bound this large is the grid saying it cannot answer the question, and the
        // answer to that is resolution, not timidity.
        //
        // SETTLED, AND THE CAP SHIPS AT ONE RADIUS. It shipped at 12 for as long as this paragraph
        // said it did not - 12 radii being above every half-diagonal in the corpus, so the whole
        // margin applied and the configuration above called blindness was the one running. The
        // re-measurement that was owed here (the numbers above predate the lookahead ring being
        // fixed) was made on 2026-09-17 and agrees with them: at `_samplingMarginRadii: 1` the Game
        // profile took volcano and weathergirl from 4 hits to 2, time spent in a lethal cell from
        // 4.6%/3.9% to 2.7%/1.2%, and escape dashes from 61/41 to 32/16 - the bot stopped fleeing a
        // danger that was an artefact of its own inflation. Docs/Bots/REFLEX_BOT.md §7 carries the
        // table.
        //
        // THE CAP IS NOW WHAT DECIDES, AND THAT IS WHY IT NO LONGER DEPENDS ON THE GRID. One radius
        // is under every half-diagonal any camera produces, so the inflation is `2r` whatever the
        // resolution is - which is what made the two separable at all: raising the grid to 48x27
        // bought nothing on top of it (4 hits against these 2) and doubled the raster cost. What the
        // grid still decides is how far the sampled field may be WRONG, and that error is now
        // uncorrected rather than absorbed - an honest trade at this cell size, and the reason the
        // deeper fix is to price sampling uncertainty as a term of its own instead of as a radius.

        /// <summary> How far the sampled field can be wrong in world units - half a cell's diagonal,
        /// clamped to <paramref name="cap"/>. A cap of 0 disables it. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float SamplingMargin(float2 cameraFullSize, int2 resolution, float cap)
        {
            if (cap <= 0f) return 0f;
            var cell = math.abs(cameraFullSize) / math.max((float2)resolution, 1f);
            return math.min(math.length(cell) * 0.5f, cap);
        }

        // WIDENING THE FLOOR PAST -R WAS TRIED AND IS REFUTED - do not re-open it without reading
        // this. The reasoning was good: inside a collider thicker than 2R every cell encodes to the
        // same 0, so they tie on clearance AND on FirstHit (0 for the whole interior), IsBetter falls
        // through to the DISTANCE tie-break, the nearest cell is the one the bot already stands in,
        // and the escape hatch is then left steering by a 2.5 s drift. BotRunTrace's own instrument
        // showed the symptom: runs of 121-180 consecutive ticks with the chosen cell lethal.
        //
        // Offsetting by four radii instead - keeping the depth, and flooring every slot but the head
        // back onto -R so the horizon stayed bit-identical - made it WORSE, on the level it was aimed
        // at: maze's longest lethal run went 180 -> 778 ticks (13 seconds) and its lethal ticks
        // doubled, 4.4% -> 8.8%, for 25 -> 26 hits across the corpus at seed 1234.
        //
        // THE LEAK IS THAT IsBetter COMPARES A SCORE, NOT A CLEARANCE. PickReflexTargetJob's Score is
        // built from Eroded(), a MINIMUM over the neighbourhood, so with a deep field a perfectly
        // SAFE cell beside a thick collider scores far below zero - and IsBetter's first rung
        // ("either is lethal, so the earlier FirstHit loses") then fires between two safe cells,
        // where the clearance comparison used to decide. Restoring the depth restored information
        // the ordering was never built to carry, which is the same shape as Forgive's own refuted
        // experiment one page down.

        /// <summary> Packs a signed clearance into the int the ring stores. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int EncodeClearance(float clearance, float influenceRadius)
            => math.asint(math.max(clearance + influenceRadius, 0f));

        /// <summary> Unpacks what <see cref="EncodeClearance"/> stored. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float DecodeClearance(int encoded, float influenceRadius)
            => math.asfloat(encoded) - influenceRadius;

        // The forgiveness a far slot is owed, and the ONE rule that makes a horizon work at all: it may
        // never turn a HIT into clearance. The first shipped version added (1 - w) * R unconditionally,
        // which at a quarter-second of decay lifted a cell the bot was about to be killed in to +3 out
        // of +4 - so the bot ignored every laser until it was one or two frames from impact, i.e. had
        // no lookahead at all despite building one. A lethal cell is never forgiven past 0.
        //
        // THE FLATTENING ONTO ZERO IS DELIBERATE AND WAS MEASURED, because it looks exactly like a
        // bug: in a section dense enough that every cell is lethal in SOME slot, every cell collapses
        // onto the same 0 and the field reads as a plateau - `safe 0`, `best 0.0` for fifty
        // consecutive ticks of volcano, a bot with nothing to choose between.
        //
        // Scaling towards zero instead of clamping onto it was tried, and it is worse: eleven hits
        // against five on the same level. Restoring the depth restores information the bot must not
        // act on. THE MAGNITUDE OF A FUTURE HIT MEANS NOTHING; ONLY ITS DATE DOES. A cell that will be
        // six units inside a wall in a second and a half is not more dangerous than one that will
        // barely touch it then - both are simply "not somewhere to be later", and the ordering that
        // matters is FirstHit, which ReflexMath.IsBetter consults first and which carries the date
        // exactly. Given the depth back, the bot starts fleeing ground that is perfectly fine now.
        //
        // So a lethal cell is forgiven at most up to 0 ("touching"), and everything the horizon knows
        // about WHEN lives in FirstHit rather than in this number.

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

        // Decay is ADDITIVE, and the obvious alternative is wrong in exactly one place. Dividing the
        // clearance by the weight has the right shape everywhere except at clearance 0, where 0/w is 0
        // for every weight: a collider the bot will only graze at the far end of the horizon then reads
        // exactly as alarming as one it is standing inside right now, which is the single case decay
        // exists to separate. Adding back (1 - w) * radius credits a fully decayed slot with a whole
        // radius of clearance - "ignore this" - and is bounded by construction.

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

        // Frames of level per real second is framerate * |speed|, so pinning the horizon in real
        // seconds makes the stride float with the speed - and that is what keeps the COST flat. Slots
        // consumed per tick works out to RingSlots / (HorizonSeconds * displayFps), with the speed
        // cancelling out entirely: a level played at 2x eats the ring no faster in ticks, it just
        // samples the level twice as coarsely - which is honest, since it is being played twice as
        // coarsely too.
        //
        // The cancellation is only ever EXACT where the ideal stride already lands on a whole frame,
        // because a stride is a whole number of frames and everything else pays the rounding. So the
        // flat cost is a CEILING rather than an equality, and it is worth knowing which way each
        // remainder falls:
        //
        //   - Below roughly half speed the ideal stride drops under one frame and the floor takes
        //     over. The ring then reaches FURTHER ahead in real seconds than the horizon asked and is
        //     consumed more slowly, i.e. a slow level is cheap and long-sighted. The decay is what
        //     keeps the extra reach from also making it timid.
        //   - The peak sits just under a speed of 1.5, where the ideal stride is nearly one and a half
        //     frames and the taken one is 1: about 1.5 builds in a tick. That is the number the budget
        //     has to survive, and ReflexMathTests sweeps the whole legal speed range against it.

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

        // A stride comes from speedModifier, which comes off a drag-to-scrub label quantized to
        // FrameRules.SpeedStep - so comparing raw strides rebuilds the whole ring on a slider wobble.
        // A change of one frame is noise; the sign, and the crossing into or out of frozen, never is,
        // because those two are different MODES rather than neighbouring values.

        // THE PHASE OF THE WINDOW BELONGS TO THE LEVEL, NOT TO THE LAUNCH. The ring anchored on
        // whatever frame the bot happened to wake up on, so with a stride of 3 there were three
        // different sets of future frames it might sample - and which one it got depended on how many
        // frames the level took to finish loading. Two runs of the same build on the same level
        // therefore played differently: measured on weathergirl as 54.6% and 13.2%, with the position
        // traces already disagreeing before the first second was out.
        //
        // Snapping the anchor down to a multiple of the stride makes the sampled frames a function of
        // the level's own timeline. The first tick still advances zero slots, because the remainder is
        // smaller than the stride and has its sign, so the integer division truncates to nothing.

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

        // A REACH FILTER COMPARED AGAINST CELL CENTRES CANNOT MEAN LESS THAN A CELL. Below that it
        // stops saying "you cannot get there in time" and starts saying "you may not leave this cell",
        // which is a statement about the grid rather than about the avatar - and it bites hardest
        // exactly where it hurts most, on a wide camera, where a cell is largest and the level is
        // usually at its busiest. The floor is in CELLS so it follows the zoom instead of fighting it.

        /// <summary> A world-unit radius, floored at <paramref name="cells"/> cells of the grid it
        /// will be compared against. Zero cells leaves it exactly as it was. </summary>
        public static float AtLeastCells(float radius, float2 cameraFullSize, int2 resolution,
            float cells)
        {
            if (cells <= 0f) return radius;

            var cell = math.abs(cameraFullSize) / math.max((float2)resolution, 1f);
            return math.max(radius, math.length(cell) * cells);
        }

        // THE ONLY CELLS THAT CAN MATTER, AND BOTH JOBS HAVE TO AGREE ON THEM. The reach filter
        // drops every cell past `reach` anyway; drawing the box first is what stops the scan paying
        // for the other two thirds of the grid, and stops the route wave flooding into them. Since
        // the route's output is only ever read inside this box, whatever the wave leaves outside it is
        // never consulted - which is only true while the two windows are the SAME, hence one function.
        //
        // A cell is measured on its SMALLER axis and one is added, so rounding can only make the box
        // too big, never too small.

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

        // Three separate causes of the same visible fault - a bot that twitches rather than moves -
        // and each needs its own fix, because fixing one hides none of the others:
        //
        //   1. The output was BANG-BANG. A unit vector or nothing, so the avatar ran at full speed
        //      into its target, overshot, flipped, and overshot back. AvatarController integrates
        //      `position += direction * moveSpeed * dt` and does NOT normalize, so a SHORT vector is
        //      genuinely a slower step - which is what ArrivalMagnitude uses to land instead of
        //      bouncing. Devices normalize because a stick has its own dead zone; the bot need not.
        //   2. The target SNAPPED between cell centres, a whole cell at a time. That is what
        //      RefineTarget answers, in PickReflexTargetJob.
        //   3. Nothing smoothed the turn. A field that changes under the bot changes the direction
        //      instantly, so SmoothingAlpha is what turns a step change into a rate of change - the
        //      velocity delta rather than a velocity.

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

        // SMOOTHING IS A STEERING LIMIT, NOT A BRAKE, and lerping the whole vector made it both.
        // The decision's own length is already the throttle (ReflexMath.ArrivalMagnitude), so folding a
        // turn into it means the bot slows down in proportion to how sharply it is turning - and a
        // target flickering between two cells therefore stops it almost dead. Measured on volcano:
        // sixty consecutive ticks in a dense pattern emitting vectors 0.35 long, i.e. the bot
        // crawling through a bullet storm at 3.5 world units a second with 10 available.
        //
        // So what carries across ticks is a UNIT HEADING, and the length is taken from the decision
        // every tick, unsmoothed. Keeping the heading rather than the vector also survives a tick
        // spent inside the deadband: the bot emits nothing, and the tick after it resumes along the
        // way it was already facing instead of snapping to a fresh one.

        /// <summary> Turns the held heading towards what the decision asks for. Always unit length,
        /// or zero before the first decision. </summary>
        // IT TURNS BY AN ANGLE, AND LERPING THE VECTOR INSTEAD HAD A FIXED POINT AT THE ONE ANGLE
        // THAT MATTERS. The first version was `blended = current + (goal - current) * alpha`,
        // normalized - which sounds like the same thing and is not. The angle it actually achieves
        // in one step is `atan2(a*sin(t), (1-a) + a*cos(t))`, and at `t = 180 degrees` that is
        // EXACTLY ZERO: `blended` comes out as `(1 - 2a) * current`, collinear with the old heading,
        // and normalizing it returns the old heading unchanged. A reversal was a fixed point of the
        // filter - the bot could not turn round at all until noise broke the collinearity.
        //
        // It is worst exactly where it costs most. At the shipped `SteeringResponse` of 0.04 s the
        // per-frame alpha is 0.341, and the turn rate PEAKS around 100-120 degrees and collapses
        // towards 180 - so the bot turned slowest when the threat came from the direction it was
        // already walking. Simulated over a 170-degree reversal, the vector lerp nets 0.045 world
        // units of progress towards the goal across nine frames against 0.72 for the angle turn:
        // most of a cell, spent going nowhere, at the moment its own cell is lethal.
        //
        // THE RESPONSE TIME IS UNCHANGED FOR SMALL CORRECTIONS, which is what makes this a defect
        // fix rather than a retune: for small angles the two agree to first order, so 0.04 still
        // means 0.04. Only large turns move, and only towards what the constant already promised.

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

        // A bot with tolerance settles, and a settled bot stands perfectly still - which reads as
        // broken rather than as safe. The wander is what gives it somewhere to be going when nothing
        // is making it go anywhere, and it only ever breaks ties BETWEEN CELLS THAT ARE ALREADY
        // COMFORTABLE, so it can never talk the bot into danger.
        //
        // Deterministic and smooth, in that order. Deterministic because this project resolves every
        // random through HashRandom rather than drawing from a stream (see Core's "Determinism") and
        // there is no reason for the bot to be the exception. Smooth because a per-frame draw is
        // exactly the twitch the rest of this file exists to remove: the angle is sampled on a coarse
        // grid and smoothstepped between samples, so it turns like something with momentum.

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

        // THE FAN THE NARROWPHASE TESTS. Index 0 is always where the bot already meant to go, so the
        // check costs nothing extra when the way is clear and the comparison has a natural incumbent;
        // the rest sweep the circle evenly from there. Count is the whole fan, not the alternatives -
        // at 16 the neighbours sit 22.5 degrees apart, which is finer than the grid could ever be.

        /// <summary> Direction <paramref name="index"/> of a fan of <paramref name="count"/> rooted at
        /// <paramref name="intended"/>. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float2 ProbeDirection(float2 intended, int index, int count)
        {
            if (count <= 1 || index <= 0) return intended;
            var angle = index * math.PI2 / count;
            return intended.RotateVector(angle);
        }

        // Lexicographic, and the first rung is what makes it a SAFETY check rather than a preference:
        // how many of the probed steps along this heading are actually free. Only between headings that
        // survive equally far does the field get a say, and only after that does "closest to where I
        // was going" break the tie - so the bot deflects by the smallest angle that works.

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

        // Neither hugging the border nor parked dead centre. The border half is a taste the CONSTRAINT
        // above already enforces for real; the centre half is the one that has to be asked for, because
        // saturating the edge term only made the middle NEUTRAL - and neutral plus a distance tie-break
        // plus a centroid refinement still parks the bot mid-frame on every level that leaves it room.
        //
        // It lives in the score's tie-break tier beside the wander drift, never in the clearance field:
        // a preference about where in the frame to idle may not be able to outvote how much room a cell
        // actually has. Measured in uv rather than world units on purpose - "halfway to the border"
        // should mean the same thing on both axes of a 16:9 frame.

        /// <summary> How much this point is liked for where it sits in the frame: 1 at the sweet spot,
        /// falling to 0 at the camera's centre and at its border alike. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float CameraBias(float2 uv, float sweetSpot)
        {
            var sweet = math.clamp(sweetSpot, 0.01f, 0.99f);
            var q = 2f * math.cmax(math.abs(uv - 0.5f));
            return math.saturate(1f - math.abs(q - sweet) / math.max(sweet, 1f - sweet));
        }

        // Lexicographic, and the first rung only applies when something is actually lethal. A cell with
        // more clearance is better; between two cells that both end in a hit, the one hit LATER is
        // better - which is the whole of "minimise the damage". There is no second mode: the ordinary
        // comparison already degrades into it. Distance breaks the remaining ties so the bot does not
        // cross the screen to reach an identical cell.
        //
        // ZERO IS LETHAL, and testing `< 0` instead of `<= 0` disabled that first rung exactly where it
        // was the only thing left. Forgive caps a lethal cell AT ZERO, so wherever the forgiveness
        // exceeds the depth - which is most of a region the bot is going to be hit in - every cell
        // collapses onto 0.000 and they all compare EQUAL. Watched on weathergirl: thirty-five
        // consecutive ticks at 0.000, the bot taking the NEAREST of them by the distance tie-break
        // while "which of these buys the most time" went unasked. Zero means touching, and touching is
        // not a place to stand.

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

        // A SURVIVAL-TIME RUNG WAS TRIED HERE AND IS REFUTED, in three forms, and the reasoning is
        // worth keeping because it is good reasoning that measurement disagreed with. The idea: in
        // open space every free cell's clearance saturates, so this comparison falls through to
        // "which is nearer" - which takes the cell closest to whatever the bot was avoiding. How
        // long a cell LASTS if you leave from it is the one quantity with resolution left there, and
        // a job computed it (`S[c] = min(Own[c], step + max over neighbours S[n])`, relaxed).
        //
        // As a rung here it never fired: what this function compares is not the clearance but the
        // SCORE, which already carries the wander and the camera bias, and those are continuous - two
        // cells essentially never tie to the bit. Four corpus levels of five did not move at all.
        //
        // As a term in the score it fired and did not help (25 hits against 24), and it broke
        // something: `Forgive` puts a lethal cell at EXACTLY zero, which is what the `<= 0` test
        // below is reading, and adding any positive term lifts it above zero - so the lethality rung
        // stopped firing for every cell whose hit was not immediate, and a cell that dies in a second
        // could outrank one that never dies. The mechanism that was supposed to help disabled the
        // mechanism that was working.
        //
        // The deeper reason it had nothing to say: in open space survival saturates at the horizon
        // for nearly every cell, so the plateau it was meant to break is a plateau in it too.

        #endregion
    }
}