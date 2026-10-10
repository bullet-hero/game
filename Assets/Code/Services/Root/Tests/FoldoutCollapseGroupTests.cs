using System.Collections.Generic;
using BH.Services.Root.Utils;
using NUnit.Framework;
using UnityEngine.UIElements;

namespace BH.Services.Root.Tests
{
    // One press writes every section and forgets every exception; elements sit on no panel, so no events.
    public class FoldoutCollapseGroupTests
    {
        private static FoldoutCollapseGroup Build(out List<Foldout> sections, out Button button, int count = 3)
        {
            sections = new List<Foldout>(count);
            for (var i = 0; i < count; i++) sections.Add(new Foldout { value = true });

            button = new Button();
            return new FoldoutCollapseGroup(button, sections);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void APageOpensShowingEverything()
        {
            var group = Build(out _, out _);

            Assert.IsTrue(group.DefaultExpanded);
            Assert.AreEqual(0, group.Exceptions.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TogglingFoldsEverySection()
        {
            var group = Build(out var sections, out _);

            group.Toggle();

            Assert.IsFalse(group.DefaultExpanded);
            foreach (var section in sections) Assert.IsFalse(section.value);
        }

        // Press it twice and you are back - the same property FullscreenToggleTests pins for F11.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TogglingTwicePutsThePageBack()
        {
            var group = Build(out var sections, out _);

            group.Toggle();
            group.Toggle();

            Assert.IsTrue(group.DefaultExpanded);
            foreach (var section in sections) Assert.IsTrue(section.value);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ASectionTheAuthorClosedIsRemembered()
        {
            var group = Build(out var sections, out _);

            group.NoteSectionChanged(sections[1], false);

            Assert.AreEqual(1, group.Exceptions.Count);
            Assert.IsFalse(group.IsExpanded(sections[1]));
            Assert.IsTrue(group.IsExpanded(sections[0]));
        }

        // An edit BACK to the default is not an exception, which is what keeps the set the size of
        // what actually disagrees rather than the size of everything ever touched.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ASectionPutBackStopsBeingAnException()
        {
            var group = Build(out var sections, out _);

            group.NoteSectionChanged(sections[0], false);
            group.NoteSectionChanged(sections[0], true);

            Assert.AreEqual(0, group.Exceptions.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void APressClearsWhatTheAuthorHadOpenedThemselves()
        {
            var group = Build(out var sections, out _);

            group.NoteSectionChanged(sections[0], false);
            group.NoteSectionChanged(sections[2], false);
            group.Toggle();

            Assert.AreEqual(0, group.Exceptions.Count);
            foreach (var section in sections) Assert.IsFalse(section.value);
            foreach (var section in sections) Assert.IsFalse(group.IsExpanded(section));
        }

        // A page that authors its advanced sections folded must open that way AND read that way: the
        // folded ones are exceptions to "everything open", so the first press folds the rest rather
        // than being read as a page that was already folded.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void SectionsAuthoredFolded_AreRecordedOnRegister()
        {
            var group = Build(out var sections, out _);
            sections[1].value = false;

            group.Register();

            Assert.IsTrue(group.DefaultExpanded);
            Assert.AreEqual(1, group.Exceptions.Count);
            Assert.IsFalse(group.IsExpanded(sections[1]));
            Assert.IsTrue(sections[0].value);

            group.Toggle();
            foreach (var section in sections) Assert.IsFalse(section.value);
        }

        // Both halves are optional for the reason BaseTimelineView's own Collapse All guards them:
        // a page may author no sections, and a group built for it must be inert rather than fatal.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void APageWithNothingToFoldRegistersAndDisposesQuietly()
        {
            var group = new FoldoutCollapseGroup(null, null);

            Assert.DoesNotThrow(() => group.Register());
            Assert.DoesNotThrow(() => group.Toggle());
            Assert.DoesNotThrow(() => group.Dispose());
        }
    }
}