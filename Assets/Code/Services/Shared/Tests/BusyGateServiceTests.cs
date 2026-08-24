using System.Collections.Generic;
using BH.Services.Shared.Progress;
using NUnit.Framework;
using UniRx;

namespace BH.Services.Shared.Tests
{
    // The slot exists because every write path into a level used to be an `async void` with no
    // re-entrancy guard, so two Ctrl+S in a row started two concurrent writes against one path. What is
    // pinned here is therefore the REFUSAL, and the two ways it could quietly stop refusing: a second
    // caller getting a slot, and a stale handle freeing somebody else's.
    [TestFixture]
    public class BusyGateServiceTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryEnter_OnFreeGate_Succeeds()
        {
            using var service = new BusyGateService();

            Assert.IsFalse(service.IsBusy);
            Assert.IsTrue(service.TryEnter(out var slot));
            Assert.IsTrue(service.IsBusy);

            slot.Dispose();
            Assert.IsFalse(service.IsBusy);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryEnter_WhileTaken_IsRefused()
        {
            using var service = new BusyGateService();

            Assert.IsTrue(service.TryEnter(out var first));
            Assert.IsFalse(service.TryEnter(out var second), "A second write got a slot of its own.");
            Assert.IsNull(second);

            first.Dispose();
            Assert.IsTrue(service.TryEnter(out _), "The slot never came back.");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Slot_DisposedTwice_DoesNotFreeTheNextOne()
        {
            using var service = new BusyGateService();

            service.TryEnter(out var first);
            first.Dispose();

            service.TryEnter(out _);
            first.Dispose();

            Assert.IsTrue(service.IsBusy, "A stale handle released a slot it no longer owned.");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Changed_FiresOncePerTransition()
        {
            using var service = new BusyGateService();

            var seen = new List<bool>();
            using var subscription = service.Changed.Subscribe(seen.Add);

            service.TryEnter(out var slot);
            service.TryEnter(out _);
            slot.Dispose();
            slot.Dispose();

            CollectionAssert.AreEqual(new[] { true, false }, seen);
        }

        // A SLOT OUTLIVES THE GATE, and quitting mid-write is how. Every write path holds its handle
        // in a `using`, so the root scope disposes this service while `CreateLevelAsync` is still
        // suspended, and the operation's `finally` then releases into a disposed Subject - an
        // ObjectDisposedException thrown out of an `async void` on exit, which is what these two pin.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Slot_DisposedAfterTheService_DoesNotThrow()
        {
            var service = new BusyGateService();

            service.TryEnter(out var slot);
            service.Dispose();

            Assert.DoesNotThrow(() => slot.Dispose());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryEnter_AfterTheServiceIsDisposed_Refuses()
        {
            var service = new BusyGateService();
            service.Dispose();

            Assert.IsFalse(service.TryEnter(out var slot), "A dead gate handed out a slot.");
            Assert.IsNull(slot);
        }
    }
}