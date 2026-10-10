using BH.Services.Shared.Progress;
using BH.Services.Shared.UI;
using NUnit.Framework;
using UnityEngine.UIElements;

namespace BH.Services.Shared.Tests
{
    // An idle wrapped button must be CHILDLESS (a TextElement measures its text only without children); no
    // panel means no layout, so childlessness is what is asserted. Docs/TESTING-LOCKS.md
    [TestFixture]
    public class BusyButtonViewTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Register_WhileIdle_LeavesButtonChildless()
        {
            using var gate = new BusyGateService();
            var button = new Button { text = "Save" };

            using var registration = new BusyButtonView(gate, button).Register();

            Assert.AreEqual(0, button.childCount,
                "An idle wrapped button carries an overlay, so it is sized from that instead of its text.");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Busy_ParentsTheSpinner_AndReleasingTakesItBack()
        {
            using var gate = new BusyGateService();
            var button = new Button { text = "Save" };

            using var registration = new BusyButtonView(gate, button).Register();

            gate.TryEnter(out var slot);
            Assert.AreEqual(1, button.childCount, "The spinner never reached the button it covers.");
            Assert.IsFalse(button.enabledSelf);

            slot.Dispose();
            Assert.AreEqual(0, button.childCount, "The spinner outlived the write.");
            Assert.IsTrue(button.enabledSelf);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Teardown_MidWrite_HandsBackAPlainButton()
        {
            using var gate = new BusyGateService();
            var button = new Button { text = "Save" };

            var registration = new BusyButtonView(gate, button).Register();
            gate.TryEnter(out _);

            registration.Dispose();

            Assert.AreEqual(0, button.childCount, "A screen torn down mid-write left its spinner behind.");
            Assert.IsTrue(button.enabledSelf, "A screen torn down mid-write left a dead button behind.");
            Assert.AreEqual(StyleKeyword.Null, button.style.minHeight.keyword,
                "The pinned box outlived the write that took it.");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Unavailable_StaysDisabled_ButKeepsItsBoxToItself()
        {
            using var gate = new BusyGateService();
            var button = new Button { text = "Export" };

            using var registration = new BusyButtonView(gate, button, () => false).Register();

            Assert.IsFalse(button.enabledSelf, "`available` no longer decides an idle button.");
            Assert.AreEqual(0, button.childCount,
                "A button that is merely unavailable is not a button being written through.");
        }
    }
}
