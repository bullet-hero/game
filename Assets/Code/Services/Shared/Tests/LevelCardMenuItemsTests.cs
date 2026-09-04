using System.Collections.Generic;
using BH.Services.Shared.Levels;
using BH.Services.Shared.UI;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    // The rows a level card offers, and which of them deletes files. It is testable at all because
    // LevelCardMenuItems is a static over plain values - UI Toolkit dispatches nothing outside a live
    // panel, so a builder living inside the browser view would be out of EditMode's reach entirely.
    [TestFixture]
    internal class LevelCardMenuItemsTests
    {
        private readonly List<ContextMenuItem> _items = new();

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Build_OffersOpenThenDelete()
        {
            LevelCardMenuItems.Build(_items, null, canDelete: true, Nothing, Nothing);

            Assert.AreEqual(2, _items.Count);
            Assert.AreEqual(LevelCardMenuItems.OpenKey, _items[0].Label);
            Assert.AreEqual(LevelCardMenuItems.DeleteKey, _items[1].Label);
        }

        // The row that deletes is the red one whether or not it can be pressed: the colour says what
        // the row WOULD do, so a greyed Delete still reads as the delete.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        [TestCase(true)]
        [TestCase(false)]
        public void Build_MarksOnlyDeleteAsDestructive(bool canDelete)
        {
            LevelCardMenuItems.Build(_items, null, canDelete, Nothing, Nothing);

            Assert.IsFalse(_items[0].Destructive);
            Assert.IsTrue(_items[1].Destructive);
        }

        // A level that may not be deleted keeps the row, greyed - the rule ContextMenuItem's own
        // header states. A menu that shrank to one row would read as the menu being broken.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Build_KeepsDeleteRowWhenItIsNotAllowed()
        {
            LevelCardMenuItems.Build(_items, null, canDelete: false, Nothing, Nothing);

            Assert.AreEqual(2, _items.Count);
            Assert.IsTrue(_items[0].Enabled);
            Assert.IsFalse(_items[1].Enabled);
        }

        // A disabled row must not carry the action either. ContextMenuView already skips wiring one,
        // but a row that both refuses and holds the delete is one refactor away from running it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Build_DropsTheDeleteActionWhenItIsNotAllowed()
        {
            LevelCardMenuItems.Build(_items, null, canDelete: false, Nothing, Nothing);
            Assert.IsNull(_items[1].Action);

            LevelCardMenuItems.Build(_items, null, canDelete: true, Nothing, Nothing);
            Assert.IsNotNull(_items[1].Action);
        }

        // The caller owns the list and the browser reuses one across every opening, so a second build
        // has to replace the first rather than append to it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Build_ClearsWhatAPreviousOpeningLeft()
        {
            LevelCardMenuItems.Build(_items, null, canDelete: true, Nothing, Nothing);
            LevelCardMenuItems.Build(_items, null, canDelete: true, Nothing, Nothing);

            Assert.AreEqual(2, _items.Count);
        }

        private static void Nothing() { }
    }
}
