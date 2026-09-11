using BH.GamePlayer.Bots.Reflex;
using BH.GamePlayer.Bots.Reflex.Models;
using BH.GamePlayer.Utils;
using BH.SDK.Transforms;
using NUnit.Framework;
using Unity.Mathematics;
using BH.SDK.Rules;

namespace BH.GamePlayer.Tests
{

    // ReflexMath is where every argument about the bot lives, so this is where they are pinned. Three of
    // these tests exist because of a claim the design rests on rather than because of a bug:
    //
    //   - EncodeClearance's monotonicity IS the correctness of the rasterizer's atomic min. If the
    //     int order stopped matching the float order, a parallel pass would keep the wrong distance
    //     and nothing would report it.
    //   - BoxDistance never exceeding the triangle distance is what makes the cheap metric SAFE - it
    //     may only ever make the bot more cautious, never less.
    //   - ResolveStride keeping slots-per-tick flat across speed is the whole cost model: it is what
    //     turns "one build per tick" from a hope into a property.

    /// <summary>
    /// <see cref="ReflexMath"/>: grid spaces, clearance packing, the decay window, reachability and the
    /// tie-breaks.
    /// </summary>
    public class ReflexMathTests
    {
        private const float Tolerance = 0.001f;

        private static RectTransform2D Camera(float2 position, float2 size, float rotation = 0f,
            float2 scale = default, float2 pivot = default)
        {
            var camera = RectTransform2D.Default;
            camera.position = position;
            camera.size = size;
            camera.rotation = rotation;
            camera.scale = math.all(scale == float2.zero) ? new float2(1f, 1f) : scale;
            camera.pivot = math.all(pivot == float2.zero) ? new float2(0.5f, 0.5f) : pivot;
            return camera;
        }

