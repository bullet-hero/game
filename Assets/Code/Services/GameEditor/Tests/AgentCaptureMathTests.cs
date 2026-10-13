using System.Collections.Generic;
using BH.SDK.Agent;
using BH.SDK.Agent.Imaging;
using BH.SDK.Models.Resources;
using BH.Services.GameEditor.Agent;
using NUnit.Framework;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Tests
{
    public class AgentCaptureMathTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ImageSize_KeepsTheAspect_OnTheLongestSide()
        {
            AgentCaptureMath.ImageSize(768, 16f / 9f, out var width, out var height);
            Assert.AreEqual((768, 432), (width, height));

            AgentCaptureMath.ImageSize(768, 9f / 16f, out width, out height);
            Assert.AreEqual((432, 768), (width, height));

            AgentCaptureMath.ImageSize(100, float.NaN, out width, out height);
            Assert.AreEqual((100, 56), (width, height), "a broken aspect falls back to 16:9");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SpreadFrames_IncludesBothEnds_AndDropsRepeats()
        {
            CollectionAssert.AreEqual(new[] { 1, 21, 41, 61, 81, 101 }, AgentCaptureMath.SpreadFrames(1, 101, 6));
            CollectionAssert.AreEqual(new[] { 10, 11, 12 }, AgentCaptureMath.SpreadFrames(10, 12, 6));
            CollectionAssert.AreEqual(new[] { 7 }, AgentCaptureMath.SpreadFrames(7, 7, 4));
            CollectionAssert.AreEqual(new[] { 5 }, AgentCaptureMath.SpreadFrames(5, 90, 1));
        }

        [TestCase(1)]
        [TestCase(6)]
        [TestCase(AgentRules.MaxFilmstripFrames)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void SheetCell_KeepsTheComposedSheetInsideTheLimit(int count)
        {
            const int side = 768;
            AgentCaptureMath.SheetCell(count, side, 16f / 9f, out var columns, out var width, out var height);

            var images = new List<Raster>();
            for (var i = 0; i < count; i++) images.Add(new Raster(width, height));
            var sheet = ContactSheet.Compose(images, null, columns, new Pixel(0, 0, 0, 255),
                new Pixel(255, 255, 255, 255));

            Assert.LessOrEqual(sheet.Width, side);
            Assert.LessOrEqual(sheet.Height, side);
            Assert.Greater(width, height, "cells keep the camera's landscape aspect");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FlipRows_PutsTheBottomRowOnTop_AndCanForceOpaque()
        {
            // 1x2: bottom row red with alpha 0, top row green.
            var bottomUp = new byte[] { 255, 0, 0, 0, 0, 255, 0, 255 };

            CollectionAssert.AreEqual(new byte[] { 0, 255, 0, 255, 255, 0, 0, 0 },
                AgentCaptureMath.FlipRows(bottomUp, 1, 2));
            CollectionAssert.AreEqual(new byte[] { 0, 255, 0, 255, 255, 0, 0, 255 },
                AgentCaptureMath.FlipRows(bottomUp, 1, 2, opaque: true));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Compare_ScoresOnlyThePixelsTheQuadCovers_AndTintsTheOnesThatDiffer()
        {
            var capture = new Raster(4, 2);
            capture.Clear(new Pixel(10, 20, 30, 255));
            var reference = new Raster(2, 2);
            reference.Clear(new Pixel(10, 20, 30, 255));
            reference.SetPixel(1, 0, new Pixel(255, 255, 255, 255));

            // The capture frames x 0..4, y 0..2; the quad is its right half, x 2..4.
            var corners = new[] { new float2(2, 0), new float2(4, 0), new float2(4, 2), new float2(2, 2) };
            var c = AgentCaptureMath.Compare(capture, new float4(0, 0, 4, 2), corners, reference);

            Assert.AreEqual(4, c.Pixels, "the left half lies outside the quad");
            Assert.AreEqual(0.25f, c.Over, 1e-5f, "one of the four differs: the reference's top-right pixel");
            Assert.AreEqual(new Pixel(10, 20, 30, 255), capture.GetPixel(0, 0), "outside the quad nothing is tinted");
            Assert.AreNotEqual(new Pixel(10, 20, 30, 255), capture.GetPixel(3, 0), "the differing pixel is tinted");
            Assert.AreEqual(new Pixel(10, 20, 30, 255), capture.GetPixel(2, 1), "an equal pixel is left alone");
        }
    }
}
