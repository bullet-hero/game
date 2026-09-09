using System;
using BH.Services.GameEditor.Utils;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    // The case every one of these is really about: a tab is asked for in the same frame as the
    // selection that fills it, and the fill lands one panel update later than the poll that would
    // otherwise resolve the request away. See PanelTabRequest's own header.
    public class PanelTabRequestTests
    {
        private static readonly bool[] NoneAvailable = { false, false, false };
        private static readonly bool[] SecondAvailable = { false, true, false };

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Poll_NothingRequested_IsNone()
        {
            var request = new PanelTabRequest(grace: 2);
            Assert.AreEqual(PanelTabRequestState.None, request.Poll(SecondAvailable, out _));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Poll_RequestedTabAlreadyAvailable_AppliesAtOnce()
        {
            var request = new PanelTabRequest(grace: 2);
            request.Request(1);

            Assert.AreEqual(PanelTabRequestState.Apply, request.Poll(SecondAvailable, out var index));
            Assert.AreEqual(1, index);
            Assert.AreEqual(-1, request.Index, "the request is consumed by the poll that answered it");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Poll_RequestedTabNotReadyYet_HoldsThenApplies()
        {
            var request = new PanelTabRequest(grace: 2);
            request.Request(1);

            Assert.AreEqual(PanelTabRequestState.Hold, request.Poll(NoneAvailable, out _),
                "the view that owns the tab has not rebound yet - this is the frame the bug lived in");
            Assert.AreEqual(PanelTabRequestState.Apply, request.Poll(SecondAvailable, out var index));
            Assert.AreEqual(1, index);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Poll_TabNeverArrives_IsDroppedAfterTheGrace()
        {
            var request = new PanelTabRequest(grace: 2);
            request.Request(1);

            Assert.AreEqual(PanelTabRequestState.Hold, request.Poll(NoneAvailable, out _));
            Assert.AreEqual(PanelTabRequestState.Hold, request.Poll(NoneAvailable, out _));
            Assert.AreEqual(PanelTabRequestState.None, request.Poll(NoneAvailable, out _),
                "a tab still empty after its view has rebound has nothing to show");
            Assert.AreEqual(-1, request.Index);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Request_Twice_KeepsOnlyTheSecond()
        {
            var request = new PanelTabRequest(grace: 2);
            request.Request(0);
            request.Request(1);

            Assert.AreEqual(1, request.Index);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Request_RenewsTheGrace()
        {
            var request = new PanelTabRequest(grace: 1);
            request.Request(1);
            Assert.AreEqual(PanelTabRequestState.Hold, request.Poll(NoneAvailable, out _));

            request.Request(1);
            Assert.AreEqual(PanelTabRequestState.Hold, request.Poll(NoneAvailable, out _),
                "asking again is a new gesture, not a continuation of the one that was timing out");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Poll_RequestedTabOutOfRange_IsDroppedRatherThanWaitedOut()
        {
            var request = new PanelTabRequest(grace: 2);
            request.Request(7);

            Assert.AreEqual(PanelTabRequestState.None, request.Poll(SecondAvailable, out _));
            Assert.AreEqual(-1, request.Index);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Clear_DropsAPendingRequest()
        {
            var request = new PanelTabRequest(grace: 2);
            request.Request(1);
            request.Clear();

            Assert.AreEqual(PanelTabRequestState.None, request.Poll(NoneAvailable, out _));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Constructor_NegativeGrace_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new PanelTabRequest(grace: -1));
        }
    }
}
