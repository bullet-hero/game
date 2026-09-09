using System;
using System.Collections.Generic;
using BH.Services.Shared.Keybindings;
using NUnit.Framework;
using UnityEngine.UIElements;

namespace BH.Services.Shared.Tests
{
    // WHICH SUBSCRIBER ANSWERS BACK, which is the whole of what the dispatch decides and the whole of
    // what went wrong: every subscriber used to get every press, so the credits modal drawn over the
    // level screen closed itself AND the screen under it in one press. ManagedMode.Window had been
    // hiding that from every screen-over-screen case, since a hidden view disposes its subscription -
    // only View-mode modals showed it.
    //
    // The device half is deliberately not covered, exactly as `KeybindingsDispatchTests` says of its
    // own: producing a real Back edge needs the Input System's test framework and would pin Unity's
    // behaviour rather than ours. `DispatchCancel` is internal so this fixture can drive it.
    [TestFixture]
    public class KeybindingsCancelTests
    {
        private KeybindingsService _service;

        [SetUp]
        public void SetUp()
            => _service = new KeybindingsService(new GameData(), ShortcutContext.Global, new VisualElement());

        [TearDown]
        public void TearDown()
        {
            _service?.Dispose();
            _service = null;
        }

        // The report this fixture exists for: a level screen and the modal it opened over itself.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void DispatchCancel_WithTwoWindows_ReachesTheTopmostOnly()
        {
            var fired = new List<string>();

            using var screen = _service.SubscribeCancelWindow(() => fired.Add("screen"));
            using var modal = _service.SubscribeCancelWindow(() => fired.Add("modal"));

            _service.DispatchCancel();

            CollectionAssert.AreEqual(new[] { "modal" }, fired);
        }

        // And the other half of the same gesture: closing the modal must hand Back back to the
        // screen, or a second press would do nothing at all.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void DispatchCancel_AfterTheTopmostUnsubscribes_ReachesTheOneBelow()
        {
            var fired = new List<string>();

            using var screen = _service.SubscribeCancelWindow(() => fired.Add("screen"));
            var modal = _service.SubscribeCancelWindow(() => fired.Add("modal"));

            _service.DispatchCancel();
            modal.Dispose();
            _service.DispatchCancel();

            CollectionAssert.AreEqual(new[] { "modal", "screen" }, fired);
        }

        // The sound of going back, the editor's escape hatch and multi-select all WATCH the press
        // rather than claiming it, and every one of them has to see it whatever is open.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void DispatchCancel_ReachesEveryObserver_EvenWithAWindowOpen()
        {
            var fired = new List<string>();

            using var first = _service.SubscribeCancel(() => fired.Add("first"));
            using var second = _service.SubscribeCancel(() => fired.Add("second"));
            using var window = _service.SubscribeCancelWindow(() => fired.Add("window"));

            _service.DispatchCancel();

            CollectionAssert.AreEqual(new[] { "first", "second", "window" }, fired);
        }

        // What `EditorEscapeService` asks before deciding the press was meant for it: the editor's
        // way out must not open while the thing the player meant to close is still up.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void HasCancelWindow_FollowsTheStack()
        {
            Assert.IsFalse(_service.HasCancelWindow);

            var window = _service.SubscribeCancelWindow(() => { });
            Assert.IsTrue(_service.HasCancelWindow);

            window.Dispose();
            Assert.IsFalse(_service.HasCancelWindow);
        }

        // A handler closing its own view disposes its subscription from inside the dispatch loop.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void DispatchCancel_HandlerUnsubscribingItself_DoesNotThrow()
        {
            // A one-cell array rather than a local, so the handler can reach the subscription the
            // very call that creates it returns.
            var subscription = new IDisposable[1];
            subscription[0] = _service.SubscribeCancelWindow(() => subscription[0].Dispose());

            Assert.DoesNotThrow(() => _service.DispatchCancel());
            Assert.IsFalse(_service.HasCancelWindow);
        }
    }
}
