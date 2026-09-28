using BH.Specifics.Shared.Steam;
using NUnit.Framework;

namespace BH.Specifics.Shared.Tests
{
    // A Workshop item is a level or a collection by the marker file at its root, and nothing else says
    // which - the disk half of the scan sees only folders named by published file id.

    /// <summary> Telling a level item from a collection item. </summary>
    public class WorkshopItemClassifierTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Metadata_IsALevel()
            => Assert.That(WorkshopItemClassifier.Classify(new[] { "level.json", "metadata.json", "song.ogg" }),
                Is.EqualTo(WorkshopItemKind.Level));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Manifest_IsACollection()
            => Assert.That(WorkshopItemClassifier.Classify(new[] { "collection.blob", "cover.png" }),
                Is.EqualTo(WorkshopItemKind.Collection));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Both_IsALevel()
            => Assert.That(WorkshopItemClassifier.Classify(new[] { "collection.json", "metadata.json" }),
                Is.EqualTo(WorkshopItemKind.Level), "A stray manifest must not hide a level.");

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Neither_IsUnknown()
            => Assert.That(WorkshopItemClassifier.Classify(new[] { "readme.txt", "prefabs" }),
                Is.EqualTo(WorkshopItemKind.Unknown));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Case_IsIgnored()
            => Assert.That(WorkshopItemClassifier.Classify(new[] { "Collection.JSON" }),
                Is.EqualTo(WorkshopItemKind.Collection));
    }
}
