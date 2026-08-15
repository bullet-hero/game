using BH.Services.GameEditor.Utils;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    // The table is two rows long, and that is the point: the decision itself is trivial, but a
    // PointerDownEvent cannot be constructed in EditMode, so this is the only place any of the six
    // views sharing it can be pinned down at all.
    public class SelectionClickPolicyTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_NotAdditive_Replaces()
        {
            Assert.AreEqual(SelectionClickAction.Replace, SelectionClickPolicy.Resolve(additive: false));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_Additive_Toggles()
        {
            Assert.AreEqual(SelectionClickAction.Toggle, SelectionClickPolicy.Resolve(additive: true));
        }
    }
}
