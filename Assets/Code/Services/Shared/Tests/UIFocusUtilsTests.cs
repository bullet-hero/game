using BH.Services.Shared.Utils;
using NUnit.Framework;
using UnityEngine.UIElements;

namespace BH.Services.Shared.Tests
{
    // No focus at all, the ordinary case: every guard answers the SAFE way, and IsFocusOutside is not the
    // negation of IsFocusInside. A real focused element needs the runtime panel. Docs/TESTING-LOCKS.md

    /// <summary> UIFocusUtils with nothing focused: every guard answers the safe way instead of
    /// throwing, and the two container questions are deliberately not complements. </summary>
    public class UIFocusUtilsTests
    {
        private static VisualElement Tree()
        {
            var root = new VisualElement();
            var panel = new VisualElement();
            var field = new TextField();

            root.Add(panel);
            panel.Add(field);
            return root;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void WithNothingFocused_TheTypingGuardsLetShortcutsThrough()
        {
            var root = Tree();

            Assert.IsFalse(UIFocusUtils.IsEditingText(root), "Delete and Space would be disarmed");
            Assert.IsFalse(UIFocusUtils.IsUsingSlider(root));
        }

        // The asymmetry, stated as one test because it is one decision.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void WithNothingFocused_FocusIsNeitherInsideNorOutside()
        {
            var container = Tree();

            Assert.IsFalse(UIFocusUtils.IsFocusInside(container));
            Assert.IsFalse(UIFocusUtils.IsFocusOutside(container),
                "nothing is focused, so the avatar must keep its input");
        }

        // An unattached element is what every one of these is handed before the first layout pass,
        // and a screen builds its guards in its own constructor.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void AnElementWithNoPanel_AnswersRatherThanThrowing()
        {
            var loose = new VisualElement();

            Assert.IsNull(loose.panel, "the fixture element unexpectedly has a panel");
            Assert.IsFalse(UIFocusUtils.IsEditingText(loose));
            Assert.IsFalse(UIFocusUtils.IsUsingSlider(loose));
            Assert.IsFalse(UIFocusUtils.IsFocusInside(loose));
            Assert.IsFalse(UIFocusUtils.IsFocusOutside(loose));
        }

        // Null is reachable the same way - a view resolves its root by name and gets nothing back
        // while its own subtree has not been cloned in yet.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ANullElement_AnswersRatherThanThrowing()
        {
            Assert.IsFalse(UIFocusUtils.IsEditingText(null));
            Assert.IsFalse(UIFocusUtils.IsUsingSlider(null));
            Assert.IsFalse(UIFocusUtils.IsFocusInside(null));
            Assert.IsFalse(UIFocusUtils.IsFocusOutside(null));
        }

        // The guard is registered on a detached root at construction time, long before the panel
        // exists - so registering it may not depend on one.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void DisableFocusNavigation_RegistersOnADetachedRoot()
        {
            var root = new VisualElement();

            Assert.DoesNotThrow(() => UIFocusUtils.DisableFocusNavigation(root));
        }
    }
}
