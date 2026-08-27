using BH.Shared.Rendering;
using NUnit.Framework;
using UnityEngine;

namespace BH.Shared.Tests
{
    public class LetterboxRectsTests
    {
        private const float Epsilon = 1e-4f;

        private static readonly Rect Screen1920X1080 = new(0f, 0f, 1920f, 1080f);

        private static Rect[] Buffer() => new Rect[LetterboxRects.MaxCount];

        private static float Area(Rect[] bars, int count)
        {
            var area = 0f;
            for (var i = 0; i < count; i++) area += bars[i].width * bars[i].height;
            return area;
        }

        // ==================== Nothing to paint ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Calculate_FrameCoversTarget_ReturnsNoBars()
        {
            Assert.AreEqual(0, LetterboxRects.Calculate(Screen1920X1080, Screen1920X1080, Buffer()));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Calculate_FrameLargerThanTarget_ReturnsNoBars()
        {
            var frame = new Rect(-100f, -100f, 2200f, 1400f);
            Assert.AreEqual(0, LetterboxRects.Calculate(Screen1920X1080, frame, Buffer()));
        }

        // A degenerate frame must NOT be read as "fill everything black": it is what an uninitialized
        // camera reports, and painting the whole target would hide a perfectly good full-screen frame.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Calculate_DegenerateFrame_ReturnsNoBars()
        {
            Assert.AreEqual(0, LetterboxRects.Calculate(Screen1920X1080, new Rect(0f, 0f, 0f, 0f), Buffer()));
            Assert.AreEqual(0, LetterboxRects.Calculate(Screen1920X1080, new Rect(0f, 0f, 1920f, 0f), Buffer()));
            Assert.AreEqual(0, LetterboxRects.Calculate(Screen1920X1080, new Rect(0f, 0f, 0f, 1080f), Buffer()));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Calculate_SubPixelBars_AreSkipped()
        {
            var frame = new Rect(0.25f, 0.25f, 1919.5f, 1079.5f);
            Assert.AreEqual(0, LetterboxRects.Calculate(Screen1920X1080, frame, Buffer()));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Calculate_BufferTooSmall_ReturnsNoBars()
        {
            var frame = new Rect(480f, 0f, 960f, 1080f);
            Assert.AreEqual(0, LetterboxRects.Calculate(Screen1920X1080, frame, new Rect[1]));
            Assert.AreEqual(0, LetterboxRects.Calculate(Screen1920X1080, frame, null));
        }

        // ==================== Pillarbox / letterbox ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Calculate_NarrowFrame_ReturnsLeftAndRightBars()
        {
            var bars = Buffer();
            var frame = new Rect(420f, 0f, 1080f, 1080f);

            var count = LetterboxRects.Calculate(Screen1920X1080, frame, bars);

            Assert.AreEqual(2, count);
            Assert.AreEqual(new Rect(0f, 0f, 420f, 1080f), bars[0]);
            Assert.AreEqual(new Rect(1500f, 0f, 420f, 1080f), bars[1]);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Calculate_ShortFrame_ReturnsBottomAndTopBars()
        {
            var bars = Buffer();
            var frame = new Rect(0f, 128f, 1920f, 824f);

            var count = LetterboxRects.Calculate(Screen1920X1080, frame, bars);

            Assert.AreEqual(2, count);
            Assert.AreEqual(new Rect(0f, 0f, 1920f, 128f), bars[0]);
            Assert.AreEqual(new Rect(0f, 952f, 1920f, 128f), bars[1]);
        }

        // Off-centre is not something CalculateCameraTargetRect produces today, and that is exactly why
        // it is tested: the two-rect shortcut this decomposition replaced would get it silently wrong.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Calculate_OffCentreFrame_ReturnsFourBars()
        {
            var bars = Buffer();
            var frame = new Rect(100f, 200f, 800f, 600f);

            var count = LetterboxRects.Calculate(Screen1920X1080, frame, bars);

            Assert.AreEqual(4, count);
            Assert.AreEqual(new Rect(0f, 0f, 100f, 1080f), bars[0]);
            Assert.AreEqual(new Rect(900f, 0f, 1020f, 1080f), bars[1]);
            Assert.AreEqual(new Rect(100f, 0f, 800f, 200f), bars[2]);
            Assert.AreEqual(new Rect(100f, 800f, 800f, 280f), bars[3]);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Calculate_FrameOverhangingTarget_ClipsToTarget()
        {
            var bars = Buffer();
            var frame = new Rect(-200f, 0f, 1000f, 1080f);

            var count = LetterboxRects.Calculate(Screen1920X1080, frame, bars);

            Assert.AreEqual(1, count);
            Assert.AreEqual(new Rect(800f, 0f, 1120f, 1080f), bars[0]);
        }

        // ==================== Invariants ====================

        // The bars plus the frame must tile the target exactly, and no two bars may overlap - the second
        // is what keeps a bar from being drawn over twice, the first is what makes "nothing is left
        // unpainted" true rather than approximately true.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Calculate_BarsTileTheTargetWithoutOverlap()
        {
            var bars = Buffer();
            var random = new System.Random(20260828);

            for (var i = 0; i < 256; i++)
            {
                var x = random.Next(0, 900);
                var y = random.Next(0, 500);
                var width = random.Next(20, 1920 - x);
                var height = random.Next(20, 1080 - y);
                var frame = new Rect(x, y, width, height);

                var count = LetterboxRects.Calculate(Screen1920X1080, frame, bars);

                Assert.AreEqual(Screen1920X1080.width * Screen1920X1080.height - width * height,
                    Area(bars, count), Epsilon, $"frame {frame}");

                for (var a = 0; a < count; a++)
                {
                    Assert.IsFalse(bars[a].Overlaps(frame), $"bar {bars[a]} overlaps frame {frame}");
                    for (var b = a + 1; b < count; b++)
                        Assert.IsFalse(bars[a].Overlaps(bars[b]), $"bars {bars[a]} and {bars[b]} overlap");
                }
            }
        }
    }
}
