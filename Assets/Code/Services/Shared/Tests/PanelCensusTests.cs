using System.Collections.Generic;
using BH.Services.Shared.Profiling;
using NUnit.Framework;
using SimpleUITK;
using UnityEngine.UIElements;

namespace BH.Services.Shared.Tests
{
    // WHAT THESE PIN IS THE NUMBER THAT EXPLAINS `UpdatePanels`. UI Toolkit walks every element in
    // the panel once a frame, hidden subtrees included, and it does so inside the engine - no marker
    // this project can place wraps it. The size of the tree is the only thing that attributes that
    // cost, so the counting has to be right or the diagnosis is worthless.
    //
    // The case that matters most is the hidden one: measured by hand, the editor screen held 18 318
    // elements with 18 211 of them inside closed windows, and detaching those was worth 4.6 ms of
    // main thread.
    [TestFixture]
    public class PanelCensusTests
    {
        private sealed class ProbeView : View
        {
            public ProbeView(VisualElement root) : base(root, ManagedMode.Window)
            {
            }
        }

        private sealed class DetachingProbeView : View
        {
            public DetachingProbeView(VisualElement root) : base(root, ManagedMode.Window)
            {
            }

            protected override bool DetachWhenHidden => true;
        }

        private static VisualElement Tree(int children)
        {
            var root = new VisualElement();
            for (var i = 0; i < children; i++) root.Add(new VisualElement());
            return root;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Count_CountsTheElementItselfAndEveryDescendant()
        {
            var root = Tree(3);
            root.hierarchy[0].Add(new VisualElement());

            PanelCensus.Count(root, out var total, out var hidden);

            Assert.AreEqual(5, total, "the root, three children and one grandchild");
            Assert.AreEqual(0, hidden);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Count_OfNull_IsZero()
        {
            PanelCensus.Count(null, out var total, out var hidden);

            Assert.AreEqual(0, total);
            Assert.AreEqual(0, hidden);
        }

        // The whole point: a hidden subtree is still IN the panel and still walked, so it counts
        // toward the total - and is reported separately, because that half is what can be removed.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Count_AHiddenSubtree_CountsInBothTotalAndHidden()
        {
            var root = new VisualElement();
            var shown = new VisualElement();
            var closed = Tree(4); // itself plus four
            closed.style.display = DisplayStyle.None;

            root.Add(shown);
            root.Add(closed);

            PanelCensus.Count(root, out var total, out var hidden);

            Assert.AreEqual(7, total, "root + shown + closed + four under it");
            Assert.AreEqual(5, hidden, "the closed element and everything under it");
        }

        // A child of a hidden element is hidden whatever its own display says - the parent decides,
        // and the walk reaches it either way. Getting this wrong under-reports what can be saved.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Count_AVisibleChildOfAHiddenParent_IsStillHidden()
        {
            var root = new VisualElement();
            var closed = new VisualElement();
            closed.style.display = DisplayStyle.None;

            var child = new VisualElement();
            child.style.display = DisplayStyle.Flex;
            closed.Add(child);
            root.Add(closed);

            PanelCensus.Count(root, out var total, out var hidden);

            Assert.AreEqual(3, total);
            Assert.AreEqual(2, hidden, "the child inherits its parent's hidden-ness");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Collect_ReportsOneEntryPerView()
        {
            var first = new ProbeView(Tree(2));
            var second = new ProbeView(Tree(5));
            var buffer = new List<ViewCensusEntry>();

            PanelCensus.Collect(new View[] { first, second }, buffer);

            Assert.AreEqual(2, buffer.Count);
            Assert.AreEqual(3, buffer[0].Elements);
            Assert.AreEqual(6, buffer[1].Elements);
        }

        // A detached view is the one case where the count is real but the cost is not: its subtree
        // is out of the panel, so the walk never reaches it. The flag is what tells those apart.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Collect_MarksADetachedView()
        {
            var host = new VisualElement();
            var element = Tree(3);
            host.Add(element);

            var view = new DetachingProbeView(element);
            view.Initialize();
            view.Hide();

            var buffer = new List<ViewCensusEntry>();
            PanelCensus.Collect(new View[] { view }, buffer);

            Assert.AreEqual(1, buffer.Count);
            Assert.IsTrue(buffer[0].Detached, "the view is out of the panel and must say so");
            Assert.AreEqual(4, buffer[0].Elements, "its subtree still exists, it is just not walked");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Collect_ClearsTheBufferFirst()
        {
            var buffer = new List<ViewCensusEntry> { new("stale", 1, 0, false) };

            PanelCensus.Collect(new View[] { new ProbeView(Tree(1)) }, buffer);

            Assert.AreEqual(1, buffer.Count);
            Assert.AreNotEqual("stale", buffer[0].ViewName);
        }
    }
}
