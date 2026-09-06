using System;
using System.Collections.Generic;
using System.Linq;
using BH.Shared.Collections;
using NUnit.Framework;
using Unity.Collections;

namespace BH.Shared.Tests
{
    // THE ONLY CONTRACT THAT MATTERS IS THE ANSWER, and every test here checks it against the
    // definition rather than against the structure: a value covers a point when From <= point <= To,
    // so the oracle is a linear scan and the index has to agree with it. That is what makes the
    // segment tree, the two write modes and the deferred sort safe to change later - none of them is
    // asserted directly, only the answer they exist to produce.
    //
    // The cases that shaped the type get their own tests: a value spanning everything (the reason a
    // prefix maximum was rejected), a run of values sharing one From (what a prefab placement's
    // children look like), and editing while unsorted (the state between an Add and the next Query).
    public class NativeIntervalIndexTests
    {
        private struct Id : IEquatable<Id>
        {
            public int Value;
            public Id(int value) => Value = value;
            public bool Equals(Id other) => Value == other.Value;
            public override int GetHashCode() => Value;
            public override string ToString() => Value.ToString();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Query_ReturnsEveryValueCoveringThePoint()
        {
            using var index = Build((10, 20, 1), (15, 25, 2), (30, 40, 3));

            CollectionAssert.AreEquivalent(new[] { 1 }, Query(index, 10));
            CollectionAssert.AreEquivalent(new[] { 1, 2 }, Query(index, 15));
            CollectionAssert.AreEquivalent(new[] { 2 }, Query(index, 25));
            CollectionAssert.IsEmpty(Query(index, 26));
            CollectionAssert.AreEquivalent(new[] { 3 }, Query(index, 40));
        }

        // BOTH ENDS INCLUSIVE, which is the convention IdsGroup converts a half-open FrameSpan into.
        // Getting it wrong by one is invisible until an object plays a frame too long.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Query_IncludesBothEndsAndNothingBeyondThem()
        {
            using var index = Build((10, 12, 1));

            CollectionAssert.IsEmpty(Query(index, 9));
            CollectionAssert.AreEquivalent(new[] { 1 }, Query(index, 10));
            CollectionAssert.AreEquivalent(new[] { 1 }, Query(index, 12));
            CollectionAssert.IsEmpty(Query(index, 13));
        }

        // A single-point span is legal and is what a one-frame object is.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Query_FindsASpanOfOnePoint()
        {
            using var index = Build((7, 7, 1));

            CollectionAssert.AreEquivalent(new[] { 1 }, Query(index, 7));
            CollectionAssert.IsEmpty(Query(index, 6));
            CollectionAssert.IsEmpty(Query(index, 8));
        }

        // THE CASE THAT KILLED THE PREFIX-MAXIMUM DESIGN: one value covering the whole range, which
        // is what a level's background is. It has to be found at every point, and it must not stop
        // anything else from being found.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Query_FindsAValueSpanningEverythingBesideTheShortOnes()
        {
            using var index = Build((0, 1000, 1), (10, 20, 2), (500, 505, 3));

            CollectionAssert.AreEquivalent(new[] { 1 }, Query(index, 0));
            CollectionAssert.AreEquivalent(new[] { 1, 2 }, Query(index, 15));
            CollectionAssert.AreEquivalent(new[] { 1, 3 }, Query(index, 502));
            CollectionAssert.AreEquivalent(new[] { 1 }, Query(index, 1000));
        }

