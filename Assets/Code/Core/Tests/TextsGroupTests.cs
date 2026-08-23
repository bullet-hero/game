using BH.Core.Models.Groups;
using BH.Core.Services;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using NUnit.Framework;

namespace BH.Core.Tests
{
    /// <summary>
    /// TextsGroup, whose whole reason for a version stamp is letting the player's per-frame text
    /// slots skip a copy - so the cases that matter are the ones where a naive comparison would say
    /// "unchanged" about something that changed, and the ones where a content hash must say
    /// "unchanged" about something that did not.
    /// </summary>
    public class TextsGroupTests
    {
        private const int Capacity = 8;

        private static readonly ObjectId First = new(1);
        private static readonly ObjectId Second = new(2);

        // ==================== Basic storage ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Set_ThenGet_ReturnsTheText()
        {
            using var texts = new TextsGroup(Capacity, new LocalizationService());
            texts.SetText(First, "hello");

            Assert.AreEqual("hello", texts.Get(First));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Get_UnknownObject_ReturnsEmptyRatherThanNull()
        {
            using var texts = new TextsGroup(Capacity, new LocalizationService());

            Assert.AreEqual(string.Empty, texts.Get(First));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Set_Null_StoresEmptyRatherThanNull()
        {
            using var texts = new TextsGroup(Capacity, new LocalizationService());
            // Cast needed, not decoration: SetText has an IString and a string overload, and a bare
            // null matches both.
            texts.SetText(First, (string)null);

            Assert.IsTrue(texts.TryGet(First, out var entry));
            Assert.AreEqual(string.Empty, entry.Text);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryGet_UnknownObject_ReturnsFalse()
        {
            using var texts = new TextsGroup(Capacity, new LocalizationService());

            Assert.IsFalse(texts.TryGet(First, out _));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Remove_DropsOnlyThatObject()
        {
            using var texts = new TextsGroup(Capacity, new LocalizationService());
            texts.SetText(First, "a");
            texts.SetText(Second, "b");

            texts.Remove(First);

            Assert.IsFalse(texts.Contains(First));
            Assert.AreEqual("b", texts.Get(Second));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Clear_EmptiesEverything()
        {
            using var texts = new TextsGroup(Capacity, new LocalizationService());
            texts.SetText(First, "a");
            texts.SetText(Second, "b");

            texts.Clear();

            Assert.AreEqual(0, texts.Count);
        }

        // ==================== Mask ====================

        // Text and mask share one entry and one version on purpose - a second store would mean a
        // second counter that could disagree about whether the player's slot is current. So each
        // setter has to leave the other field alone AND still invalidate the slot.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void SetMask_KeepsTheText()
        {
            using var texts = new TextsGroup(Capacity, new LocalizationService());
            texts.Set(First, "hello", "X");

            texts.SetMask(First, "#@");

            Assert.IsTrue(texts.TryGet(First, out var entry));
            Assert.AreEqual("hello", entry.Text);
            Assert.AreEqual("#@", entry.Mask);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void SetText_KeepsTheMask()
        {
            using var texts = new TextsGroup(Capacity, new LocalizationService());
            texts.Set(First, "hello", "#@");

            texts.SetText(First, "goodbye");

            Assert.IsTrue(texts.TryGet(First, out var entry));
            Assert.AreEqual("goodbye", entry.Text);
            Assert.AreEqual("#@", entry.Mask);
        }

        // Without this the player never recopies the slot and the old mask keeps drawing.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void SetMask_RaisesTheVersion()
        {
            using var texts = new TextsGroup(Capacity, new LocalizationService());
            texts.Set(First, "hello", "X");
            texts.TryGet(First, out var before);

            texts.SetMask(First, "#");
            texts.TryGet(First, out var after);

            Assert.AreNotEqual(before.Version, after.Version);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SetMask_UnknownObject_CreatesAnEntryWithEmptyText()
        {
            using var texts = new TextsGroup(Capacity, new LocalizationService());

            texts.SetMask(First, "#");

            Assert.IsTrue(texts.TryGet(First, out var entry));
            Assert.AreEqual(string.Empty, entry.Text);
            Assert.AreEqual("#", entry.Mask);
        }

        // ==================== Language ====================

        private static StringLocalized Localized(string en, string ru)
            => new(new StringLanguage("en", en), new StringLanguage("ru", ru));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void RefreshLanguage_ReResolvesALocalizedEntry()
        {
            var localization = new LocalizationService();
            localization.SetLanguage("en");

            using var texts = new TextsGroup(Capacity, localization);
            texts.Set(First, Localized("hello", "привет"), "X");
            Assert.AreEqual("hello", texts.Get(First));

            localization.SetLanguage("ru");
            texts.RefreshLanguage();

            Assert.AreEqual("привет", texts.Get(First));
        }

        // The bump is what makes the swap reach the screen at all: the player's text slots recopy
        // only when a version moved, so a re-resolve without one would change nothing visible.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void RefreshLanguage_MovesTheVersion()
        {
            var localization = new LocalizationService();
            localization.SetLanguage("en");

            using var texts = new TextsGroup(Capacity, localization);
            texts.Set(First, Localized("hello", "привет"), "X");
            texts.TryGet(First, out var before);

            localization.SetLanguage("ru");
            texts.RefreshLanguage();
            texts.TryGet(First, out var after);

            Assert.AreNotEqual(before.Version, after.Version);
        }

        // A non-localizable entry (the editor's avatar text, handed over already resolved) is skipped
        // entirely: no language can change it, so its content hash could not move even if it were
        // rewritten, and the consumer's cached copy of it is already the right string.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void RefreshLanguage_ResolvedEntry_KeepsItsTextAndVersion()
        {
            var localization = new LocalizationService();
            using var texts = new TextsGroup(Capacity, localization);

            texts.Set(First, "runtime", "X");
            texts.TryGet(First, out var before);

            localization.SetLanguage("ru");
            texts.RefreshLanguage();
            texts.TryGet(First, out var after);

            Assert.AreEqual("runtime", after.Text);
            Assert.AreEqual(before.Version, after.Version);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void RefreshLanguage_KeepsTheMask()
        {
            var localization = new LocalizationService();
            using var texts = new TextsGroup(Capacity, localization);
            texts.Set(First, Localized("a", "б"), "#@");

            localization.SetLanguage("ru");
            texts.RefreshLanguage();

            Assert.IsTrue(texts.TryGet(First, out var entry));
            Assert.AreEqual("#@", entry.Mask);
        }

        // ==================== Versioning ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Set_DifferentText_MovesTheVersion()
        {
            using var texts = new TextsGroup(Capacity, new LocalizationService());

            texts.SetText(First, "a");
            texts.TryGet(First, out var before);

            texts.SetText(First, "b");
            texts.TryGet(First, out var after);

            Assert.AreNotEqual(before.Version, after.Version);
        }

        // A version is the entry's CONTENT, so retyping the same word is deliberately not an edit -
        // the consumer's cached copy of it is already the right string, and skipping the recopy is
        // the whole point. A monotonic counter got this one wrong in the other direction.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Set_SameTextAgain_KeepsTheVersion()
        {
            using var texts = new TextsGroup(Capacity, new LocalizationService());

            texts.SetText(First, "same");
            texts.TryGet(First, out var before);

            texts.SetText(First, "same");
            texts.TryGet(First, out var after);

            Assert.AreEqual(before.Version, after.Version);
        }

        // Same text, same mask, different object - one hash, and that is correct: a slot cached
        // against either one already holds exactly what the other would have written.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Set_SameContentOnTwoObjects_SharesTheVersion()
        {
            using var texts = new TextsGroup(Capacity, new LocalizationService());

            texts.SetText(First, "shared");
            texts.SetText(Second, "shared");

            texts.TryGet(First, out var first);
            texts.TryGet(Second, out var second);

            Assert.AreEqual(first.Version, second.Version);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Set_DifferentText_GetsDistinctVersions()
        {
            using var texts = new TextsGroup(Capacity, new LocalizationService());

            texts.SetText(First, "a");
            texts.SetText(Second, "b");

            texts.TryGet(First, out var first);
            texts.TryGet(Second, out var second);

            Assert.AreNotEqual(first.Version, second.Version);
        }

        // Ids restart from 1 in every scope, so a level load reusing ObjectId 1 lands on a slot a
        // previous level may still have cached. A counter had to keep counting for that; a content
        // hash simply answers the right question - different text, different version.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Clear_ThenDifferentTextOnTheSameId_MovesTheVersion()
        {
            using var texts = new TextsGroup(Capacity, new LocalizationService());

            texts.SetText(First, "previous level");
            texts.TryGet(First, out var before);

            texts.Clear();
            texts.SetText(First, "next level");
            texts.TryGet(First, out var after);

            Assert.AreNotEqual(before.Version, after.Version);
        }

        // Zero is TextsProvider's "this slot has never been written" sentinel: it stamps it into a
        // slot whose object carries no entry, so a real entry hashing to zero would make that slot
        // look current and leave it holding the previous string forever.
        [TestCase("", "")]
        [TestCase("hello", "")]
        [TestCase("", "#")]
        [TestCase("hello", "###")]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetContentHash_IsNeverNullVersion(string text, string mask)
        {
            Assert.AreNotEqual(TextsGroup.NullVersion, TextsGroup.GetContentHash(text, mask));
        }

        // The group is a struct and IS copied by value - TextsProvider caches one every frame - so a
        // write through a copy has to be visible through the original. It is, because every piece of
        // its state is behind a reference.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Write_ThroughACopy_IsVisibleThroughTheOriginal()
        {
            using var texts = new TextsGroup(Capacity, new LocalizationService());

            var copy = texts;
            copy.SetText(First, "written through the copy");

            Assert.AreEqual("written through the copy", texts.Get(First));
        }
    }
}
