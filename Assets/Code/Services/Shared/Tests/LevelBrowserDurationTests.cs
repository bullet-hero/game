using BH.SDK.Rules;
using BH.Services.Shared.Levels;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    // The three coarse buckets this used to pin - short, medium, long - are gone: they were relative
    // to a library no two players have the same copy of, and a filter nobody can learn is worse than
    // no filter. What replaced them is the number itself, on the row.
    public class LevelBrowserDurationTests
    {
        // FLOORED, never rounded. A level of 119.9 seconds reads 1:59, because showing 2:00 for a
        // level that ends before it is wrong in the one direction a player notices.
        [TestCase(0.5f, "0:00")]
        [TestCase(1f, "0:01")]
        [TestCase(59.9f, "0:59")]
        [TestCase(60f, "1:00")]
        [TestCase(119.9f, "1:59")]
        [TestCase(222f, "3:42")]
        [TestCase(3599f, "59:59")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FormatDuration_ReadsAsAClock(float seconds, string expected)
        {
            Assert.AreEqual(expected, LevelBrowserView.FormatDuration(seconds));
        }

        // Hours appear only when there are any - a two-minute level must not read "0:02:00".
        [TestCase(3600f, "1:00:00")]
        [TestCase(3661f, "1:01:01")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FormatDuration_PastAnHour_GrowsAField(float seconds, string expected)
        {
            Assert.AreEqual(expected, LevelBrowserView.FormatDuration(seconds));
        }

        // A level whose metadata predates the duration field reads back as zero, and a row showing
        // "0:00" for it would be a claim rather than a blank.
        [TestCase(0f)]
        [TestCase(-10f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FormatDuration_Unknown_IsNothingAtAll(float seconds)
        {
            Assert.IsNull(LevelBrowserView.FormatDuration(seconds));
        }

        // A NUMBER TOO BIG TO BE A LENGTH IS UNKNOWN, NOT A CLOCK. Casting a float past int.MaxValue
        // lands on int.MinValue, and the card then read "-35791394:-08" - which is exactly what a
        // builtin level showed while its metadata blob was one member out of step. The bound is the
        // longest level the format can describe, so nothing authorable is ever refused.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FormatDuration_LongerThanTheFormatAllows_IsNothingAtAll()
        {
            const float longest = (float)FrameRules.MaxFrameDuration / FrameRules.MinFramerate;

            Assert.IsNotNull(LevelBrowserView.FormatDuration(longest));
            Assert.IsNull(LevelBrowserView.FormatDuration(longest * 2f));
            Assert.IsNull(LevelBrowserView.FormatDuration(1.46372485E+13f));
            Assert.IsNull(LevelBrowserView.FormatDuration(float.MaxValue));
        }
    }
}
