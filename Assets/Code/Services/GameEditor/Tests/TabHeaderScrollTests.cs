using BH.Services.GameEditor.Utils;
using NUnit.Framework;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Tests
{
    // Structure only, and deliberately so: the RESERVATION half needs a laid-out panel to have a
    // width to measure at all, which an EditMode test has no way to stand up. What is pinned here is
    // the half that can silently rot - the two UI Toolkit internals this reaches for by class name
    // (`unity-tab-view__header-container` and `TabView.contentViewport`), which a Unity upgrade can
    // rename with nothing failing to compile.

    public class TabHeaderScrollTests
    {
        private static TabView BuildTabView(int tabs)
        {
            var tabView = new TabView();
            for (var i = 0; i < tabs; i++)
                tabView.Add(new Tab($"Tab {i}"));
            return tabView;
        }

        private static VisualElement Header(TabView tabView) =>
            tabView.contentViewport.Q<VisualElement>(className: TabView.headerContainerClassName);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Construct_PutsTheHeaderStripInsideAHorizontalScrollView()
        {
            var tabView = BuildTabView(5);
            var header = Header(tabView);
            Assert.AreSame(tabView.contentViewport, header.hierarchy.parent,
                "precondition: the header sits directly in the viewport");

            using var _ = new TabHeaderScroll(tabView);

            var scroll = tabView.contentViewport.Q<ScrollView>(className: TabHeaderScroll.ScrollClass);
            Assert.IsNotNull(scroll);
            Assert.AreEqual(ScrollViewMode.Horizontal, scroll.mode);

            // `parent` is the LOGICAL one and skips a content container, so it answers "the
            // ScrollView" for an element either side of the move - `hierarchy.parent` is the only
            // one that can tell the two apart, and being in the SCROLLED container is the point.
            Assert.AreSame(scroll.contentContainer, header.hierarchy.parent);
        }

        // Every tab header is added to that one container by the TabView itself, so moving it has to
        // move the element rather than copy its children - a tab added later lands in whatever
        // TabView still holds.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ATabAddedAfterwards_StillLandsInTheScrolledStrip()
        {
            var tabView = BuildTabView(2);
            using var _ = new TabHeaderScroll(tabView);

            tabView.Add(new Tab("Late"));

            var header = Header(tabView);
            Assert.AreEqual(3, header.hierarchy.childCount);
            Assert.IsTrue(IsInsideScroll(header));
        }

        private static bool IsInsideScroll(VisualElement element)
        {
            for (var parent = element.hierarchy.parent; parent != null; parent = parent.hierarchy.parent)
                if (parent.ClassListContains(TabHeaderScroll.ScrollClass))
                    return true;
            return false;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Dispose_PutsTheHeaderStripBackWhereItWasFound()
        {
            var tabView = BuildTabView(3);
            var header = Header(tabView);

            var scroll = new TabHeaderScroll(tabView);
            scroll.Dispose();

            Assert.AreSame(tabView.contentViewport, header.hierarchy.parent);
            Assert.IsNull(tabView.contentViewport.Q<ScrollView>(className: TabHeaderScroll.ScrollClass));
        }

        // A TabView with no overlay named is the left and right panels' case - it takes the
        // scrolling and nothing else, and must not reserve a margin against an element that is not
        // there.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void WithNoOverlayNamed_ReservesNothing()
        {
            var tabView = BuildTabView(4);
            using var _ = new TabHeaderScroll(tabView);

            var scroll = tabView.contentViewport.Q<ScrollView>(className: TabHeaderScroll.ScrollClass);
            Assert.AreEqual(StyleKeyword.Null, scroll.style.marginRight.keyword);
        }
    }
}