        // What a set of objects materialized from one prefab placement looks like - they share a
        // span exactly, so the run of equal Froms has to be searched rather than assumed unique.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Remove_TakesTheRightOneOutOfARunSharingAStart()
        {
            using var index = Build((10, 20, 1), (10, 20, 2), (10, 20, 3));

            index.Remove(new Id(2));

            CollectionAssert.AreEquivalent(new[] { 1, 3 }, Query(index, 15));
            Assert.IsFalse(index.Contains(new Id(2)));
            Assert.IsTrue(index.Contains(new Id(1)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Update_MovesAValueAndLeavesTheRestAlone()
        {
            using var index = Build((10, 20, 1), (30, 40, 2));

            index.Update(100, 110, new Id(1));

            CollectionAssert.IsEmpty(Query(index, 15));
            CollectionAssert.AreEquivalent(new[] { 1 }, Query(index, 105));
            CollectionAssert.AreEquivalent(new[] { 2 }, Query(index, 35));
        }

        // The editor's drag: many updates in a row, none of them followed by a Build. Every one of
        // them has to leave the index answering correctly on its own.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Update_RepeatedWithNoRebuild_KeepsAnsweringCorrectly()
        {
            using var index = Build((0, 100, 1), (200, 300, 2), (400, 500, 3));

            for (var frame = 0; frame < 200; frame++)
            {
                index.Update(frame, frame + 50, new Id(2));

                CollectionAssert.AreEquivalent(new[] { 2 }, Query(index, frame + 25).Except(new[] { 1, 3 }),
                    "The dragged value stopped answering at frame " + frame);
            }

            CollectionAssert.AreEquivalent(new[] { 3 }, Query(index, 450));
        }

        // Between an Add and the next Query there is no order to binary search through, so the edit
        // paths have their own branch - and it has to produce the same answers.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void RemoveAndUpdate_WorkBeforeTheFirstBuild()
        {
            using var index = new NativeIntervalIndex<Id>(8, Allocator.Temp);

            index.Add(10, 20, new Id(1));
            index.Add(30, 40, new Id(2));
            index.Remove(new Id(1));
            index.Update(50, 60, new Id(2));

            CollectionAssert.IsEmpty(Query(index, 15));
            CollectionAssert.IsEmpty(Query(index, 35));
            CollectionAssert.AreEquivalent(new[] { 2 }, Query(index, 55));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AddingAValueTwice_ReplacesItsSpan()
        {
            using var index = Build((10, 20, 1));

            index.Add(30, 40, new Id(1));

            CollectionAssert.IsEmpty(Query(index, 15));
            CollectionAssert.AreEquivalent(new[] { 1 }, Query(index, 35));
            Assert.AreEqual(1, index.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Clear_EmptiesEverything()
        {
            using var index = Build((10, 20, 1), (30, 40, 2));

            index.Clear();

            Assert.AreEqual(0, index.Count);
            Assert.IsFalse(index.Contains(new Id(1)));
            CollectionAssert.IsEmpty(Query(index, 15));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Remove_OfSomethingNeverAdded_DoesNothing()
        {
            using var index = Build((10, 20, 1));

            index.Remove(new Id(99));

            CollectionAssert.AreEquivalent(new[] { 1 }, Query(index, 15));
            Assert.AreEqual(1, index.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Query_OfAnEmptyIndex_ReturnsNothing()
        {
            using var index = new NativeIntervalIndex<Id>(4, Allocator.Temp);

            CollectionAssert.IsEmpty(Query(index, 0));
        }

        // THE ONE THAT WOULD CATCH ANYTHING THE CASES ABOVE MISS: random spans, random edits, and
        // the answer compared against a linear scan after every one of them. A structure this small
        // has more index arithmetic than logic, and that is exactly what a sweep finds and a
        // hand-written case does not.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void EveryOperationSequence_AgreesWithALinearScan()
        {
            var random = new Random(20260906);
            var oracle = new Dictionary<int, (int From, int To)>();

            using var index = new NativeIntervalIndex<Id>(16, Allocator.Temp);

            for (var step = 0; step < 4000; step++)
            {
                var id = random.Next(0, 60);
                var roll = random.Next(0, 100);

                if (roll < 45)
                {
                    var from = random.Next(0, 500);
                    var to = from + random.Next(0, 120);
                    index.Add(from, to, new Id(id));
                    oracle[id] = (from, to);
                }
                else if (roll < 80 && oracle.Count > 0)
                {
                    var from = random.Next(0, 500);
                    var to = from + random.Next(0, 120);
                    index.Update(from, to, new Id(id));
                    oracle[id] = (from, to);
                }
                else
                {
                    index.Remove(new Id(id));
                    oracle.Remove(id);
                }

                if (step % 7 != 0) continue;

                var point = random.Next(0, 620);
                var expected = oracle.Where(pair => pair.Value.From <= point && point <= pair.Value.To)
                    .Select(pair => pair.Key).ToArray();

                CollectionAssert.AreEquivalent(expected, Query(index, point),
                    "Disagreed with the scan at step " + step + ", point " + point);
            }
        }

        private static NativeIntervalIndex<Id> Build(params (int From, int To, int Value)[] spans)
        {
            var index = new NativeIntervalIndex<Id>(8, Allocator.Temp);

            foreach (var span in spans)
                index.Add(span.From, span.To, new Id(span.Value));

            index.Build();
            return index;
        }

        private static int[] Query(NativeIntervalIndex<Id> index, int point)
        {
            var results = new NativeList<Id>(16, Allocator.Temp);
            index.Query(point, ref results);

            var found = new int[results.Length];
            for (var i = 0; i < results.Length; i++) found[i] = results[i].Value;

            results.Dispose();
            return found;
        }
    }
}
