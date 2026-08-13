using BH.Services.GameEditor.Utils;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    // The right panel's five inspector tabs are empty independently, so every combination of
    // "available" is reachable by ordinary editing - including all of them at once, which is what
    // the -1 case answers for.
    public class PanelTabMathTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveSelection_SelectedStillAvailable_StaysPut()
        {
            var available = new[] { true, false, true, false, true };
            Assert.AreEqual(2, PanelTabMath.ResolveSelection(available, 2));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveSelection_SelectedWentAway_MovesToFirstAvailable()
        {
            var available = new[] { false, false, true, true, false };
            Assert.AreEqual(2, PanelTabMath.ResolveSelection(available, 0));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveSelection_NothingAvailable_ReturnsNone()
        {
            var available = new[] { false, false, false, false, false };
            Assert.AreEqual(-1, PanelTabMath.ResolveSelection(available, 3));
        }

        // The TabView reports -1 while it has no selection at all, and an index can outlive a tab
        // set that shrank - neither may throw, both mean "pick something".
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveSelection_SelectionOutOfRange_FallsBackToFirstAvailable()
        {
            var available = new[] { false, true, true };

            Assert.AreEqual(1, PanelTabMath.ResolveSelection(available, -1));
            Assert.AreEqual(1, PanelTabMath.ResolveSelection(available, 7));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveSelection_Empty_ReturnsNone()
        {
            Assert.AreEqual(-1, PanelTabMath.ResolveSelection(new bool[0], 0));
        }
    }
}