        #region Grid space
        // Frames are given as OFFSETS from the timeline's first frame - F puts one on the
        // timeline - which is the space the bot's slot lattice is anchored in.
        private static int F(int offset) => FrameRules.MinFrame + offset;


        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void UvToWorld_Centre_IsTheCameraCentre()
        {
            var camera = Camera(new float2(3f, -2f), new float2(16f, 9f));
            var world = ReflexMath.UvToWorld(new float2(0.5f, 0.5f), camera);

            Assert.AreEqual(camera.GetCenterPoint().x, world.x, Tolerance);
            Assert.AreEqual(camera.GetCenterPoint().y, world.y, Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void UvToWorld_Corners_SpanTheCameraRect()
        {
            var camera = Camera(float2.zero, new float2(16f, 9f));

            var min = ReflexMath.UvToWorld(float2.zero, camera);
            var max = ReflexMath.UvToWorld(new float2(1f, 1f), camera);

            Assert.AreEqual(-8f, min.x, Tolerance);
            Assert.AreEqual(-4.5f, min.y, Tolerance);
            Assert.AreEqual(8f, max.x, Tolerance);
            Assert.AreEqual(4.5f, max.y, Tolerance);
        }

        [TestCase(0f)]
        [TestCase(0.7f)]
        [TestCase(-2.3f)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void WorldToUv_RoundTrips_ThroughRotationScaleAndPivot(float rotation)
        {
            var camera = Camera(new float2(-4f, 7f), new float2(16f, 9f), rotation,
                new float2(1.5f, 0.75f), new float2(0.2f, 0.8f));

            var point = new float2(2.5f, -1.25f);
            var back = ReflexMath.UvToWorld(ReflexMath.WorldToUv(point, camera), camera);

            Assert.AreEqual(point.x, back.x, Tolerance);
            Assert.AreEqual(point.y, back.y, Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void IsUsableCamera_RejectsADegenerateAxis()
        {
            Assert.IsTrue(ReflexMath.IsUsableCamera(Camera(float2.zero, new float2(16f, 9f))));
            Assert.IsFalse(ReflexMath.IsUsableCamera(Camera(float2.zero, new float2(16f, 0f))));
            Assert.IsFalse(ReflexMath.IsUsableCamera(Camera(float2.zero, float2.zero)));
        }

        /// <summary> The slot map has to agree with doing it the long way, or a cached slot reads the
        /// wrong cell the moment the camera moves - which is exactly the case it exists for. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ComposeSlotMap_MatchesGoingThroughWorldSpace()
        {
            var from = Camera(new float2(1f, 2f), new float2(16f, 9f), 0.3f, new float2(1.2f, 1f));
            var to = Camera(new float2(-5f, 0.5f), new float2(20f, 11f), -0.8f, new float2(1f, 1.4f),
                new float2(0.3f, 0.6f));

            Assert.IsTrue(ReflexMath.ComposeSlotMap(from, to, out var m, out var t));

            for (var y = 0; y <= 4; y++)
            for (var x = 0; x <= 4; x++)
            {
                var uv = new float2(x * 0.25f, y * 0.25f);
                var expected = ReflexMath.WorldToUv(ReflexMath.UvToWorld(uv, from), to);
                var actual = ReflexMath.ApplySlotMap(m, t, uv);

                Assert.AreEqual(expected.x, actual.x, Tolerance, $"uv {uv}");
                Assert.AreEqual(expected.y, actual.y, Tolerance, $"uv {uv}");
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ComposeSlotMap_DegenerateCamera_Fails()
        {
            var good = Camera(float2.zero, new float2(16f, 9f));
            var bad = Camera(float2.zero, new float2(16f, 0f));

            Assert.IsFalse(ReflexMath.ComposeSlotMap(good, bad, out _, out _));
            Assert.IsFalse(ReflexMath.ComposeSlotMap(bad, good, out _, out _));
        }

        #endregion

        #region Cells

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CellIndex_And_CellOf_AreInverses()
        {
            var resolution = new int2(7, 5);
            for (var index = 0; index < resolution.x * resolution.y; index++)
                Assert.AreEqual(index, ReflexMath.CellIndex(ReflexMath.CellOf(index, resolution), resolution));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void UvToCell_FindsTheCellItsOwnCentreBelongsTo()
        {
            var resolution = new int2(48, 27);
            for (var y = 0; y < resolution.y; y += 5)
            for (var x = 0; x < resolution.x; x += 7)
            {
                var cell = new int2(x, y);
                var back = ReflexMath.UvToCell(ReflexMath.CellCentreUv(cell, resolution), resolution);
                Assert.AreEqual(cell.x, back.x);
                Assert.AreEqual(cell.y, back.y);
            }
        }

        #endregion

        #region Clearance

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void BoxDistance_InsideTheBox_IsZero()
        {
            var half = new float2(2f, 1f);
            Assert.AreEqual(0f, ReflexMath.BoxDistance(float2.zero, float2.zero, half, 0f), Tolerance);
            Assert.AreEqual(0f, ReflexMath.BoxDistance(new float2(1.9f, -0.9f), float2.zero, half, 0f),
                Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void BoxDistance_OffAFace_IsThePerpendicular()
        {
            var half = new float2(2f, 1f);
            Assert.AreEqual(1f, ReflexMath.BoxDistance(new float2(3f, 0f), float2.zero, half, 0f), Tolerance);
            Assert.AreEqual(2f, ReflexMath.BoxDistance(new float2(0f, -3f), float2.zero, half, 0f), Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void BoxDistance_PastACorner_IsTheDiagonal()
        {
            var half = new float2(1f, 1f);
            var expected = math.sqrt(2f);
            Assert.AreEqual(expected, ReflexMath.BoxDistance(new float2(2f, 2f), float2.zero, half, 0f),
                Tolerance);
        }

        /// <summary> Rotating the box and the query point together must not change the answer. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void BoxDistance_IsInvariantUnderRotatingBoxAndPointTogether()
        {
            var half = new float2(3f, 0.5f);
            var point = new float2(5f, 2f);
            var flat = ReflexMath.BoxDistance(point, float2.zero, half, 0f);

            for (var i = 1; i <= 8; i++)
            {
                var angle = i * 0.4f;
                math.sincos(angle, out var sin, out var cos);
                var rotated = new float2(point.x * cos - point.y * sin, point.x * sin + point.y * cos);
                Assert.AreEqual(flat, ReflexMath.BoxDistance(rotated, float2.zero, half, angle), Tolerance);
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void BoxDistance_NegativeHalfExtents_ReadAsTheirAbsolute()
        {
            var mirrored = ReflexMath.BoxDistance(new float2(3f, 0f), float2.zero, new float2(-2f, -1f), 0f);
            Assert.AreEqual(1f, mirrored, Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SignedRectDistance_InsideIsTheNearestEdge()
        {
            var full = new float2(16f, 9f);
            Assert.AreEqual(4.5f, ReflexMath.SignedRectDistance(new float2(0.5f, 0.5f), full), Tolerance);
            Assert.AreEqual(0f, ReflexMath.SignedRectDistance(new float2(0f, 0.5f), full), Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SignedRectDistance_OutsideIsNegative()
        {
            var full = new float2(16f, 9f);
            Assert.AreEqual(-8f, ReflexMath.SignedRectDistance(new float2(1.5f, 0.5f), full), Tolerance);
            Assert.Less(ReflexMath.SignedRectDistance(new float2(-0.5f, -0.5f), full), 0f);
        }

        // The box SDF, and the one thing the unsigned version could not offer: a gradient INSIDE a
        // collider. Without it the field is flat in there, the argmax has nothing to climb, and a bot
        // inside something wider than its own reach simply stands still in it - which is exactly how
        // "it lives inside big colliders" looked on a real level.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SignedBoxDistance_Outside_MatchesTheUnsignedOne()
        {
            var half = new float2(2f, 1f);
            foreach (var point in new[] { new float2(4f, 0f), new float2(0f, -3f), new float2(5f, 4f) })
                Assert.AreEqual(ReflexMath.BoxDistance(point, float2.zero, half, 0f),
                    ReflexMath.SignedBoxDistance(point, float2.zero, half, 0f), Tolerance, $"{point}");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SignedBoxDistance_Inside_DeepensTowardsTheCentre()
        {
            var half = new float2(2f, 2f);

            var centre = ReflexMath.SignedBoxDistance(float2.zero, float2.zero, half, 0f);
            var nearEdge = ReflexMath.SignedBoxDistance(new float2(1.5f, 0f), float2.zero, half, 0f);
            var onEdge = ReflexMath.SignedBoxDistance(new float2(2f, 0f), float2.zero, half, 0f);

            Assert.AreEqual(-2f, centre, Tolerance);
            Assert.AreEqual(-0.5f, nearEdge, Tolerance);
            Assert.AreEqual(0f, onEdge, Tolerance);
            Assert.Less(centre, nearEdge, "the field has to point at the nearest way out");
        }

        // This is the claim the rasterizer's lock-free min is built on. Clearance is SIGNED now, so it
        // is stored offset by the influence radius: the whole stored range is non-negative and the int
        // order is still the float order.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void EncodeClearance_IsMonotone_OverASweep()
        {
            const float radius = 4f;

            var previous = ReflexMath.EncodeClearance(-radius, radius);
            for (var i = 1; i <= 200000; i++)
            {
                var clearance = -radius + i * 0.00004f;
                var encoded = ReflexMath.EncodeClearance(clearance, radius);

                Assert.GreaterOrEqual(encoded, previous, $"clearance {clearance}");
                Assert.AreEqual(clearance, ReflexMath.DecodeClearance(encoded, radius), 0.001f,
                    $"clearance {clearance} must survive the round trip");
                previous = encoded;
            }
        }

        /// <summary> Depth has to survive the encoding, or the gradient out of a collider is lost
        /// between the rasterizer and everything that reads it. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void EncodeClearance_KeepsDepthInsideACollider()
        {
            const float radius = 4f;

            var shallow = ReflexMath.EncodeClearance(-0.5f, radius);
            var deep = ReflexMath.EncodeClearance(-2f, radius);

            Assert.Less(deep, shallow, "deeper inside has to compare worse");
            Assert.AreEqual(-2f, ReflexMath.DecodeClearance(deep, radius), 0.001f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void EncodeClearance_SaturatesBeyondSight_AndOnNaN()
        {
            const float radius = 4f;

            Assert.AreEqual(0, ReflexMath.EncodeClearance(-radius, radius));
            Assert.AreEqual(0, ReflexMath.EncodeClearance(-100f, radius));
            Assert.AreEqual(0, ReflexMath.EncodeClearance(float.NegativeInfinity, radius));
            Assert.AreEqual(0, ReflexMath.EncodeClearance(float.NaN, radius),
                "a NaN has to read as the most dangerous value, never as the safest");
        }

        // Forgive is the horizon working or not working, and the first shipped version got it wrong in
        // the one way that is invisible: it added the slack unconditionally, so a cell the bot was
        // about to be killed in read as nearly clear, and the bot ignored every laser until one or two
        // frames before impact - having built a whole lookahead to do it.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Forgive_NeverTurnsAHitIntoClearance()
        {
            Assert.AreEqual(0f, ReflexMath.Forgive(-0.2f, 3.4f), Tolerance,
                "a lethal cell may be forgiven up to touching, never past it");
            Assert.AreEqual(0f, ReflexMath.Forgive(-9f, 100f), Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Forgive_StillCreditsAClearCell()
        {
            Assert.AreEqual(1f, ReflexMath.Forgive(1f, 0f), Tolerance);
            Assert.AreEqual(4.4f, ReflexMath.Forgive(1f, 3.4f), Tolerance);
        }

        /// <summary> The ordering decay exists for still has to hold: the same hit further away
        /// compares better - just never better than touching. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Forgive_OrdersNearDangerBelowFarDanger()
        {
            var near = ReflexMath.Forgive(-0.2f, 0.1f);
            var far = ReflexMath.Forgive(-0.2f, 3.4f);

            Assert.Less(near, far);
            Assert.LessOrEqual(far, 0f);
        }

        // THE FLATTENING IS THE POINT, and this pins it because it reads as a defect. Restoring the
        // depth of a forgiven hit - scaling towards zero rather than clamping onto it - was measured
        // and cost eleven hits against five on volcano. How deep a cell will be inside a wall in a
        // second and a half is not information the bot may act on; WHEN it becomes one is, and that
        // lives in FirstHit.

        /// <summary> Two hits no deeper than the slack compare EQUAL however differently deep they
        /// are, so the comparison falls through to the date rather than to the depth. Beyond the slack
        /// the depth does survive - the cap is at touching, it is not an erasure. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Forgive_WithinTheSlack_ErasesDepth()
        {
            Assert.AreEqual(ReflexMath.Forgive(-0.1f, 4f), ReflexMath.Forgive(-3.9f, 4f), Tolerance,
                "how deep a future hit is must not outweigh when it lands");
            Assert.AreEqual(-2f, ReflexMath.Forgive(-6f, 4f), Tolerance,
                "past the slack it is no longer forgiven, only capped");
        }

        #endregion

        #region The camera edge

        // A WEIGHT MAY SOFTEN A PREFERENCE, IT MAY NEVER FLIP A VERDICT'S SIGN. The whole point of
        // the asymmetry, and the property worth pinning with a sweep rather than with a case: outside
        // the frame is somewhere the avatar is clamped out of, so no tuning may report it as room.

        /// <summary> No weight, at any distance outside the frame, may turn leaving it into clearance -
        /// and the answer is the distance itself until the floor takes over. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void EdgeClearance_OutsideTheFrame_StaysNegative_AtEveryWeight()
        {
            const float influence = 4f;

            for (var w = 0; w <= 20; w++)
            for (var d = 1; d <= 40; d++)
            {
                var weight = w / 20f;
                var distance = -d / 4f;
                var clearance = ReflexMath.EdgeClearance(distance, weight, influence);

                Assert.AreEqual(math.max(distance, -influence), clearance, 1e-4f,
                    "a weight rewrote a distance outside the frame");
                Assert.Less(clearance, 0f);
            }
        }

        /// <summary> Inside, the weight does what it is for: 1 reports the true distance, 0 removes the
        /// border from the answer entirely. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void EdgeClearance_Inside_InterpolatesBetweenTruthAndIndifference()
        {
            const float influence = 4f;

            Assert.AreEqual(1f, ReflexMath.EdgeClearance(1f, 1f, influence), 1e-4f);
            Assert.AreEqual(influence, ReflexMath.EdgeClearance(1f, 0f, influence), 1e-4f);
            Assert.AreEqual(2.5f, ReflexMath.EdgeClearance(1f, 0.5f, influence), 1e-4f);
        }

        /// <summary> And it never reports more room than the influence radius, whatever the frame size -
        /// which is what stops the border being an attractor towards the middle of the screen. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void EdgeClearance_DeepInside_SaturatesAtTheInfluenceRadius()
        {
            const float influence = 4f;

            Assert.AreEqual(influence, ReflexMath.EdgeClearance(50f, 1f, influence), 1e-4f);
            Assert.AreEqual(influence, ReflexMath.EdgeClearance(50f, 0.6f, influence), 1e-4f);
        }

        /// <summary> The value the first version shipped: at 0.6 a point one unit outside the frame
        /// read as +0.79 of room, which is why a moving camera walked straight over the bot. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void EdgeClearance_TheShippedWeight_NoLongerRewritesLeavingTheFrame()
        {
            Assert.Less(ReflexMath.EdgeClearance(-1f, 0.6f, 4f), 0f);
        }

        #endregion

        #region The camera bias

        /// <summary> Neither the middle of the frame nor its border: the preference peaks between them
        /// and falls to nothing at both. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void CameraBias_PeaksAtTheSweetSpot_AndVanishesAtBothEnds()
        {
            Assert.AreEqual(0f, ReflexMath.CameraBias(new float2(0.5f, 0.5f), 0.5f), 1e-3f,
                "dead centre is the half that had to be asked for");
            Assert.AreEqual(0f, ReflexMath.CameraBias(new float2(0f, 0.5f), 0.5f), 1e-3f,
                "and the border is the half the constraint already covers");
            Assert.AreEqual(1f, ReflexMath.CameraBias(new float2(0.25f, 0.5f), 0.5f), 1e-3f);
        }

        /// <summary> It is a property of how far from the centre a point is, not of which way. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void CameraBias_IsSymmetricAboutTheCentre()
        {
            for (var i = 0; i <= 10; i++)
            {
                var offset = i / 20f;
                Assert.AreEqual(
                    ReflexMath.CameraBias(new float2(0.5f - offset, 0.5f), 0.5f),
                    ReflexMath.CameraBias(new float2(0.5f + offset, 0.5f), 0.5f), 1e-4f);
                Assert.AreEqual(
                    ReflexMath.CameraBias(new float2(0.5f, 0.5f - offset), 0.5f),
                    ReflexMath.CameraBias(new float2(0.5f, 0.5f + offset), 0.5f), 1e-4f);
            }
        }

        /// <summary> The sweet spot is what moves it: at 0 the centre is liked best again, at 1 the
        /// border is - so the same term expresses every taste including the one this replaced. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void CameraBias_TheSweetSpotMovesWhereItPeaks()
        {
            var centre = new float2(0.5f, 0.5f);
            var border = new float2(0.01f, 0.5f);

            Assert.Greater(ReflexMath.CameraBias(centre, 0f), ReflexMath.CameraBias(border, 0f));
            Assert.Greater(ReflexMath.CameraBias(border, 1f), ReflexMath.CameraBias(centre, 1f));
        }

        /// <summary> Bounded, so its weight really is the most it can ever be worth. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void CameraBias_StaysInsideTheUnitRange_OverTheWholeFrame()
        {
            for (var y = 0; y <= 20; y++)
            for (var x = 0; x <= 20; x++)
            for (var s = 0; s <= 10; s++)
            {
                var bias = ReflexMath.CameraBias(new float2(x / 20f, y / 20f), s / 10f);
                Assert.GreaterOrEqual(bias, 0f);
                Assert.LessOrEqual(bias, 1f);
            }
        }

        #endregion

        #region Steering

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ArrivalMagnitude_InsideTheDeadband_IsExactlyZero()
        {
            Assert.AreEqual(0f, ReflexMath.ArrivalMagnitude(0f, 1.2f, 0.05f), Tolerance);
            Assert.AreEqual(0f, ReflexMath.ArrivalMagnitude(0.05f, 1.2f, 0.05f), Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ArrivalMagnitude_FarAway_IsFullSpeed()
            => Assert.AreEqual(1f, ReflexMath.ArrivalMagnitude(10f, 1.2f, 0.05f), Tolerance);

        /// <summary> The taper is the fix for the overshoot-flip-overshoot cycle that reads as
        /// twitching: the bot has to slow as it lands rather than run into its target at full speed
        /// and be carried past it. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ArrivalMagnitude_TapersMonotonically_InsideTheArriveRadius()
        {
            var previous = 0f;
            for (var i = 1; i <= 20; i++)
            {
                var magnitude = ReflexMath.ArrivalMagnitude(i * 0.06f, 1.2f, 0.05f);
                Assert.GreaterOrEqual(magnitude, previous);
                Assert.LessOrEqual(magnitude, 1f);
                previous = magnitude;
            }
        }

        /// <summary> Smoothing has to be frame-rate independent, or the bot turns faster on a faster
        /// machine and plays a different game - the fight this engine's audio clock already had. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void SmoothHeading_ReachesTheSamePlace_AtAnyFrameRate()
        {
            var slow = new float2(0f, 1f);
            var fast = new float2(0f, 1f);
            var target = new float2(1f, 0f);

            for (var i = 0; i < 30; i++)
                slow = ReflexMath.SmoothHeading(slow, target, ReflexMath.SmoothingAlpha(0.09f, 1f / 30f));
            for (var i = 0; i < 120; i++)
                fast = ReflexMath.SmoothHeading(fast, target, ReflexMath.SmoothingAlpha(0.09f, 1f / 120f));

            Assert.AreEqual(slow.x, fast.x, 0.01f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SmoothHeading_NeverJumpsStraightToTheTarget()
        {
            var moved = ReflexMath.SmoothHeading(new float2(0f, 1f), new float2(1f, 0f),
                ReflexMath.SmoothingAlpha(0.09f, 1f / 60f));

            Assert.Greater(moved.x, 0f);
            Assert.Less(moved.x, 1f, "a step change in the field must not be a step change in the bot");
        }

        // THE WHOLE POINT OF SEPARATING THE TWO. A turn used to cost speed, so a target flickering
        // between two cells left the bot barely moving in a place where moving was the only way out.

        /// <summary> However sharp the turn, the heading stays unit length. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void SmoothHeading_KeepsUnitLength_ThroughAnyTurn()
        {
            var heading = new float2(1f, 0f);
            var alpha = ReflexMath.SmoothingAlpha(0.09f, 1f / 60f);

            // Alternating opposites is the flicker itself, at its worst.
            for (var i = 0; i < 40; i++)
            {
                heading = ReflexMath.SmoothHeading(heading,
                    new float2(i % 2 == 0 ? -1f : 1f, 0f) * 0.5f, alpha);
                Assert.AreEqual(1f, math.length(heading), 1e-3f, $"step {i}");
            }
        }

        /// <summary> A tick in the deadband asks for nothing and must not erase which way the bot was
        /// facing - the tick after it would otherwise start its turn from scratch. </summary>
        // A REVERSAL USED TO BE A FIXED POINT OF THIS FILTER, and it is the one angle where being
        // stuck costs a life. Lerping the VECTOR blends towards the goal in Cartesian space, and at
        // 180 degrees that blend stays collinear with the old heading, so normalizing it
        // hands back the old heading and the achieved turn is EXACTLY ZERO. The bot could not turn
        // round until noise broke the collinearity.

        /// <summary> A heading asked to reverse actually reverses, and gets most of the way there in
        /// a handful of frames rather than never. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SmoothHeading_Reversal_IsNotAFixedPoint()
        {
            var heading = new float2(1f, 0f);
            var target = new float2(-1f, 0f);
            var alpha = ReflexMath.SmoothingAlpha(0.04f, 1f / 60f);

            var first = ReflexMath.SmoothHeading(heading, target, alpha);
            Assert.Less(math.dot(first, heading), 0.999f,
                "a reversal has to make progress on the very first frame");

            for (var i = 0; i < 12; i++) heading = ReflexMath.SmoothHeading(heading, target, alpha);

            Assert.Less(math.dot(heading, new float2(1f, 0f)), -0.5f,
                "and it has to be most of the way round within a fifth of a second");
            Assert.AreEqual(1f, math.length(heading), 1e-4f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SmoothHeading_ZeroRequest_KeepsTheHeading()
        {
            var heading = math.normalize(new float2(1f, 2f));

            Assert.AreEqual(heading.x, ReflexMath.SmoothHeading(heading, float2.zero, 0.5f).x, 1e-5f);
            Assert.AreEqual(heading.y, ReflexMath.SmoothHeading(heading, float2.zero, 0.5f).y, 1e-5f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SmoothingAlpha_ZeroResponse_IsInstant()
            => Assert.AreEqual(1f, ReflexMath.SmoothingAlpha(0f, 1f / 60f), Tolerance);

        #endregion

        #region Sampling margin

        // The one correction that makes the field pessimistic rather than optimistic. A cell holds the
        // clearance at its CENTRE, so the truth anywhere inside it can be worse by up to half a
        // diagonal - which is the size of the error both corpus levels ended up dying to.

        /// <summary> Large enough that the cap never binds - the cap has its own test. </summary>
        private const float Uncapped = 1000f;

        /// <summary> Half a cell's diagonal, in world units. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SamplingMargin_IsHalfACellDiagonal()
        {
            // A 32x18 grid over a 32x18 camera makes every cell exactly one unit square.
            Assert.AreEqual(math.sqrt(2f) * 0.5f,
                ReflexMath.SamplingMargin(new float2(32f, 18f), new int2(32, 18), Uncapped), 1e-4f);
        }

        /// <summary> A finer grid buys a smaller margin, which is the whole trade it represents. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SamplingMargin_ShrinksWithResolution()
        {
            var coarse = ReflexMath.SamplingMargin(new float2(40f, 22f), new int2(32, 18), Uncapped);
            var fine = ReflexMath.SamplingMargin(new float2(40f, 22f), new int2(64, 36), Uncapped);

            Assert.AreEqual(coarse * 0.5f, fine, 1e-4f, "twice the cells, half the error");
        }

        /// <summary> And it follows the camera, so a zoomed-out level is measured more coarsely and
        /// the bot is told so. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SamplingMargin_GrowsWithTheCamera()
        {
            var near = ReflexMath.SamplingMargin(new float2(20f, 11f), new int2(32, 18), Uncapped);
            var far = ReflexMath.SamplingMargin(new float2(40f, 22f), new int2(32, 18), Uncapped);

            Assert.AreEqual(near * 2f, far, 1e-4f);
        }

        // Shipped at zero, and the measurement is the reason: weathergirl plays on a frame 107 units
        // across, so the 32x18 grid has cells of 3.33 units - eight times the avatar radius. Applied
        // whole the margin took the bot from clearing 46% of that level to 13%; capped at one radius it
        // still measured 13%. The cap is what will make it usable once the grid is fine enough.

        /// <summary> It never exceeds its cap. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SamplingMargin_NeverExceedsItsCap()
        {
            // A 200-wide frame on the shipped grid: cells of ~6 units against an avatar of 0.4.
            Assert.AreEqual(0.4f,
                ReflexMath.SamplingMargin(new float2(200f, 112f), new int2(32, 18), 0.4f), 1e-4f);
        }

        /// <summary> On a grid fine enough for the camera it is the real bound, not the cap. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SamplingMargin_OnAFineGrid_IsTheRealBound()
        {
            var margin = ReflexMath.SamplingMargin(new float2(20f, 11f), new int2(64, 36), 0.4f);
            Assert.Less(margin, 0.4f, "a fine grid should be trusted further than the cap allows");
            Assert.Greater(margin, 0f);
        }

        /// <summary> A cap of zero switches it off outright, which is how it ships. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SamplingMargin_ZeroCap_IsOff()
            => Assert.AreEqual(0f,
                ReflexMath.SamplingMargin(new float2(200f, 112f), new int2(32, 18), 0f), 1e-5f);

        /// <summary> A degenerate resolution may not divide by zero. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SamplingMargin_ZeroResolution_IsFinite()
            => Assert.IsTrue(math.isfinite(
                ReflexMath.SamplingMargin(new float2(40f, 22f), int2.zero, Uncapped)));

        #endregion

        #region The window

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void DecayWeight_Now_IsOne()
            => Assert.AreEqual(1f, ReflexMath.DecayWeight(0f, 0.25f), Tolerance);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void DecayWeight_FallsMonotonically()
        {
            var previous = ReflexMath.DecayWeight(0f, 0.25f);
            for (var i = 1; i <= 40; i++)
            {
                var weight = ReflexMath.DecayWeight(i * 0.02f, 0.25f);
                Assert.Less(weight, previous);
                previous = weight;
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SlotSlack_NowIsNothing_FarIsTheWholeRadius()
        {
            Assert.AreEqual(0f, ReflexMath.SlotSlack(0f, 0.25f, 4f), Tolerance);
            Assert.AreEqual(4f, ReflexMath.SlotSlack(100f, 0.25f, 4f), Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SlotAheadSeconds_FrozenOrHeadSlot_IsZero()
        {
            Assert.AreEqual(0f, ReflexMath.SlotAheadSeconds(0, 1, 60, 1f), Tolerance);
            Assert.AreEqual(0f, ReflexMath.SlotAheadSeconds(10, 0, 60, 0f), Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SlotAheadSeconds_MeasuresRealTime_NotFrames()
        {
            // 30 slots of one frame each, at 60fps and full speed, is half a real second.
            Assert.AreEqual(0.5f, ReflexMath.SlotAheadSeconds(30, 1, 60, 1f), Tolerance);
            // The same 30 frames pass in half the time when the level plays twice as fast.
            Assert.AreEqual(0.25f, ReflexMath.SlotAheadSeconds(30, 1, 60, 2f), Tolerance);
            // Direction does not change how far away a slot is.
            Assert.AreEqual(0.5f, ReflexMath.SlotAheadSeconds(30, -1, 60, -1f), Tolerance);
        }

        #endregion

        #region Stride

        [TestCase(0f)]
        [TestCase(0.00001f)]
        [TestCase(-0.00001f)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveStride_StoppedLevel_IsFrozen(float speed)
            => Assert.AreEqual(0, ReflexMath.ResolveStride(0.5f, 60, speed, 30));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveStride_FollowsTheDirectionOfTime()
        {
            Assert.Greater(ReflexMath.ResolveStride(0.5f, 60, 1f, 30), 0);
            Assert.Less(ReflexMath.ResolveStride(0.5f, 60, -1f, 30), 0);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveStride_SlowLevel_NeverStepsLessThanOneFrame()
            => Assert.AreEqual(1, ReflexMath.ResolveStride(0.5f, 60, 0.05f, 30));

        // The cost model, stated as a test: how many slots a tick eats - i.e. how many future frames
        // get built - is CAPPED by the display rate and the horizon, never by how fast the level is
        // playing. That is what makes "about one build per tick" a property rather than a hope, and it
        // is why the stride floats with the speed at all.
        //
        // A ceiling, not an equality, and the gap is on the cheap side: below roughly half speed the
        // ideal stride falls under one frame, the floor takes over, and the ring then reaches further
        // ahead in real seconds than asked while being consumed more slowly. See ResolveStride.

        /// <summary> Worst-case future frames built per tick, over the whole legal speed range. A
        /// stride is a whole number of frames, so the cancellation is exact only where the ideal
        /// stride already IS one - everywhere else the rounding leaves a remainder, and the peak sits
        /// just under a speed of 1.5, where the ideal stride is nearly 1.5 and the taken one is 1. </summary>
        private const float SlotsPerTickCeiling = 1.5f;

        private const float Horizon = 0.5f;
        private const int Framerate = 60;
        private const int RingSlots = 30;
        private const float DisplayDelta = 1f / 60f;

        private static float SlotsPerTick(float speed)
        {
            var stride = ReflexMath.ResolveStride(Horizon, Framerate, speed, RingSlots);
            Assert.AreNotEqual(0, stride, $"speed {speed} must not read as frozen");
            return Framerate * math.abs(speed) * DisplayDelta / math.abs(stride);
        }

        /// <summary> The cost model, swept rather than sampled: however fast the level is played, a
        /// tick may never ask for more than this many builds. The bound is what makes the ring
        /// affordable at all, and it holds in both directions of time. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ResolveStride_SlotsPerTick_StayUnderBudget_AcrossTheLegalSpeedRange()
        {
            // FrameRules.MinSpeed / MaxSpeed, walked at the step a drag-to-scrub label quantizes to.
            for (var step = 1; step <= 20; step++)
            {
                var speed = step * 0.1f;
                Assert.LessOrEqual(SlotsPerTick(speed), SlotsPerTickCeiling, $"speed {speed}");
                Assert.LessOrEqual(SlotsPerTick(-speed), SlotsPerTickCeiling, $"speed -{speed}");
            }
        }

        /// <summary> Where the ideal stride lands on a whole frame the speed cancels exactly, which is
        /// the property the ring's sizing was chosen for. </summary>
        [TestCase(1f)]
        [TestCase(2f)]
        [TestCase(-1f)]
        [TestCase(-2f)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ResolveStride_WholeFrameStride_ConsumesExactlyOneSlotPerTick(float speed)
            => Assert.AreEqual(1f, SlotsPerTick(speed), 0.01f, $"speed {speed}");

        /// <summary> The floor's own consequence, pinned so it reads as designed rather than as a bug:
        /// a slow level looks further ahead than the horizon asked and costs less to do it. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ResolveStride_BelowTheFloor_OverreachesAndCostsLess()
        {
            const float horizon = 0.5f;
            const int framerate = 60;
            const int slots = 30;

            var stride = ReflexMath.ResolveStride(horizon, framerate, 0.5f, slots);
            Assert.AreEqual(1, stride, "the stride is expected to be sitting on its floor here");

            var reach = ReflexMath.SlotAheadSeconds(slots, stride, framerate, 0.5f);
            Assert.Greater(reach, horizon, "a floored stride reaches further than the horizon asked");

            var slotsPerTick = framerate * 0.5f / 60f / math.abs(stride);
            Assert.Less(slotsPerTick, 1f, "and it consumes the ring more slowly, i.e. builds less");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void StrideChanged_IgnoresAWobbleOfOne_ButNeverTheSignOrTheFreeze()
        {
            Assert.IsFalse(ReflexMath.StrideChanged(4, 4));
            Assert.IsFalse(ReflexMath.StrideChanged(4, 5));
            Assert.IsFalse(ReflexMath.StrideChanged(4, 3));
            Assert.IsTrue(ReflexMath.StrideChanged(4, 6));
            Assert.IsTrue(ReflexMath.StrideChanged(1, -1));
            Assert.IsTrue(ReflexMath.StrideChanged(1, 0));
            Assert.IsTrue(ReflexMath.StrideChanged(0, 1));
        }

        #endregion

        #region The anchor

        // The window's phase has to belong to the level rather than to the launch: two runs of the
        // same build cleared 54.6% and 13.2% of weathergirl because the ring anchored on whatever
        // frame the bot woke up on, and a stride of 3 gives three different futures to sample.

        /// <summary> Snapping lands on a multiple of the stride, so the same level frame always gives
        /// the same anchor. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SnapAnchor_LandsOnAMultipleOfTheStride()
        {
            // The lattice is anchored on the timeline's first frame, so the multiples are counted
            // from there rather than from a zero that is no longer a frame.
            Assert.AreEqual(F(9), ReflexMath.SnapAnchor(F(9), 3));
            Assert.AreEqual(F(9), ReflexMath.SnapAnchor(F(10), 3));
            Assert.AreEqual(F(9), ReflexMath.SnapAnchor(F(11), 3));
            Assert.AreEqual(F(12), ReflexMath.SnapAnchor(F(12), 3));
        }

        /// <summary> The remainder always has the STRIDE's sign, which is what makes the first tick
        /// advance zero slots instead of reading as a jump backwards. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void SnapAnchor_FirstTick_AdvancesNothing_AtEveryStride()
        {
            for (var stride = -8; stride <= 8; stride++)
            {
                if (stride == 0) continue;

                for (var frame = -40; frame <= 40; frame++)
                {
                    var anchor = ReflexMath.SnapAnchor(frame, stride);
                    var key = new ReflexRingKey(anchor, stride, 60, 1u, 0);

                    Assert.AreEqual(0, key.SlotsAdvanced(frame),
                        $"frame {frame} at stride {stride} must start on its own anchor");
                }
            }
        }

        /// <summary> A frozen ring has no stride to snap to and keeps the frame it is paused on. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SnapAnchor_Frozen_IsTheFrameItself()
            => Assert.AreEqual(1234, ReflexMath.SnapAnchor(1234, 0));

        #endregion

        #region Reachability

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void WalkRadius_IsSpeedTimesHorizon()
            => Assert.AreEqual(5f, ReflexMath.WalkRadius(10f, 0.5f), Tolerance);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void DashRadius_ReplacesWalkingForTheLengthOfTheDash()
        {
            // 0.3s of walking at 10 plus 0.2s of dashing at 50 - not 0.5s of walking plus the dash.
            Assert.AreEqual(3f + 10f, ReflexMath.DashRadius(10f, 50f, 0.2f, 0.5f), Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void DashRadius_IsNeverShorterThanWalking()
        {
            Assert.AreEqual(ReflexMath.WalkRadius(10f, 0.5f), ReflexMath.DashRadius(10f, 0f, 0.2f, 0.5f),
                Tolerance);
            Assert.AreEqual(ReflexMath.WalkRadius(10f, 0.5f), ReflexMath.DashRadius(10f, 50f, 0f, 0.5f),
                Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void DashRadius_HorizonShorterThanTheDash_IsAllDash()
            => Assert.AreEqual(5f, ReflexMath.DashRadius(10f, 50f, 0.2f, 0.1f), Tolerance);

        #endregion

        // THE EDGE TERM HAS TO LIVE ON THE SAME SCALE AS THE OBSTACLE FIELD, and it did not. The ring
        // encodes obstacle clearance so it cannot fall below -InfluenceRadius; the signed distance to
        // a rectangle has no such bound. The collapse takes a MIN, so one unbounded term decides every
        // cell it touches - and at a 1.5 s horizon on a camera panning 69 units a second, the last
        // slot's rectangle misses the first one entirely and every visible cell is tens of units
        // outside it. The whole grid read about -40, `safe 0`, for hundreds of ticks.

        /// <summary> However far outside the frame a point is, it is never worse than a full influence
        /// radius - the same floor the obstacle field has. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void EdgeClearance_Outside_IsFlooredAtTheInfluenceRadius()
        {
            Assert.AreEqual(-4f, ReflexMath.EdgeClearance(-40f, 0.6f, 4f), Tolerance);
            Assert.AreEqual(-4f, ReflexMath.EdgeClearance(-4000f, 0.6f, 4f), Tolerance);
        }

        /// <summary> Inside the floor it is still the raw distance, so the bot still knows which way
        /// out is nearer while it can still act on it. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void EdgeClearance_JustOutside_KeepsItsOrdering()
        {
            Assert.Less(ReflexMath.EdgeClearance(-3f, 0.6f, 4f), ReflexMath.EdgeClearance(-1f, 0.6f, 4f));
            Assert.AreEqual(-1f, ReflexMath.EdgeClearance(-1f, 0.6f, 4f), Tolerance);
        }

        #region Reach

        // The floor exists because volcano's widest camera makes a cell (5.57) larger than what the
        // avatar walks in a horizon (10 * 0.5 = 5), at which point the filter admits exactly one
        // candidate - the cell the bot is standing in - and the bot has no choice left to make.

        /// <summary> With room to spare the physical reach is the answer, untouched. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ReachRadius_WhenWalkingAlreadyCoversCells_IsTheWalk()
            => Assert.AreEqual(40f,
                ReflexMath.AtLeastCells(40f, new float2(32f, 18f), new int2(32, 18), 2f), 1e-3f);

        /// <summary> And when a cell outgrows the walk, the floor takes over. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ReachRadius_WhenACellOutgrowsTheWalk_IsTheFloor()
        {
            // volcano's own numbers: a 178 x 100 camera over 32 x 18 cells is 5.57 a side.
            var reach = ReflexMath.AtLeastCells(5f, new float2(178f, 100f), new int2(32, 18), 2f);

            Assert.Greater(reach, 5f, "five units cannot be the answer when a cell is 5.57");
            Assert.AreEqual(math.length(new float2(178f / 32f, 100f / 18f)) * 2f, reach, 1e-3f);
        }

        /// <summary> Zero cells switches the floor off entirely, which is what makes it a setting. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ReachRadius_ZeroCells_LeavesTheWalkAlone()
            => Assert.AreEqual(5f,
                ReflexMath.AtLeastCells(5f, new float2(178f, 100f), new int2(32, 18), 0f), 1e-4f);

        #endregion

        #region Probing

        // The fan the narrowphase tests. Index 0 IS the heading the bot already chose, which is what
        // makes the check free when the way is clear and gives the comparison a natural incumbent.

        /// <summary> Index 0 is the intended heading, untouched. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ProbeDirection_Zero_IsTheIntendedHeading()
        {
            var intended = math.normalize(new float2(1f, 2f));
            Assert.AreEqual(intended.x, ReflexMath.ProbeDirection(intended, 0, 16).x, 1e-4f);
            Assert.AreEqual(intended.y, ReflexMath.ProbeDirection(intended, 0, 16).y, 1e-4f);
        }

        /// <summary> Half a fan round is the exact opposite, which pins both the spacing and the
        /// direction of travel. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ProbeDirection_HalfWayRound_IsTheOpposite()
        {
            var intended = new float2(1f, 0f);
            var opposite = ReflexMath.ProbeDirection(intended, 8, 16);

            Assert.AreEqual(-1f, opposite.x, 1e-3f);
            Assert.AreEqual(0f, opposite.y, 1e-3f);
        }

        /// <summary> Every heading in the fan keeps the intended vector's length, so a deflection never
        /// changes how fast the bot is going - only where. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ProbeDirection_PreservesLength()
        {
            var intended = math.normalize(new float2(-3f, 1f));
            for (var i = 0; i < 16; i++)
                Assert.AreEqual(1f, math.length(ReflexMath.ProbeDirection(intended, i, 16)), 1e-3f);
        }

        /// <summary> Surviving further beats everything: a heading that clears more probed steps wins
        /// however cramped the field says it is and however far it turns. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void IsBetterDeflection_MoreClearStepsWinsOutright()
        {
            Assert.IsTrue(ReflexMath.IsBetterDeflection(3, -5f, -1f, 1, 9f, 1f));
            Assert.IsFalse(ReflexMath.IsBetterDeflection(1, 9f, 1f, 3, -5f, -1f));
        }

        /// <summary> Between headings that survive equally far, the field decides. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void IsBetterDeflection_ThenTheField()
            => Assert.IsTrue(ReflexMath.IsBetterDeflection(2, 5f, -1f, 2, 1f, 1f));

        /// <summary> And only then the angle, so the bot turns by the least it can get away with. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void IsBetterDeflection_ThenTheSmallestTurn()
            => Assert.IsTrue(ReflexMath.IsBetterDeflection(2, 5f, 0.9f, 2, 5f, -0.9f));

        #endregion

        #region Choosing

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void IsBetter_MoreClearanceWins()
            => Assert.IsTrue(ReflexMath.IsBetter(2f, int.MaxValue, 10f, 1f, int.MaxValue, 0f));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void IsBetter_EqualClearance_PrefersTheNearerCell()
            => Assert.IsTrue(ReflexMath.IsBetter(1f, int.MaxValue, 1f, 1f, int.MaxValue, 2f));

        /// <summary> With something lethal on the table, surviving longer outranks clearance - which is
        /// the whole of "minimise the damage", and it must not fire when nothing is lethal. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void IsBetter_WhenSomethingIsLethal_TheLaterHitWins()
        {
            Assert.IsTrue(ReflexMath.IsBetter(-2f, 20, 0f, -0.1f, 5, 0f));
            Assert.IsFalse(ReflexMath.IsBetter(-0.1f, 5, 0f, -2f, 20, 0f));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void IsBetter_NothingLethal_IgnoresTheHitIndexEntirely()
            => Assert.IsTrue(ReflexMath.IsBetter(2f, 5, 0f, 1f, 20, 0f));

        // ZERO IS INCLUSIVE, and it has to stay that way even though nothing piles up on it any more.
        // The clamping version of Forgive put every forgiven hit on exactly 0.000, which is what this
        // boundary was written for; the scaling version spreads them over the negatives instead. What
        // survives unchanged is the REASON: a cell at zero is touching, touching is being hit, and a
        // comparison that treats it as clear falls through to "whichever is nearest" - which is how
        // the bot walked into the nearer of two lethal cells on weathergirl.

        /// <summary> Exactly zero is touching, so the later hit still wins. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void IsBetter_AtExactlyZero_StillPrefersTheLaterHit()
        {
            Assert.IsTrue(ReflexMath.IsBetter(0f, 20, 0f, 0f, 5, 0f));
            Assert.IsFalse(ReflexMath.IsBetter(0f, 5, 0f, 0f, 20, 0f));
        }

        /// <summary> And distance may not overrule it: the nearer of two forgiven cells is not the
        /// better one when it is the one that gets hit first. This is the weathergirl failure. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void IsBetter_ForgivenRegion_DoesNotFallThroughToDistance()
            => Assert.IsTrue(ReflexMath.IsBetter(0f, 30, 9f, 0f, 2, 0.1f));

        /// <summary> One side at zero is enough to make it a lethal comparison - the rung asks whether
        /// EITHER cell is unsafe, not whether both are. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void IsBetter_OneSideAtZero_StillComparesHits()
            => Assert.IsTrue(ReflexMath.IsBetter(0f, int.MaxValue, 5f, 1f, 3, 0f));

        #endregion
    }
}