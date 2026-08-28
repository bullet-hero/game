using BH.Services.Shared.Levels;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    // The duration filter's whole decision, as a pure function. What is worth pinning is not where
    // the two boundaries sit - those are a taste call and may move - but the ONE case that is not:
    // zero is UNKNOWN, never "instant". Every level authored before LevelMeta carried a duration
    // reads back as zero, so a bucket that folded them in with the short ones would let one click
    // hide every level nobody has re-saved.

    public class LevelBrowserDurationTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Zero_IsUnknownAndNotShort()
        {
            Assert.AreEqual(LevelBrowserView.DurationBucket.Unknown, LevelBrowserView.BucketOf(0f));
        }

        // A negative length is nonsense a hand-edited file can hold. It reads as unknown rather than
        // as an error, for the reason every other malformed input here does: a browser that refuses
        // to list a level is worse than one that lists it without a length.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ANegativeLength_ReadsAsUnknown()
        {
            Assert.AreEqual(LevelBrowserView.DurationBucket.Unknown, LevelBrowserView.BucketOf(-10f));
        }

        [TestCase(1f, LevelBrowserView.DurationBucket.Short)]
        [TestCase(119f, LevelBrowserView.DurationBucket.Short)]
        [TestCase(120f, LevelBrowserView.DurationBucket.Medium)]
        [TestCase(300f, LevelBrowserView.DurationBucket.Medium)]
        [TestCase(301f, LevelBrowserView.DurationBucket.Long)]
        [TestCase(3600f, LevelBrowserView.DurationBucket.Long)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void EveryPositiveLength_LandsInExactlyOneBucket(
            float seconds, LevelBrowserView.DurationBucket expected)
        {
            Assert.AreEqual(expected, LevelBrowserView.BucketOf(seconds));
        }

        // The boundaries are adjacent with no gap and no overlap - a length cannot fall between two
        // buckets, and cannot fall in both.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TheBucketsTileEveryPositiveLength()
        {
            for (var seconds = 0.5f; seconds < 1000f; seconds += 0.5f)
            {
                var bucket = LevelBrowserView.BucketOf(seconds);
                Assert.AreNotEqual(LevelBrowserView.DurationBucket.Unknown, bucket,
                    $"{seconds}s fell outside every bucket");
            }
        }
    }
}
