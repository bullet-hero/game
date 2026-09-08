using BH.Services.GameEditor.Utils;
using NUnit.Framework;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Tests
{
    // What is pinned here is one ordering promise the create-level screen rests on: the host's own
    // external input leads the form, whatever the reflection builder put in the container first.
    // The rows themselves need a live panel to do anything, but their PLACEMENT does not - which is
    // the whole reason the slot is a type instead of an Insert call inside the view.
    public class ExternalInputSlotTests
    {
        private static VisualElement Generated(string name) => new() { name = name };

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Add_PutsTheRow_AboveEveryGeneratedRow()
        {
            var container = new VisualElement();
            container.Add(Generated("field-a"));
            container.Add(Generated("field-b"));

            var slot = new ExternalInputSlot(container);
            slot.Add(Generated("picker"));

            Assert.AreEqual("picker", container[0].name);
            Assert.AreEqual("field-a", container[1].name);
            Assert.AreEqual("field-b", container[2].name);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Add_KeepsTheOrderRowsWereAddedIn()
        {
            var container = new VisualElement();
            container.Add(Generated("field"));

            var slot = new ExternalInputSlot(container);
            slot.Add(Generated("picker"));
            slot.Add(Generated("status"));

            Assert.AreEqual("picker", container[0].name);
            Assert.AreEqual("status", container[1].name);
            Assert.AreEqual("field", container[2].name);
            Assert.AreEqual(2, slot.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Reset_StartsCountingAgain_AfterTheFormIsRebuilt()
        {
            var container = new VisualElement();
            var slot = new ExternalInputSlot(container);
            slot.Add(Generated("old-picker"));

            // What a rebuild does: the form builder clears the container it owns.
            container.Clear();
            slot.Reset();
            container.Add(Generated("field"));
            slot.Add(Generated("picker"));

            Assert.AreEqual(1, slot.Count);
            Assert.AreEqual("picker", container[0].name);
            Assert.AreEqual("field", container[1].name);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Add_IgnoresNull_AndDoesNotAdvanceTheSlot()
        {
            var container = new VisualElement();
            container.Add(Generated("field"));

            var slot = new ExternalInputSlot(container);
            slot.Add(null);
            slot.Add(Generated("picker"));

            Assert.AreEqual(1, slot.Count);
            Assert.AreEqual("picker", container[0].name);
        }
    }
}
