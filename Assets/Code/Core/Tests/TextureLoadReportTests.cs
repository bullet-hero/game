using BH.Core.Utils;
using NUnit.Framework;
using UnityEngine;

namespace BH.Core.Tests
{
    // The report is what makes three silent failures visible - an image that quietly loaded at half
    // its authored size, one whose compression was unavailable, and one whose transparency was
    // thrown away on an author's claim that was wrong. All three look exactly like a level that
    // loaded normally, so what is pinned here is that each of them SHOWS.
    //
    // It is testable at all because it takes no Texture2D and no Profiler: the facts arrive as
    // numbers and the memory figure is a formula. That was a design decision, not a convenience -
    // the platform's own answer varies by driver and cannot be asserted against.
    public class TextureLoadReportTests
    {
        private static readonly TextureReportLabels Labels = TextureReportLabels.Default;

        private static ImageHeader Png(int width, int height, bool alpha)
            => new(ImageFileFormat.Png, width, height, alpha);

        private static TextureLoadFacts Loaded(in ImageHeader header, int width, int height,
            TextureFormat format, int mips = 1)
            => new(header, true, width, height, format, mips, FilterMode.Bilinear,
                TextureWrapMode.Clamp, TextureWrapMode.Clamp);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Describe_StatesBothTheSourceAndTheResult()
        {
            var line = TextureLoadReport.Describe(
                Loaded(Png(2048, 2048, false), 1024, 1024, TextureFormat.RGB24), Labels);

            StringAssert.Contains("2048x2048", line);
            StringAssert.Contains("1024x1024", line);
            StringAssert.Contains("RGB24", line);
        }

        // An unreadable container is the ordinary case for anything but a PNG or a JPEG, and the
        // report still has to describe what is in memory - only the left-hand side is unknown.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Describe_WithNoReadableHeader_StillDescribesTheTexture()
        {
            var line = TextureLoadReport.Describe(
                Loaded(default, 512, 512, TextureFormat.RGBA32), Labels);

            StringAssert.Contains(Labels.UnknownSource, line);
            StringAssert.Contains("512x512", line);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Describe_NotLoaded_SaysSoAndNothingElse()
        {
            var line = TextureLoadReport.Describe(
                TextureLoadFacts.Unloaded(Png(512, 512, true)), Labels);

            Assert.AreEqual(Labels.NotLoaded, line);
        }

        // The one line that makes a wrong TextureAlpha.Opaque claim diagnosable rather than
        // mysterious: the file could have been transparent and what is in memory cannot be.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Describe_SaysAlphaDropped_OnlyWhenItActuallyWas()
        {
            var dropped = Loaded(Png(64, 64, true), 64, 64, TextureFormat.RGB24);
            var kept = Loaded(Png(64, 64, true), 64, 64, TextureFormat.RGBA32);
            var neverHadAny = Loaded(Png(64, 64, false), 64, 64, TextureFormat.RGB24);

            StringAssert.Contains(Labels.AlphaDropped, TextureLoadReport.Describe(dropped, Labels));
            StringAssert.DoesNotContain(Labels.AlphaDropped, TextureLoadReport.Describe(kept, Labels));
            StringAssert.DoesNotContain(Labels.AlphaDropped,
                TextureLoadReport.Describe(neverHadAny, Labels));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void EstimateMemory_Uncompressed_IsFourBytesAPixel()
        {
            Assert.AreEqual(256L * 256L * 4L,
                TextureLoadReport.EstimateMemory(256, 256, TextureFormat.RGBA32, 1));
            Assert.AreEqual(256L * 256L * 3L,
                TextureLoadReport.EstimateMemory(256, 256, TextureFormat.RGB24, 1));
        }

        // DXT1 is 8 bytes per 4x4 block, i.e. an eighth of RGBA32 - which is the whole reason
        // compression is offered.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EstimateMemory_BlockFormat_CountsWholeBlocks()
        {
            Assert.AreEqual(64L * 64L * 4L / 8L,
                TextureLoadReport.EstimateMemory(64, 64, TextureFormat.DXT1, 1));

            // A side that is not a multiple of four still costs the block it partly fills.
            Assert.AreEqual(8L, TextureLoadReport.EstimateMemory(1, 1, TextureFormat.DXT1, 1));
        }

        // A full chain adds a third in the limit, and the tail is summed rather than approximated -
        // every level costs at least one pixel, so a long chain is slightly more than the closed form
        // rather than slightly less.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EstimateMemory_WithAFullChain_AddsAboutAThird()
        {
            var flat = TextureLoadReport.EstimateMemory(256, 256, TextureFormat.RGBA32, 1);
            var chained = TextureLoadReport.EstimateMemory(256, 256, TextureFormat.RGBA32, 9);

            Assert.Greater(chained, flat);
            Assert.Less(chained, flat * 3L / 2L);
            Assert.Greater(chained, flat * 5L / 4L);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void EstimateMemory_DegenerateSize_IsZeroRatherThanNegative()
        {
            Assert.AreEqual(0L, TextureLoadReport.EstimateMemory(0, 128, TextureFormat.RGBA32, 1));
            Assert.AreEqual(0L, TextureLoadReport.EstimateMemory(-8, -8, TextureFormat.RGBA32, 4));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FormatMemory_PicksTheUnitAnAuthorReads()
        {
            StringAssert.Contains("B", TextureLoadReport.FormatMemory(512));
            StringAssert.Contains("KB", TextureLoadReport.FormatMemory(4L * 1024L));
            StringAssert.Contains("MB", TextureLoadReport.FormatMemory(4L * 1024L * 1024L));
        }
    }
}
