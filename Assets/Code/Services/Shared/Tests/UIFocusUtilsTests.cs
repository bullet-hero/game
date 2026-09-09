using BH.Services.Shared.Utils;
using NUnit.Framework;
using UnityEngine.UIElements;

namespace BH.Services.Shared.Tests
{
    // WHAT IS TESTABLE HERE IS THE ANSWER WITH NO FOCUS AT ALL, and that is not the leftover case -
    // it is the ordinary one and the one the guards were written around. A VisualElement is not
    // focusable unless it asks to be, so clicking the editor's viewport focuses nothing whatsoever;
    // an element that has never been attached to a panel is in the same state, which is why every
    // one of these methods is written as `root?.panel?.focusController?` and answers rather than
    // throws.
    //
    // Each of the four then has a SAFE direction, and it is not the same direction for all of them:
    //
    //   IsEditingText / IsUsingSlider false = the global shortcut fires. Nobody is typing, so it
    //     must - a guard that answered true with no focus would disarm Delete and Space for good.
    //   IsFocusInside false = this container does not hold the keyboard, which is exactly true.
    //   IsFocusOutside false = focus is not somewhere ELSE, so the avatar keeps its input. This is
    //     the one that is NOT the negation of IsFocusInside, and the file's own comment says why:
    //     asked the other way round it would deny the avatar input for a whole session, until the
    //     author happened to click something focusable.
    //
    // So "both are false at once" is the decision, stated here so inverting one of them fails.
    //
    // What is NOT reachable in EditMode is a real focused element: focus is a runtime panel's
    // FocusController, and this project builds exactly one panel, inside RootScope, at run time.
    // The per-type walk those methods do (a composite field focuses one of its inner sub-fields, so
    // the answer has to come from walking up the parents) is therefore left to the screen.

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
