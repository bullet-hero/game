using System.Collections.Generic;
using BH.SDK.Agent;
using BH.SDK.Rules;
using BH.SDK.Transforms;
using BH.Services.GameEditor.Agent;
using NUnit.Framework;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Tests
{
    public class AgentVisionMathTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Fit_GivesTheLongestSideToTheLongerAxis_AndKeepsTheAspect()
        {
            var wide = SchematicView.Fit(-8f, -4.5f, 16f, 9f, 640);
            Assert.AreEqual(640, wide.PixelWidth);
            Assert.AreEqual(360, wide.PixelHeight);

            var tall = SchematicView.Fit(0f, 0f, 2f, 10f, 500);
            Assert.AreEqual(100, tall.PixelWidth);
            Assert.AreEqual(500, tall.PixelHeight);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToPixel_PutsTheTopLeftOfTheRegionAtTheOrigin_WithYDown()
        {
            var view = SchematicView.Fit(-8f, -4.5f, 16f, 9f, 640);

            Assert.AreEqual(new float2(0f, 0f), view.ToPixel(new float2(-8f, 4.5f)));
            Assert.AreEqual(new float2(320f, 180f), view.ToPixel(new float2(0f, 0f)));
            Assert.AreEqual(new float2(640f, 360f), view.ToPixel(new float2(8f, -4.5f)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void LongestSide_UsesTheRequest_ClampedToTheLimitAndTheFloor()
        {
            Assert.AreEqual(768, AgentVisionMath.LongestSide(null, 768));
            Assert.AreEqual(300, AgentVisionMath.LongestSide(300, 768));
            Assert.AreEqual(768, AgentVisionMath.LongestSide(4000, 768));
            Assert.AreEqual(AgentRules.MinImageSide, AgentVisionMath.LongestSide(2, 768));
            Assert.AreEqual(AgentRules.MinImageSide, AgentVisionMath.LongestSide(null, 1));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void BoundaryEdges_OfATwoTriangleQuad_AreItsFourSides_WithoutTheDiagonal()
        {
            var quad = new List<(float2, float2, float2)>
            {
                (new float2(-0.5f, -0.5f), new float2(0.5f, -0.5f), new float2(0.5f, 0.5f)),
                (new float2(-0.5f, -0.5f), new float2(0.5f, 0.5f), new float2(-0.5f, 0.5f)),
            };

            var edges = AgentVisionMath.BoundaryEdges(quad);

            Assert.AreEqual(4, edges.Count);
            foreach (var (a, b) in edges)
                Assert.IsFalse(math.all(math.abs(a - b) == new float2(1f, 1f)), "the diagonal is a seam");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SampleFrames_TakesEveryStep_AndWidensAStepThatWouldTakeTooMany()
        {
            var fine = AgentVisionMath.SampleFrames(1, 10, 3, 240, out var fineStep);
            Assert.AreEqual(3, fineStep);
            CollectionAssert.AreEqual(new[] { 1, 4, 7, 10 }, fine);

            var widened = AgentVisionMath.SampleFrames(1, 1000, 1, 240, out var step);
            Assert.AreEqual(5, step);
            Assert.LessOrEqual(widened.Count, 240);
            Assert.AreEqual(1, widened[0]);

            var single = AgentVisionMath.SampleFrames(50, 50, 1, 240, out _);
            CollectionAssert.AreEqual(new[] { 50 }, single);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToCameraGrid_MapsTheCameraRectOntoTheWholeGrid()
        {
            var camera = new RectTransform2D(new float2(10f, 0f), 0f, new float2(16f, 9f));

            var centre = AgentVisionMath.ToCameraGrid(camera, new float2(10f, 0f), 128, 72);
            var topLeft = AgentVisionMath.ToCameraGrid(camera, new float2(2f, 4.5f), 128, 72);

            Assert.AreEqual(64f, centre.x, 1e-4f);
            Assert.AreEqual(36f, centre.y, 1e-4f);
            Assert.AreEqual(0f, topLeft.x, 1e-4f);
            Assert.AreEqual(0f, topLeft.y, 1e-4f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToCameraGrid_FollowsARotatedCamera()
        {
            var camera = new RectTransform2D(float2.zero, math.PI / 2f, new float2(16f, 9f));

            // The camera's own right points up the world once it is turned a quarter.
            var right = AgentVisionMath.ToCameraGrid(camera, new float2(0f, 8f), 128, 72);

            Assert.AreEqual(128f, right.x, 1e-3f);
            Assert.AreEqual(36f, right.y, 1e-3f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Corners_AndBounds_OfARotatedRect_CoverItsTurnedExtent()
        {
            var rect = new RectTransform2D(float2.zero, math.PI / 4f, new float2(2f, 2f));
            System.Span<float2> corners = stackalloc float2[4];

            AgentVisionMath.Corners(rect, corners);
            AgentVisionMath.Bounds(corners, out var min, out var max);

            Assert.AreEqual(-math.SQRT2, min.x, 1e-4f);
            Assert.AreEqual(math.SQRT2, max.y, 1e-4f);
            Assert.IsTrue(AgentVisionMath.Overlaps(min, max, new float2(1.3f, -0.1f), new float2(5f, 0.1f)));
            Assert.IsFalse(AgentVisionMath.Overlaps(min, max, new float2(1.5f, -0.1f), new float2(5f, 0.1f)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FartherFirst_DrawsTheHigherAuthoredLayerLast()
        {
            var authored = new List<int> { 35, 30, 40, -5 };

            authored.Sort((a, b) => AgentVisionMath.FartherFirst(
                a * ValueRules.LayerCoefficient, b * ValueRules.LayerCoefficient));

            CollectionAssert.AreEqual(new[] { -5, 30, 35, 40 }, authored);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void MeanColor_AtHalfAlpha_AveragesTheCorners()
        {
            var corners = new float4x4(new float4(1f, 0f, 0f, 1f), new float4(1f, 0f, 0f, 1f),
                new float4(0f, 0f, 1f, 1f), new float4(0f, 0f, 1f, 1f));

            var pixel = AgentVisionMath.ToPixel(AgentVisionMath.MeanColor(corners), 0.5f);

            Assert.AreEqual(128, pixel.r);
            Assert.AreEqual(0, pixel.g);
            Assert.AreEqual(128, pixel.b);
            Assert.AreEqual(128, pixel.a);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AtlasLayout_FitsTheGridInsideTheLimit()
        {
            var capacity = AtlasLayout.Capacity(768, 64, 4, 11, out var cell, out var columns, out var rows);

            Assert.AreEqual(64, cell);
            Assert.AreEqual(columns * rows, capacity);
            Assert.LessOrEqual(columns * cell + (columns + 1) * 4, 768);
            Assert.LessOrEqual(rows * (cell + 11) + (rows + 1) * 4, 768);
            Assert.Greater(columns * cell + (columns + 2) * 4 + cell, 768, "one more column would not fit");

            AtlasLayout.Capacity(64, 64, 4, 11, out var small, out _, out _);
            Assert.Less(small, 64, "a cell shrinks when a whole one does not fit");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryPlaceLabel_MovesAClashingLabelDownARow_AndGivesUpWhenNoRowIsFree()
        {
            var placed = new List<int4>();
            var size = new int2(20, 7);

            Assert.IsTrue(AgentVisionMath.TryPlaceLabel(placed, new int2(10, 10), size, 100, 1, out var first));
            Assert.AreEqual(new int2(10, 10), first);

            Assert.IsTrue(AgentVisionMath.TryPlaceLabel(placed, new int2(15, 12), size, 100, 1, out var second));
            Assert.AreEqual(new int2(15, 20), second, "one row lower: the height plus a pixel");

            Assert.IsFalse(AgentVisionMath.TryPlaceLabel(placed, new int2(12, 11), size, 100, 1, out _));
            Assert.IsTrue(AgentVisionMath.TryPlaceLabel(placed, new int2(60, 10), size, 100, 1, out var apart));
            Assert.AreEqual(new int2(60, 10), apart);
            Assert.AreEqual(3, placed.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryPlaceLabel_NeverMovesALabelOffTheImage()
        {
            var placed = new List<int4> { new(0, 90, 30, 97) };

            Assert.IsFalse(AgentVisionMath.TryPlaceLabel(placed, new int2(5, 92), new int2(20, 7), 100, 3, out _));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Holds_TellsAQuadThatContainsAnotherFromOneThatOnlyOverlapsIt()
        {
            var quad = new[] { new float2(0, 0), new float2(4, 0), new float2(4, 4), new float2(0, 4) };
            var inside = new[] { new float2(1, 1), new float2(3, 1), new float2(3, 3), new float2(1, 3) };
            var across = new[] { new float2(3, 1), new float2(5, 1), new float2(5, 3), new float2(3, 3) };
            var edge = new[] { new float2(0, 0), new float2(4, 0), new float2(4, 4), new float2(0, 4) };

            Assert.IsTrue(AgentVisionMath.Holds(quad, inside));
            Assert.IsFalse(AgentVisionMath.Holds(quad, across));
            Assert.IsTrue(AgentVisionMath.Holds(quad, edge), "a cover of exactly the same rect holds it");
            System.Array.Reverse(quad);
            Assert.IsTrue(AgentVisionMath.Holds(quad, inside), "either winding");
        }
    }
}
