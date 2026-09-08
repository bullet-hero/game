using BH.Specifics.Shared.Steam;
using NUnit.Framework;

namespace BH.Specifics.Shared.Tests
{
    // What the two ways of looking at the workshop produce when they disagree - the one decision in
    // that whole feature that can be made without a Steam client, and therefore the one worth
    // pinning. Everything it feeds (`LevelSourceConfidence`, the badge on a card) follows from
    // whether a folder came back marked.

    /// <summary> Reconciling the subscribed list with what is on disk. </summary>
    public class SteamWorkshopMergeTests
    {
        private static readonly string[] None = { };

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Combine_AFolderInBoth_IsConfirmedOnce()
        {
            var merged = SteamWorkshopMerge.Combine(new[] { "D:/w/1" }, new[] { "D:/w/1" });

            Assert.That(merged, Has.Count.EqualTo(1), "The same folder is one level, not two.");
            Assert.That(merged[0].Unconfirmed, Is.False, "The query wins every tie.");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Combine_AFolderOnlyOnDisk_IsKeptAndMarked()
        {
            var merged = SteamWorkshopMerge.Combine(new[] { "D:/w/1" }, new[] { "D:/w/1", "D:/w/2" });

            Assert.That(merged, Has.Count.EqualTo(2));
            Assert.That(merged[0].Unconfirmed, Is.False);
            Assert.That(merged[1].Path, Is.EqualTo("D:/w/2"));
            Assert.That(merged[1].Unconfirmed, Is.True,
                "Kept, because it is playable - marked, because Steam did not name it.");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Combine_SubscribedComesFirst()
        {
            var merged = SteamWorkshopMerge.Combine(new[] { "D:/w/9" }, new[] { "D:/w/1" });

            Assert.That(merged[0].Path, Is.EqualTo("D:/w/9"),
                "Order is the browser's reading order - what the player owns, then the rest.");
        }

        [TestCase("D:/w/1", "D:\\w\\1", TestName = "Combine_SeparatorsDiffer_IsOneFolder")]
        [TestCase("D:/w/1", "D:/w/1/", TestName = "Combine_TrailingSlash_IsOneFolder")]
        [TestCase("D:/w/1", "d:/W/1", TestName = "Combine_CaseDiffers_IsOneFolder")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Combine_TheSameFolderSpeltDifferently_IsNotListedTwice(string queried, string onDisk)
        {
            var merged = SteamWorkshopMerge.Combine(new[] { queried }, new[] { onDisk });

            Assert.That(merged, Has.Count.EqualTo(1));
            Assert.That(merged[0].Unconfirmed, Is.False);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Combine_NothingOnEitherSide_IsEmpty()
        {
            Assert.That(SteamWorkshopMerge.Combine(None, None), Is.Empty);
            Assert.That(SteamWorkshopMerge.Combine(null, null), Is.Empty,
                "Either half may legitimately not have run.");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Combine_BlanksAndDuplicatesWithinOneList_AreDropped()
        {
            var merged = SteamWorkshopMerge.Combine(new[] { "D:/w/1", null, "  ", "D:/w/1" }, None);

            Assert.That(merged, Has.Count.EqualTo(1));
        }
    }
}
