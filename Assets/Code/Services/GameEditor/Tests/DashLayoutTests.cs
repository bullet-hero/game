using BH.Services.GameEditor.Models;
using NUnit.Framework;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Tests
{
    public class DashLayoutTests
    {
        private const float Step = 0.25f;
        private const float Tolerance = 1e-4f;

        private static DashLayout Horizontal(float length, float offset) =>
            new(float2.zero, new float2(length, 0f), Step, offset);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Count_IsIndependentOfOffset()
        {
            // The whole reason the marching overlay stopped churning LevelState every 1/speed
            // seconds: an offset-derived count crossed an integer boundary once per crawled cell,
            // for every line at once, and each crossing resized the line's dash segment.
            var baseline = Horizontal(1f, 0f).Count;

            for (var i = 0; i <= 16; i++)
            {
                var offset = i / 16f * Step;
                Assert.AreEqual(baseline, Horizontal(1f, offset).Count, $"offset {offset}");
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Count_CoversTheWholeLineAtEveryOffset()
        {
            // Count must be the worst case over all offsets, never merely the exact case for one -
            // otherwise the far end of the line goes undrawn at some phases of the crawl.
            for (var lengthStep = 1; lengthStep <= 40; lengthStep++)
            {
                var length = lengthStep * 0.1f;
                var count = Horizontal(length, 0f).Count;

                for (var i = 0; i < 16; i++)
                {
                    var offset = i / 16f * Step;
                    var layout = Horizontal(length, offset);

                    Assert.AreEqual(count, layout.Count, $"length {length}, offset {offset}");

                    var (_, lastEnd) = layout.GetSpan(layout.Count - 1);
                    Assert.AreEqual(length, lastEnd.x, Tolerance,
                        $"length {length}, offset {offset} - last dash must reach the line's end");
                }
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetSpan_NeverRunsPastTheLineEnd()
        {
            var layout = Horizontal(1f, 0.2f);

            for (var i = 0; i < layout.Count; i++)
            {
                var (a, b) = layout.GetSpan(i);

                Assert.GreaterOrEqual(a.x, -Tolerance, $"dash {i} start");
                Assert.LessOrEqual(a.x, 1f + Tolerance, $"dash {i} start");
                Assert.LessOrEqual(b.x, 1f + Tolerance, $"dash {i} end");
                Assert.GreaterOrEqual(b.x, a.x - Tolerance, $"dash {i} must not be reversed");
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetSpan_IsContiguous()
        {
            var layout = Horizontal(1f, 0.1f);

            for (var i = 1; i < layout.Count; i++)
            {
                var (_, previousEnd) = layout.GetSpan(i - 1);
                var (currentStart, _) = layout.GetSpan(i);

                Assert.AreEqual(previousEnd.x, currentStart.x, Tolerance, $"gap before dash {i}");
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetSpan_ExtraDashesCollapseToZeroLengthAtTheEnd()
        {
            // Holding Count at the offset-independent maximum means some offsets need one dash
            // fewer. The surplus has to be a degenerate (invisible) dash pinned at the line's end,
            // not a dash drawn past it.
            var layout = Horizontal(1f, 0f); // offset 0 is the case that needs the fewest dashes
            var (lastStart, lastEnd) = layout.GetSpan(layout.Count - 1);

            Assert.AreEqual(1f, lastStart.x, Tolerance);
            Assert.AreEqual(1f, lastEnd.x, Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ZeroLengthLine_StillProducesOneDash()
        {
            var layout = new DashLayout(float2.zero, float2.zero, Step, 0f);

            Assert.AreEqual(1, layout.Count);

            var (a, b) = layout.GetSpan(0);
            Assert.AreEqual(0f, a.x, Tolerance);
            Assert.AreEqual(0f, b.x, Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void VerticalLine_MatchesHorizontalOfTheSameLength()
        {
            var vertical = new DashLayout(float2.zero, new float2(0f, 1f), Step, 0.1f);
            Assert.AreEqual(Horizontal(1f, 0.1f).Count, vertical.Count);

            var (_, lastEnd) = vertical.GetSpan(vertical.Count - 1);
            Assert.AreEqual(1f, lastEnd.y, Tolerance);
            Assert.AreEqual(0f, lastEnd.x, Tolerance);
        }
    }
}
