using BH.Services.GameEditor.Utils;
using BH.Services.Shared.Elements;
using NUnit.Framework;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Tests
{
    // THE RECURSION IS WHAT THESE PIN. AttachTo resolves a captioned block to its caption line, and
    // the row built around that caption holds the caption as its first child - so a builder that
    // called the resolving half back resolved the same caption again, wrapped it again, and recursed
    // until the stack ended. It surfaced as a StackOverflowException the moment the inspector opened,
    // which is every path into the editor, and no assertion in the project could have caught it: the
    // helper had no tests at all.
    //
    // Nothing here needs a live panel. The pair is added to a hierarchy and read back out of it, and
    // UI Toolkit builds elements perfectly well outside one - only events and layout need a panel.

    /// <summary> Where the `?` + reset pair lands, and that placing it terminates. </summary>
    public class InspectorRowActionsTests
    {
        private const string BlockClass = "inspector-fields";
        private const string CaptionClass = "text1";

        private static VisualElement CaptionedBlock(out Label caption, out VisualElement value)
        {
            var block = new VisualElement();
            block.AddToClassList(BlockClass);

            caption = new Label("Position");
            caption.AddToClassList(CaptionClass);
            block.Add(caption);

            value = new VisualElement();
            block.Add(value);

            return block;
        }

        private static HintTooltipButton HintOf(VisualElement element)
        {
            for (var i = 0; i < element.hierarchy.childCount; i++)
                if (element.hierarchy[i] is HintTooltipButton hint)
                    return hint;

            return null;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AttachTo_ACaptionedBlock_PutsThePairOnTheCaptionLine()
        {
            var block = CaptionedBlock(out var caption, out var value);

            var hint = InspectorRowActions.AttachTo(block, "hint_position", null, null);

            Assert.IsNotNull(hint);

            var captionRow = block.hierarchy[0];
            Assert.AreSame(caption, captionRow.hierarchy[0], "the caption keeps its own line");
            Assert.AreSame(hint, HintOf(captionRow), "the pair sits on that line, not under the value");
            Assert.AreSame(value, block.hierarchy[1], "the value view stays where it was");
        }

        // A row that is genuinely a row has no caption to find, so the pair is appended to it - the
        // shape every inspector that builds its own rows depends on.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AttachTo_APlainRow_AppendsThePairToIt()
        {
            var row = new VisualElement();
            row.Add(new VisualElement());

            var hint = InspectorRowActions.AttachTo(row, "hint_plain", null, null);

            Assert.AreSame(hint, HintOf(row));
        }

        // The caption row is built out of the caption itself, so resolving it a second time is what
        // recursed. One pair, one level of nesting: a second `?` inside the row this call built
        // would mean the resolve ran again.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AttachTo_ACaptionedBlock_DoesNotWrapItsOwnCaptionAgain()
        {
            var block = CaptionedBlock(out var caption, out _);

            InspectorRowActions.AttachTo(block, "hint_position", null, null);

            var captionRow = block.hierarchy[0];
            Assert.AreSame(captionRow, caption.hierarchy.parent, "the caption is one row deep, not two");
            Assert.IsNull(HintOf(caption), "the caption carries no pair of its own");
        }

        // The authored-field path reaches the same place from the other end: the control is already
        // placed, WrapField walks up to its block, and a captioned block goes to its caption line.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void WrapField_ACaptionedBlock_PutsThePairOnTheCaptionLine()
        {
            var panel = new VisualElement();
            var block = CaptionedBlock(out var caption, out var value);
            panel.Add(block);

            var row = InspectorRowActions.WrapField(value, "hint_position", null, null);

            Assert.IsNotNull(row);
            Assert.AreSame(caption, row.hierarchy[0]);
            Assert.IsNotNull(HintOf(row));
            Assert.AreSame(block, row.hierarchy.parent, "the caption line stays inside the block");
        }
    }
}
