using BH.Core.Services;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using NUnit.Framework;

namespace BH.Core.Tests
{
    /// <summary>
    /// TextRegistry, whose whole reason for a version stamp is letting the player's per-frame text
    /// slots skip a copy - so the cases that matter are the ones where a naive comparison would say
    /// "unchanged" about something that changed.
    /// </summary>
    public class TextRegistryTests
    {
        private static readonly ObjectId First = new(1);
        private static readonly ObjectId Second = new(2);

        // ==================== Basic storage ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Set_ThenGet_ReturnsTheText()
        {
            using var registry = new TextRegistry(new LocalizationService());
            registry.SetText(First, "hello");

            Assert.AreEqual("hello", registry.Get(First));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Get_UnknownObject_ReturnsEmptyRatherThanNull()
        {
            using var registry = new TextRegistry(new LocalizationService());

            Assert.AreEqual(string.Empty, registry.Get(First));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Set_Null_StoresEmptyRatherThanNull()
        {
            using var registry = new TextRegistry(new LocalizationService());
            // Cast needed, not decoration: SetText has an IString and a string overload, and a bare
            // null matches both.
            registry.SetText(First, (string)null);

            Assert.IsTrue(registry.TryGet(First, out var entry));
            Assert.AreEqual(string.Empty, entry.Text);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryGet_UnknownObject_ReturnsFalse()
        {
            using var registry = new TextRegistry(new LocalizationService());

            Assert.IsFalse(registry.TryGet(First, out _));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Remove_DropsOnlyThatObject()
        {
            using var registry = new TextRegistry(new LocalizationService());
            registry.SetText(First, "a");
            registry.SetText(Second, "b");

            registry.Remove(First);

            Assert.IsFalse(registry.Contains(First));
            Assert.AreEqual("b", registry.Get(Second));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Clear_EmptiesEverything()
        {
            using var registry = new TextRegistry(new LocalizationService());
            registry.SetText(First, "a");
            registry.SetText(Second, "b");

            registry.Clear();

            Assert.AreEqual(0, registry.Count);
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
            using var registry = new TextRegistry(new LocalizationService());
            registry.Set(First, "hello", "X");

            registry.SetMask(First, "#@");

            Assert.IsTrue(registry.TryGet(First, out var entry));
            Assert.AreEqual("hello", entry.Text);
            Assert.AreEqual("#@", entry.Mask);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void SetText_KeepsTheMask()
        {
            using var registry = new TextRegistry(new LocalizationService());
            registry.Set(First, "hello", "#@");

            registry.SetText(First, "goodbye");

            Assert.IsTrue(registry.TryGet(First, out var entry));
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
            using var registry = new TextRegistry(new LocalizationService());
            registry.Set(First, "hello", "X");
            registry.TryGet(First, out var before);

            registry.SetMask(First, "#");
            registry.TryGet(First, out var after);

            Assert.Greater(after.Version, before.Version);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SetMask_UnknownObject_CreatesAnEntryWithEmptyText()
        {
            using var registry = new TextRegistry(new LocalizationService());

            registry.SetMask(First, "#");

            Assert.IsTrue(registry.TryGet(First, out var entry));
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

            using var registry = new TextRegistry(localization);
            registry.Set(First, Localized("hello", "привет"), "X");
            Assert.AreEqual("hello", registry.Get(First));

            localization.SetLanguage("ru");
            registry.RefreshLanguage();

            Assert.AreEqual("привет", registry.Get(First));
        }

        // The bump is what makes the swap reach the screen at all: the player's text slots recopy
        // only when a version moved, so a re-resolve without one would change nothing visible.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void RefreshLanguage_RaisesTheVersion()
        {
            var localization = new LocalizationService();
            localization.SetLanguage("en");

            using var registry = new TextRegistry(localization);
            registry.Set(First, Localized("hello", "привет"), "X");
            registry.TryGet(First, out var before);

            localization.SetLanguage("ru");
            registry.RefreshLanguage();
            registry.TryGet(First, out var after);

            Assert.Greater(after.Version, before.Version);
        }

        // A non-localizable entry (the editor's avatar text, handed over already resolved) keeps its
        // text but is versioned anyway, so a consumer has one rule rather than two.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void RefreshLanguage_ResolvedEntry_KeepsItsTextButStillVersions()
        {
            var localization = new LocalizationService();
            using var registry = new TextRegistry(localization);

            registry.Set(First, "runtime", "X");
            registry.TryGet(First, out var before);

            localization.SetLanguage("ru");
            registry.RefreshLanguage();
            registry.TryGet(First, out var after);

            Assert.AreEqual("runtime", after.Text);
            Assert.Greater(after.Version, before.Version);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void RefreshLanguage_KeepsTheMask()
        {
            var localization = new LocalizationService();
            using var registry = new TextRegistry(localization);
            registry.Set(First, Localized("a", "б"), "#@");

            localization.SetLanguage("ru");
            registry.RefreshLanguage();

            Assert.IsTrue(registry.TryGet(First, out var entry));
            Assert.AreEqual("#@", entry.Mask);
        }

        // ==================== Versioning ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Set_Twice_RaisesTheVersion()
        {
            using var registry = new TextRegistry(new LocalizationService());

            registry.SetText(First, "a");
            registry.TryGet(First, out var before);

            registry.SetText(First, "b");
            registry.TryGet(First, out var after);

            Assert.Greater(after.Version, before.Version);
        }

        // The one a per-object "dirty" bool gets wrong: an author retyping the same word still has to
        // invalidate a cached copy, because nothing else proves the copy is of THIS write.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Set_SameTextAgain_StillRaisesTheVersion()
        {
            using var registry = new TextRegistry(new LocalizationService());

            registry.SetText(First, "same");
            registry.TryGet(First, out var before);

            registry.SetText(First, "same");
            registry.TryGet(First, out var after);

            Assert.Greater(after.Version, before.Version);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Set_DifferentObjects_GetDistinctVersions()
        {
            using var registry = new TextRegistry(new LocalizationService());

            registry.SetText(First, "a");
            registry.SetText(Second, "b");

            registry.TryGet(First, out var first);
            registry.TryGet(Second, out var second);

            Assert.AreNotEqual(first.Version, second.Version);
        }

        // Ids restart from 1 in every scope, so a level load reusing ObjectId 1 must not be able to
        // land on the version a previous level's ObjectId 1 was cached at - otherwise a stale slot
        // matches on both owner and version and keeps rendering the old string.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Clear_DoesNotRewindTheVersionCounter()
        {
            using var registry = new TextRegistry(new LocalizationService());

            registry.SetText(First, "previous level");
            registry.TryGet(First, out var before);

            registry.Clear();
            registry.SetText(First, "next level");
            registry.TryGet(First, out var after);

            Assert.Greater(after.Version, before.Version);
        }
    }
}
