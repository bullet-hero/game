using BH.SDK.Transforms;
using BH.Services.GameEditor.Utils;
using NUnit.Framework;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Tests
{
    // "SHOW ME WHAT THE BOT SEES" IS ONLY USEFUL IF WHAT IS DRAWN IS THE SHAPE OF THE DANGER, and
    // this is where that is decided. The overlay computes nothing about the bot - every number is
    // read back off the lookahead the decision came from - so the only thing it can get wrong is the
    // presentation, and getting the presentation wrong makes the tool lie in a way an author cannot
    // tell from the bot being wrong.
    //
    // TWO DECISIONS CARRY THE WHOLE RAMP, and both are the kind that read as arbitrary until the
    // case that needs them appears:
    //
    //   A CELL THE BOT CONSIDERS SAFE DRAWS NOTHING AT ALL. Fading to transparent at the influence
    //     radius rather than to a pale colour is what leaves the level itself visible under the
    //     overlay - the grid covers the whole camera, so anything drawn in a clear cell is drawn
    //     over every clear cell, i.e. over most of the screen.
    //
    //   NEGATIVE CLEARANCE SATURATES rather than continuing the ramp. "More red than red" would make
    //     the deep interior of a large collider the loudest thing on screen, drowning out its
    //     boundary - which is the part being read.
    //
    // The transforms are the other half: a cell quad has to cover EXACTLY its own cell of the camera
    // the grid was resolved against, or the picture is offset from the field it describes and every
    // conclusion drawn from it is off by however much.

    /// <summary> ReflexDebugOverlayMath: the clearance ramp's two saturating ends, and the cell and
    /// marker transforms. </summary>
    public class ReflexDebugOverlayMathTests
    {
        private const float Tolerance = 1e-4f;
        private const float Radius = 4f;

        private static RectTransform2D Camera(float2 position = default)
            => new(position, 0f, new float2(16f, 9f));

        #region The ramp

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ACellWithFullClearance_DrawsNothing()
        {
            var color = ReflexDebugOverlayMath.ResolveCellColor(Radius, Radius, 1f);

            Assert.AreEqual(0f, color.w, Tolerance, "a safe cell was painted over the level");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ACellBeyondTheInfluenceRadius_DrawsNothingEither()
        {
            Assert.AreEqual(0f, ReflexDebugOverlayMath.ResolveCellColor(Radius * 10f, Radius, 1f).w, Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ACellWithNoClearance_IsTheLoudestItGets()
        {
            var color = ReflexDebugOverlayMath.ResolveCellColor(0f, Radius, 1f);

            Assert.AreEqual(ReflexDebugOverlayMath.MaxCellOpacity, color.w, Tolerance);
            Assert.Greater(color.x, color.y, "zero clearance is not the red end of the ramp");
        }

        // The saturating end: everything at or below zero reads the same, so a big collider's
        // interior cannot outshout its own boundary.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void NegativeClearance_ReadsExactlyLikeZero()
        {
            var atZero = ReflexDebugOverlayMath.ResolveCellColor(0f, Radius, 1f);

            foreach (var clearance in new[] { -0.1f, -1f, -100f })
            {
                var color = ReflexDebugOverlayMath.ResolveCellColor(clearance, Radius, 1f);
                Assert.AreEqual(atZero, color, $"clearance {clearance} is louder than zero");
            }
        }

        // Monotone in between, or the picture reads as noise rather than as a field.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TheRamp_FadesMonotonicallyAsClearanceGrows()
        {
            var previous = float.PositiveInfinity;

            for (var clearance = 0f; clearance <= Radius; clearance += Radius / 16f)
            {
                var alpha = ReflexDebugOverlayMath.ResolveCellColor(clearance, Radius, 1f).w;

                Assert.LessOrEqual(alpha, previous + Tolerance,
                    $"the ramp got louder at clearance {clearance}");
                previous = alpha;
            }
        }

        // The author's own opacity setting scales the whole ramp and never past its own ceiling.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Opacity_ScalesTheRampAndIsClamped()
        {
            var half = ReflexDebugOverlayMath.ResolveCellColor(0f, Radius, 0.5f).w;
            var full = ReflexDebugOverlayMath.ResolveCellColor(0f, Radius, 1f).w;

            Assert.AreEqual(full * 0.5f, half, Tolerance);
            Assert.AreEqual(0f, ReflexDebugOverlayMath.ResolveCellColor(0f, Radius, 0f).w, Tolerance);
            Assert.AreEqual(full, ReflexDebugOverlayMath.ResolveCellColor(0f, Radius, 5f).w, Tolerance,
                "an opacity above one drew louder than the ceiling");
            Assert.AreEqual(0f, ReflexDebugOverlayMath.ResolveCellColor(0f, Radius, -1f).w, Tolerance,
                "a negative opacity did not clamp to zero");
        }

        // A radius of zero is a lookahead that has not been configured, and it must draw nothing
        // rather than divide by it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AZeroInfluenceRadius_DrawsNothingRatherThanDividingByIt()
        {
            var color = ReflexDebugOverlayMath.ResolveCellColor(1f, 0f, 1f);

            Assert.AreEqual(float4.zero, color);
            Assert.IsFalse(float.IsNaN(color.w));
        }

        #endregion

        #region Transforms

        // A cell quad covers exactly one cell of the camera: its size is the camera divided by the
        // resolution, and the whole grid tiles the camera with no gap and no overlap.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ACellQuad_IsExactlyOneCellOfTheCamera()
        {
            var camera = Camera();
            var resolution = new int2(8, 4);

            var transform = ReflexDebugOverlayMath.BuildCellTransform(new int2(0, 0), resolution, camera, 0f);

            Assert.AreEqual(camera.FullSize.x / resolution.x, transform.size.x, Tolerance);
            Assert.AreEqual(camera.FullSize.y / resolution.y, transform.size.y, Tolerance);
        }

        // Neighbouring cells are exactly one cell apart, which is what makes the grid a tiling
        // rather than a scatter - and it has to hold on an off-centre camera too.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void NeighbouringCells_AreExactlyOneCellApart()
        {
            var camera = Camera(new float2(30f, -12f));
            var resolution = new int2(8, 4);

            var origin = ReflexDebugOverlayMath.BuildCellTransform(new int2(2, 1), resolution, camera, 0f);
            var right = ReflexDebugOverlayMath.BuildCellTransform(new int2(3, 1), resolution, camera, 0f);
            var up = ReflexDebugOverlayMath.BuildCellTransform(new int2(2, 2), resolution, camera, 0f);

            Assert.AreEqual(origin.size.x, math.abs(right.position.x - origin.position.x), Tolerance);
            Assert.AreEqual(origin.position.y, right.position.y, Tolerance, "a step in x moved y");

            Assert.AreEqual(origin.size.y, math.abs(up.position.y - origin.position.y), Tolerance);
            Assert.AreEqual(origin.position.x, up.position.x, Tolerance, "a step in y moved x");
        }

        // The grid is drawn in the camera it was resolved against, rotation included - a grid drawn
        // axis-aligned over a rotated camera describes cells that are not the ones the bot read.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ACellQuad_TakesTheCamerasOwnRotation()
        {
            var camera = new RectTransform2D(float2.zero, 0.7f, new float2(16f, 9f));

            var transform = ReflexDebugOverlayMath.BuildCellTransform(new int2(1, 1), new int2(4, 4), camera, 0f);

            Assert.AreEqual(camera.rotation, transform.rotation, Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AMarker_IsSquareAndCentredOnItsPoint()
        {
            var position = new float2(3f, -4f);

            var transform = ReflexDebugOverlayMath.BuildMarkerTransform(position, 0.5f, 7f);

            Assert.AreEqual(position, transform.position);
            Assert.AreEqual(0.5f, transform.size.x, Tolerance);
            Assert.AreEqual(0.5f, transform.size.y, Tolerance);
            Assert.AreEqual(7f, transform.layer, Tolerance, "the marker ignored the layer it was given");
        }

        // A ring preset fills its square, so the square carrying a ring of radius r is 2r across -
        // half that and the ring reads as half the reach it describes.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ARing_IsItsOwnDiameterAcross()
        {
            var transform = ReflexDebugOverlayMath.BuildRingTransform(float2.zero, 2.5f, 0f);

            Assert.AreEqual(5f, transform.size.x, Tolerance);
            Assert.AreEqual(5f, transform.size.y, Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ARingOfNegativeRadius_CollapsesRatherThanInverting()
        {
            var transform = ReflexDebugOverlayMath.BuildRingTransform(float2.zero, -3f, 0f);

            Assert.AreEqual(0f, transform.size.x, Tolerance);
            Assert.AreEqual(0f, transform.size.y, Tolerance);
        }

        #endregion
    }
}
