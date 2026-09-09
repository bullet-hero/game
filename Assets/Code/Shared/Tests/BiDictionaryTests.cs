using System;
using System.Collections.Generic;
using BH.Shared.Collections;
using NUnit.Framework;

namespace BH.Shared.Tests
{
    // A 1:1 MAP IS TWO DICTIONARIES THAT MUST NEVER DISAGREE, and every method here is a chance for
    // them to. The type's whole promise is that a lookup by either side answers the same pair, so
    // the failure worth guarding is not "Add threw" but "Add half-succeeded": a first side written
    // while the second was refused leaves a key that maps to a value that maps back to nothing, and
    // nothing downstream can tell that from a legitimate entry.
    //
    // So every test below asserts BOTH directions after the operation, not just the one the method
    // is named after - which is also why the strictness matters: `Add` throws on a duplicate on
    // EITHER side, because a bidirectional map has two ways to already contain something and only
    // one of them is the one a caller is thinking about.

    /// <summary> BiDictionary: both directions stay in step through every add, remove and refusal. </summary>
    public class BiDictionaryTests
    {
        private static BiDictionary<string, int> Filled()
        {
            var map = new BiDictionary<string, int>();
            map.Add("one", 1);
            map.Add("two", 2);
            return map;
        }

        private static void AssertPaired(BiDictionary<string, int> map, string first, int second)
        {
            Assert.AreEqual(second, map.GetByFirst(first), "forward lookup");
            Assert.AreEqual(first, map.GetBySecond(second), "reverse lookup");
            Assert.AreEqual(map.Count, map.SecondToFirst.Count, "the two sides hold different counts");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Add_MakesThePairReadableFromBothSides()
        {
            var map = Filled();

            AssertPaired(map, "one", 1);
            AssertPaired(map, "two", 2);
            Assert.AreEqual(2, map.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Add_ADuplicateFirst_ThrowsAndChangesNothing()
        {
            var map = Filled();

            Assert.Throws<ArgumentException>(() => map.Add("one", 99));

            Assert.AreEqual(2, map.Count);
            AssertPaired(map, "one", 1);
            Assert.IsFalse(map.TryGetBySecond(99, out _), "the refused value was written anyway");
        }

        // The second side is the half a one-directional dictionary would not notice, and the half
        // that makes this type worth having.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Add_ADuplicateSecond_ThrowsAndChangesNothing()
        {
            var map = Filled();

            Assert.Throws<ArgumentException>(() => map.Add("three", 1));

            Assert.AreEqual(2, map.Count);
            AssertPaired(map, "one", 1);
            Assert.IsFalse(map.TryGetByFirst("three", out _), "the refused key was written anyway");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryAdd_IsAddWithoutTheThrow()
        {
            var map = Filled();

            Assert.IsTrue(map.TryAdd("three", 3));
            Assert.IsFalse(map.TryAdd("three", 99), "duplicate first");
            Assert.IsFalse(map.TryAdd("four", 3), "duplicate second");

            Assert.AreEqual(3, map.Count);
            AssertPaired(map, "three", 3);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void RemoveByFirst_TakesBothSidesOfThePair()
        {
            var map = Filled();

            map.RemoveByFirst("one");

            Assert.AreEqual(1, map.Count);
            Assert.IsFalse(map.TryGetByFirst("one", out _));
            Assert.IsFalse(map.TryGetBySecond(1, out _), "the reverse entry outlived its pair");
            AssertPaired(map, "two", 2);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void RemoveBySecond_TakesBothSidesOfThePair()
        {
            var map = Filled();

            map.RemoveBySecond(1);

            Assert.AreEqual(1, map.Count);
            Assert.IsFalse(map.TryGetBySecond(1, out _));
            Assert.IsFalse(map.TryGetByFirst("one", out _), "the forward entry outlived its pair");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Remove_OfSomethingAbsent_ThrowsOrReportsFalseWithoutTouchingTheMap()
        {
            var map = Filled();

            Assert.Throws<ArgumentException>(() => map.RemoveByFirst("absent"));
            Assert.Throws<ArgumentException>(() => map.RemoveBySecond(99));
            Assert.IsFalse(map.TryRemoveByFirst("absent"));
            Assert.IsFalse(map.TryRemoveBySecond(99));

            Assert.AreEqual(2, map.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryRemove_TakesBothSidesToo()
        {
            var map = Filled();

            Assert.IsTrue(map.TryRemoveByFirst("one"));
            Assert.IsTrue(map.TryRemoveBySecond(2));

            Assert.AreEqual(0, map.Count);
            Assert.AreEqual(0, map.SecondToFirst.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Get_OfSomethingAbsent_ThrowsKeyNotFound()
        {
            var map = Filled();

            Assert.Throws<KeyNotFoundException>(() => map.GetByFirst("absent"));
            Assert.Throws<KeyNotFoundException>(() => map.GetBySecond(99));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Clear_EmptiesBothSides()
        {
            var map = Filled();

            map.Clear();

            Assert.AreEqual(0, map.Count);
            Assert.AreEqual(0, map.FirstToSecond.Count);
            Assert.AreEqual(0, map.SecondToFirst.Count);

            // And the map is usable again rather than merely empty - a Clear that left a stale
            // reverse entry would refuse this.
            Assert.IsTrue(map.TryAdd("one", 1));
        }

        // Re-adding the pair a removal took is the shortest way to prove the removal really took
        // both halves: a leftover on either side refuses the Add.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void RemoveThenAddTheSamePair_IsAccepted()
        {
            var map = Filled();

            map.RemoveByFirst("one");
            Assert.IsTrue(map.TryAdd("one", 1));

            AssertPaired(map, "one", 1);
        }
    }
}
