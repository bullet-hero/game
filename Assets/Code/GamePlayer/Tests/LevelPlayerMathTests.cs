using System;
using System.Linq;
using BH.Core.Models.KeyStates;
using BH.GamePlayer.Utils;
using BH.SDK.Models.Enums;
using BH.Shared.Collections;
using NUnit.Framework;
using Unity.Collections;
using UnityEngine.Assertions;
using Assert = NUnit.Framework.Assert;
using AssertionException = NUnit.Framework.AssertionException;

namespace BH.GamePlayer.Tests
{
    public class LevelPlayerMathTests
    {
        private static FloatKeyState At(int frame) => new(0f, frame, 0f, EaseType.Linear);

        // ==================== single element ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FindMatchIndexes_SingleElement_ReturnsZeroForBoth()
        {
            using var array = new NativeArray<FloatKeyState>(new[] { At(15) }, Allocator.Temp);
            var slice = new NativeSlice<FloatKeyState>(array);

            LevelPlayerMath.FindBoundIndexes(ref slice, 100, out var lowest, out var highest);

            Assert.AreEqual(0, lowest);
            Assert.AreEqual(0, highest);
        }

        // ==================== exact match ====================
        //
        // AN EXACT MATCH IS THE LOWER BOUND, NOT BOTH OF THEM. It used to be both, which the callers
        // read as "one keyframe" and answered with its value unchanged - freezing the object for the
        // whole cell that keyframe sits on and then snapping it to wherever the interpolation had
        // reached. The value AT the keyframe is the same either way (t is zero at the cell's start);
        // what changed is that the rest of the cell now moves.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FindMatchIndexes_ExactMatchOnFirst_BracketsTowardsTheNext()
        {
            using var array = new NativeArray<FloatKeyState>(new[] { At(10), At(20), At(30) }, Allocator.Temp);
            var slice = new NativeSlice<FloatKeyState>(array);

            LevelPlayerMath.FindBoundIndexes(ref slice, 10, out var lowest, out var highest);

            Assert.AreEqual(0, lowest);
            Assert.AreEqual(1, highest);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FindMatchIndexes_ExactMatchOnLast_CollapsesWithNothingToReach()
        {
            using var array = new NativeArray<FloatKeyState>(new[] { At(10), At(20), At(30) }, Allocator.Temp);
            var slice = new NativeSlice<FloatKeyState>(array);

            LevelPlayerMath.FindBoundIndexes(ref slice, 30, out var lowest, out var highest);

            Assert.AreEqual(2, lowest);
            Assert.AreEqual(2, highest);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FindMatchIndexes_ExactMatchInMiddle_BracketsTowardsTheNext()
        {
            using var array = new NativeArray<FloatKeyState>(new[] { At(10), At(20), At(30) }, Allocator.Temp);
            var slice = new NativeSlice<FloatKeyState>(array);

            LevelPlayerMath.FindBoundIndexes(ref slice, 20, out var lowest, out var highest);

            Assert.AreEqual(1, lowest);
            Assert.AreEqual(2, highest);
        }

        // ==================== no lower bound (frame before every keyframe) ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FindMatchIndexes_FrameBeforeAllKeyframes_TwoElements_ClampsToClosestUpper()
        {
            // Regression: frame=10 with keyframes at 15 (index 0) and 30 (index 1) used to return
            // (1, 1) instead of (0, 0) - the "absolute match" fallback branch fired on index 1
            // (30 > 10, but highestIndex was already set from index 0), overwriting both indexes.
            using var array = new NativeArray<FloatKeyState>(new[] { At(15), At(30) }, Allocator.Temp);
            var slice = new NativeSlice<FloatKeyState>(array);

            LevelPlayerMath.FindBoundIndexes(ref slice, 10, out var lowest, out var highest);

            Assert.AreEqual(0, lowest);
            Assert.AreEqual(0, highest);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FindMatchIndexes_FrameBeforeAllKeyframes_ManyElements_ClampsToFirst()
        {
            using var array = new NativeArray<FloatKeyState>(new[] { At(15), At(30), At(45), At(60) }, Allocator.Temp);
            var slice = new NativeSlice<FloatKeyState>(array);

            LevelPlayerMath.FindBoundIndexes(ref slice, 1, out var lowest, out var highest);

            Assert.AreEqual(0, lowest);
            Assert.AreEqual(0, highest);
        }

        // ==================== no upper bound (frame after every keyframe) ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FindMatchIndexes_FrameAfterAllKeyframes_ClampsToLast()
        {
            using var array = new NativeArray<FloatKeyState>(new[] { At(15), At(30) }, Allocator.Temp);
            var slice = new NativeSlice<FloatKeyState>(array);

            LevelPlayerMath.FindBoundIndexes(ref slice, 100, out var lowest, out var highest);

            Assert.AreEqual(1, lowest);
            Assert.AreEqual(1, highest);
        }

        // ==================== between two keyframes ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FindMatchIndexes_FrameBetweenTwoKeyframes_ReturnsSurroundingIndexes()
        {
            using var array = new NativeArray<FloatKeyState>(new[] { At(15), At(30) }, Allocator.Temp);
            var slice = new NativeSlice<FloatKeyState>(array);

            LevelPlayerMath.FindBoundIndexes(ref slice, 20, out var lowest, out var highest);

            Assert.AreEqual(0, lowest);
            Assert.AreEqual(1, highest);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FindMatchIndexes_FrameBetweenMiddleKeyframes_ReturnsClosestSurroundingIndexes()
        {
            using var array = new NativeArray<FloatKeyState>(new[] { At(0), At(10), At(20), At(30) }, Allocator.Temp);
            var slice = new NativeSlice<FloatKeyState>(array);

            LevelPlayerMath.FindBoundIndexes(ref slice, 15, out var lowest, out var highest);

            Assert.AreEqual(1, lowest);
            Assert.AreEqual(2, highest);
        }

        // ==================== FindBoundIndexesSorted (NativeSortedList binary-search counterpart) ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FindBoundIndexesSorted_SingleEntry_ReturnsZeroForBoth()
        {
            var list = new NativeSortedList<int, int>(Allocator.Temp);
            list.Add(15, 0);

            LevelPlayerMath.FindBoundIndexesSorted(ref list, 100, out var lowest, out var highest);

            Assert.AreEqual(0, lowest);
            Assert.AreEqual(0, highest);

            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FindBoundIndexesSorted_ExactMatchOnFirst_BracketsTowardsTheNext()
        {
            var list = new NativeSortedList<int, int>(Allocator.Temp);
            foreach (var k in new[] { 10, 20, 30 })
                list.Add(k, 0);

            LevelPlayerMath.FindBoundIndexesSorted(ref list, 10, out var lowest, out var highest);

            Assert.AreEqual(0, lowest);
            Assert.AreEqual(1, highest);

            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FindBoundIndexesSorted_ExactMatchOnLast_CollapsesWithNothingToReach()
        {
            var list = new NativeSortedList<int, int>(Allocator.Temp);
            foreach (var k in new[] { 10, 20, 30 })
                list.Add(k, 0);

            LevelPlayerMath.FindBoundIndexesSorted(ref list, 30, out var lowest, out var highest);

            Assert.AreEqual(2, lowest);
            Assert.AreEqual(2, highest);

            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FindBoundIndexesSorted_ExactMatchInMiddle_BracketsTowardsTheNext()
        {
            var list = new NativeSortedList<int, int>(Allocator.Temp);
            foreach (var k in new[] { 10, 20, 30 })
                list.Add(k, 0);

            LevelPlayerMath.FindBoundIndexesSorted(ref list, 20, out var lowest, out var highest);

            Assert.AreEqual(1, lowest);
            Assert.AreEqual(2, highest);

            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FindBoundIndexesSorted_KeyBeforeAll_ClampsToFirst()
        {
            var list = new NativeSortedList<int, int>(Allocator.Temp);
            foreach (var k in new[] { 15, 30, 45, 60 })
                list.Add(k, 0);

            LevelPlayerMath.FindBoundIndexesSorted(ref list, 1, out var lowest, out var highest);

            Assert.AreEqual(0, lowest);
            Assert.AreEqual(0, highest);

            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FindBoundIndexesSorted_KeyAfterAll_ClampsToLast()
        {
            var list = new NativeSortedList<int, int>(Allocator.Temp);
            foreach (var k in new[] { 15, 30 })
                list.Add(k, 0);

            LevelPlayerMath.FindBoundIndexesSorted(ref list, 100, out var lowest, out var highest);

            Assert.AreEqual(1, lowest);
            Assert.AreEqual(1, highest);

            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FindBoundIndexesSorted_KeyBetweenTwoEntries_ReturnsSurroundingIndexes()
        {
            var list = new NativeSortedList<int, int>(Allocator.Temp);
            foreach (var k in new[] { 15, 30 })
                list.Add(k, 0);

            LevelPlayerMath.FindBoundIndexesSorted(ref list, 20, out var lowest, out var highest);

            Assert.AreEqual(0, lowest);
            Assert.AreEqual(1, highest);

            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FindBoundIndexesSorted_KeyBetweenMiddleEntries_ReturnsClosestSurroundingIndexes()
        {
            var list = new NativeSortedList<int, int>(Allocator.Temp);
            foreach (var k in new[] { 0, 10, 20, 30 })
                list.Add(k, 0);

            LevelPlayerMath.FindBoundIndexesSorted(ref list, 15, out var lowest, out var highest);

            Assert.AreEqual(1, lowest);
            Assert.AreEqual(2, highest);

            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FindBoundIndexesSorted_OnEmptyList_ThrowsAssertion()
        {
            var list = new NativeSortedList<int, int>(Allocator.Temp);

            Assert.Throws<UnityEngine.Assertions.AssertionException>(() =>
                LevelPlayerMath.FindBoundIndexesSorted(ref list, 1, out _, out _));

            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void FindBoundIndexesSorted_RandomQueries_MatchesLinearScanReference()
        {
            // Один и тот же контракт, что и у линейного FindBoundIndexes выше - сверяем
            // бинарно-поисковую реализацию с "тупым" линейным сканом на случайных данных.
            const int entryCount = 50;
            const int queriesPerRun = 200;

            var list = new NativeSortedList<int, int>(Allocator.Temp);
            var random = new Random(54321);

            var keys = Enumerable.Range(0, entryCount).Select(i => i * 2).ToArray(); // 0,2,4,...
            foreach (var k in keys)
                list.Add(k, k * 100);

            for (var q = 0; q < queriesPerRun; q++)
            {
                var query = random.Next(-5, entryCount * 2 + 5);

                LevelPlayerMath.FindBoundIndexesSorted(ref list, query, out var lowest, out var highest);
                LinearFindBoundIndexes(keys, query, out var expectedLowest, out var expectedHighest);

                Assert.AreEqual(expectedLowest, lowest, $"query {query}: lowest mismatch");
                Assert.AreEqual(expectedHighest, highest, $"query {query}: highest mismatch");
            }

            list.Dispose();
        }

        // Прямой перенос семантики FindBoundIndexes (линейный скан) для сверки в тесте.
        private static void LinearFindBoundIndexes(int[] sortedKeys, int query, out int lowestIndex, out int highestIndex)
        {
            lowestIndex = -1;
            highestIndex = -1;
            for (var i = 0; i < sortedKeys.Length; i++)
            {
                var k = sortedKeys[i];
                if (k <= query) lowestIndex = i;
                else if (highestIndex == -1) highestIndex = i;
            }

            if (highestIndex == -1) highestIndex = lowestIndex;
            if (lowestIndex == -1) lowestIndex = highestIndex;
        }
    }
}
