using System.Collections.Generic;
using BH.Services.GameEditor.Utils;
using NUnit.Framework;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Tests
{
    /// <summary>
    /// SelectionBorderMath - the selection border's geometry. The one property everything else here
    /// serves is that the border's WEIGHT survives the composition onto its parent unchanged (the
    /// strips are the object's children, so the object's scale multiplies whatever they carry)
    /// while its SHAPE still describes that object's rect. The rest pins the corners closing, the
    /// border staying outside the object, and the dash count staying bounded when a huge object is
    /// zoomed into.
    /// </summary>
    [TestFixture]
    public class SelectionBorderMathTests
    {
        private static readonly float2 One = new(1f, 1f);

        private static List<SelectionBorderMath.Strip> Collect(float2 size, float2 scale,
            float thickness = 0.1f, float step = 0.5f)
        {
            var buffer = new List<SelectionBorderMath.Strip>();
            SelectionBorderMath.CollectStrips(size, scale, thickness, step, buffer);
            return buffer;
        }

        // Strip order is fixed by CollectStrips: bottom, right, top, left.
        private const int Bottom = 0;
        private const int Right = 1;
        private const int Top = 2;
        private const int Left = 3;

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CollectStrips_AlwaysEmitsOneStripPerEdge()
        {
            Assert.AreEqual(SelectionBorderMath.StripCount, Collect(One, One).Count);
            Assert.AreEqual(SelectionBorderMath.StripCount, Collect(float2.zero, One).Count);
        }

        // The whole point of the change: a child's size/position are multiplied by the parent's
        // scale in RectTransform2D.Apply, so a strip's local thickness times that scale is what
        // actually reaches the screen - and it must be the authored number for every scale.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Thickness_ComposesBackToTheAuthoredWorldWidth()
        {
            const float world = 0.08f;

            foreach (var scale in new[] { new float2(1f, 1f), new float2(4f, 4f), new float2(0.25f, 8f) })
            {
                var strips = Collect(One, scale, world);

                // a horizontal strip's own width runs along Y, a vertical one's along X
                Assert.AreEqual(world, strips[Bottom].Thickness * scale.y, 1e-5f);
                Assert.AreEqual(world, strips[Top].Thickness * scale.y, 1e-5f);
                Assert.AreEqual(world, strips[Right].Thickness * scale.x, 1e-5f);
                Assert.AreEqual(world, strips[Left].Thickness * scale.x, 1e-5f);
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void StepLength_ComposesBackToTheAuthoredWorldStep()
        {
            const float world = 0.4f;
            var scale = new float2(2f, 5f);

            // big enough that the dash cap can't be what sets the step here
            var strips = Collect(One, scale, 0.08f, world);

            Assert.AreEqual(world, strips[Bottom].StepLength * scale.x, 1e-5f); // runs along X
            Assert.AreEqual(world, strips[Right].StepLength * scale.y, 1e-5f); // runs along Y
        }

        // Size is deliberately NOT divided out - the border has to describe the object's rect.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Endpoints_FollowTheObjectsOwnSize()
        {
            var strips = Collect(new float2(4f, 2f), One, 0f, 0.5f);

            Assert.AreEqual(-2f, strips[Bottom].PointA.x, 1e-5f);
            Assert.AreEqual(2f, strips[Bottom].PointB.x, 1e-5f);
            Assert.AreEqual(-1f, strips[Bottom].PointA.y, 1e-5f);
            Assert.AreEqual(1f, strips[Right].PointB.y, 1e-5f);
        }

        // Each edge's centerline sits half its own thickness OUTSIDE the bounds, so the border
        // never paints over the object it marks.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Border_SitsOutsideTheObject()
        {
            const float thickness = 0.2f;
            var strips = Collect(One, One, thickness);

            var innerEdge = math.abs(strips[Bottom].PointA.y) - strips[Bottom].Thickness * 0.5f;
            Assert.AreEqual(0.5f, innerEdge, 1e-5f); // exactly touches the object's own half size
            Assert.Greater(math.abs(strips[Left].PointA.x), 0.5f);
        }

        // Each edge overruns the corner by the PERPENDICULAR edge's thickness, so the four strips
        // overlap instead of leaving square notches - and under a non-uniform scale those two
        // thicknesses differ, which is what a single shared value would get wrong.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Corners_CloseUnderNonUniformScale()
        {
            const float thickness = 0.1f;
            var scale = new float2(0.5f, 4f);
            var strips = Collect(One, scale, thickness);

            // the bottom strip's far end must reach past the right strip's own outer face
            var bottomReach = strips[Bottom].PointB.x;
            var rightOuterFace = strips[Right].PointA.x + strips[Right].Thickness * 0.5f;
            Assert.GreaterOrEqual(bottomReach, rightOuterFace - 1e-5f);

            var leftReach = strips[Left].PointA.y;
            var topOuterFace = strips[Top].PointA.y + strips[Top].Thickness * 0.5f;
            Assert.GreaterOrEqual(leftReach, topOuterFace - 1e-5f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ZeroScale_StaysFinite()
        {
            var strips = Collect(One, float2.zero);

            foreach (var strip in strips)
            {
                Assert.IsTrue(math.isfinite(strip.Thickness));
                Assert.IsTrue(math.isfinite(strip.StepLength));
                Assert.IsTrue(math.all(math.isfinite(strip.PointA)) && math.all(math.isfinite(strip.PointB)));
            }
        }

        // A mirrored object covers exactly as much screen as an unmirrored one.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void NegativeScale_MatchesItsPositiveTwin()
        {
            var mirrored = Collect(One, new float2(-2f, 3f));
            var plain = Collect(One, new float2(2f, 3f));

            for (var i = 0; i < mirrored.Count; i++)
                Assert.AreEqual(plain[i].Thickness, mirrored[i].Thickness, 1e-6f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ClampStep_OnlyEverGrowsTheStep()
        {
            Assert.AreEqual(0.5f, SelectionBorderMath.ClampStep(1f, 0.5f), 1e-6f); // 2 dashes, untouched
            Assert.AreEqual(1f, SelectionBorderMath.ClampStep(SelectionBorderMath.MaxDashesPerStrip, 0.01f), 1e-6f);
        }

        // Zooming in shrinks the world step, so without the cap a level-sized object would be cut
        // into dashes without bound - each one a real inframe object.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void HugeObjectZoomedIn_StaysUnderTheDashCap()
        {
            var strips = Collect(new float2(1000f, 1000f), One, 0.0016f, 0.008f); // 0.08/0.4 at min zoom

            foreach (var strip in strips)
            {
                var length = math.length(strip.PointB - strip.PointA);
                Assert.LessOrEqual(length / strip.StepLength, SelectionBorderMath.MaxDashesPerStrip + 1e-3f);
            }
        }
    }
}
