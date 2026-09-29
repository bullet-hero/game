using System.Linq;
using BH.Specifics.Shared.Steam;
using NUnit.Framework;

namespace BH.Specifics.Shared.Tests
{
    // What a published item says about itself (tags for the web browser, key-values for the client) and
    // what is refused before Steam is asked anything.

    /// <summary> Workshop tags, key-value tags and the request limits. </summary>
    public class WorkshopPublishingTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ALevel_IsTaggedLevelAlone()
            => Assert.That(WorkshopTags.For(false, new[] { "textures" }), Is.EqualTo(new[] { "level" }));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ACollection_ListsItsFamilies_InListingOrder_AndDropsMediaAndUnknownOnes()
            => Assert.That(WorkshopTags.For(true, new[] { "audio", "prefabs", "sounds", "shapes", "textures" }),
                Is.EqualTo(new[] { "collection", "prefabs", "shapes" }));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ACollectionOfMediaAlone_IsRefused_AndOneWithAFamilyIsNot()
        {
            var mediaOnly = WorkshopTags.For(true, new[] { "textures", "fonts", "audio" });
            var withPrefabs = WorkshopTags.For(true, new[] { "textures", "prefabs" });

            Assert.That(WorkshopRequestValidator.Validate("id", "Title", null, null, 0, mediaOnly, 3),
                Is.EqualTo(new[] { WorkshopRequestProblem.MediaOnly }));
            Assert.That(WorkshopRequestValidator.Validate("id", "Title", null, null, 0, withPrefabs, 3), Is.Empty);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void KeyValues_CarryIdentityGenerationAndKind()
        {
            var values = WorkshopTags.KeyValues(true, "abc", 2);
            Assert.That(values.Select(pair => pair.Key + "=" + pair.Value),
                Is.EqualTo(new[] { "bhid=abc", "mg=2", "kind=collection" }));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AWellFormedRequest_HasNoProblems()
            => Assert.That(WorkshopRequestValidator.Validate("id", "Title", "Text", "cover.png", 1000,
                new[] { "level" }, 3), Is.Empty);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EveryLimit_IsReported()
        {
            var problems = WorkshopRequestValidator.Validate("", new string('t', 129), new string('d', 8001),
                "cover.gif", WorkshopRequestValidator.MaxPreviewBytes + 1, new[] { new string('x', 256) }, 0);

            Assert.That(problems, Is.EquivalentTo(new[]
            {
                WorkshopRequestProblem.MissingBhid, WorkshopRequestProblem.TitleTooLong,
                WorkshopRequestProblem.DescriptionTooLong, WorkshopRequestProblem.PreviewTooLarge,
                WorkshopRequestProblem.PreviewWrongFormat, WorkshopRequestProblem.TagTooLong,
                WorkshopRequestProblem.ContentEmpty,
            }));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void NoPreview_IsAllowed()
            => Assert.That(WorkshopRequestValidator.Validate("id", "Title", null, null, 0, null, 1), Is.Empty);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FitTitle_CutsToTheLimit()
            => Assert.That(WorkshopRequestValidator.FitTitle(new string('t', 200)).Length,
                Is.EqualTo(WorkshopRequestValidator.MaxTitleLength));
    }
}
