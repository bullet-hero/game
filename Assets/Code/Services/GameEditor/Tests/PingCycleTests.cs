using System.Collections.Generic;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Utils;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    // What is pinned here is the ONE property Ping is judged by: pressing it N times with N objects
    // selected shows every one of them, in an order that does not depend on how the selection was
    // built. The frame filter is the second half - a selection whose visible part is a minority must
    // still answer on every press instead of stalling on an entry that is not in the frame.

    /// <summary> <see cref="PingCycle"/>'s walk: its order, its wraparound and its skipping. </summary>
    public class PingCycleTests
    {
        private static List<ObjectId> Ids(params int[] values)
        {
            var list = new List<ObjectId>(values.Length);
            foreach (var value in values)
                list.Add(new ObjectId(value));
            return list;
        }

        private static bool Always(ObjectId _) => true;

        private static ObjectId Next(PingCycle cycle)
        {
            Assert.IsTrue(cycle.TryNext(Always, out var objectId));
            return objectId;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryNext_EmptyCycle_Fails()
        {
            var cycle = new PingCycle();

            Assert.IsFalse(cycle.TryNext(Always, out var objectId));
            Assert.AreEqual(ObjectId.Null, objectId);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryNext_SingleId_KeepsAnsweringWithIt()
        {
            var cycle = new PingCycle();
            cycle.Rebuild(Ids(7));

            Assert.AreEqual(new ObjectId(7), Next(cycle));
            Assert.AreEqual(new ObjectId(7), Next(cycle));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryNext_WalksEveryIdThenWraps()
        {
            var cycle = new PingCycle();
            cycle.Rebuild(Ids(4, 1, 9));

            Assert.AreEqual(new ObjectId(1), Next(cycle));
            Assert.AreEqual(new ObjectId(4), Next(cycle));
            Assert.AreEqual(new ObjectId(9), Next(cycle));
            Assert.AreEqual(new ObjectId(1), Next(cycle));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Rebuild_OrdersById_WhateverOrderItWasGivenIn()
        {
            var ascending = new PingCycle();
            var descending = new PingCycle();
            ascending.Rebuild(Ids(1, 5, 12));
            descending.Rebuild(Ids(12, 5, 1));

            for (var i = 0; i < 3; i++)
                Assert.AreEqual(Next(ascending), Next(descending));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Rebuild_SendsTheCursorBackToTheFront()
        {
            var cycle = new PingCycle();
            cycle.Rebuild(Ids(1, 2, 3));
            Next(cycle);
            Next(cycle);

            cycle.Rebuild(Ids(1, 2, 3));

            Assert.AreEqual(0, cycle.Cursor);
            Assert.AreEqual(new ObjectId(1), Next(cycle));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryNext_SkipsRejectedIds_AndStillAdvancesPastThem()
        {
            var cycle = new PingCycle();
            cycle.Rebuild(Ids(1, 2, 3, 4));

            bool IsEven(ObjectId id) => id.value % 2 == 0;

            Assert.IsTrue(cycle.TryNext(IsEven, out var first));
            Assert.AreEqual(new ObjectId(2), first);

            Assert.IsTrue(cycle.TryNext(IsEven, out var second));
            Assert.AreEqual(new ObjectId(4), second);

            Assert.IsTrue(cycle.TryNext(IsEven, out var third));
            Assert.AreEqual(new ObjectId(2), third);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryNext_NothingQualifies_FailsAndLeavesTheCursorAlone()
        {
            var cycle = new PingCycle();
            cycle.Rebuild(Ids(1, 2, 3));
            Next(cycle); // cursor is now on 2

            Assert.IsFalse(cycle.TryNext(_ => false, out _));
            Assert.AreEqual(1, cycle.Cursor);
            Assert.AreEqual(new ObjectId(2), Next(cycle));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Clear_EmptiesTheWalk()
        {
            var cycle = new PingCycle();
            cycle.Rebuild(Ids(1, 2));
            cycle.Clear();

            Assert.AreEqual(0, cycle.Count);
            Assert.AreEqual(0, cycle.Cursor);
            Assert.IsFalse(cycle.TryNext(Always, out _));
        }
    }
}
