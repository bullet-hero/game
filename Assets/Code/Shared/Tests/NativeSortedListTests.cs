using System;
using System.Collections.Generic;
using System.Linq;
using BH.Shared.Collections;
using NUnit.Framework;
using Unity.Collections;

namespace BH.Shared.Tests
{
    public class NativeSortedListTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Constructor_InitializesEmpty()
        {
            var list = new NativeSortedList<int, int>(Allocator.Temp);

            Assert.AreEqual(0, list.Length);
            Assert.IsTrue(list.IsCreated);
            Assert.IsFalse(list.ContainsKey(1));

            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Add_SingleValue_IsStored()
        {
            var list = new NativeSortedList<int, int>(Allocator.Temp);

            list.Add(5, 500);

            Assert.AreEqual(1, list.Length);
            Assert.IsTrue(list.ContainsKey(5));
            Assert.AreEqual(500, list[5]);

            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Add_OutOfOrderKeys_KeepsEntriesSortedAscending()
        {
            var list = new NativeSortedList<int, int>(Allocator.Temp);

            list.Add(5, 50);
            list.Add(1, 10);
            list.Add(9, 90);
            list.Add(3, 30);
            list.Add(7, 70);

            Assert.AreEqual(5, list.Length);
            var keys = Enumerable.Range(0, list.Length).Select(i => list.GetKeyAtIndex(i)).ToArray();
            CollectionAssert.AreEqual(new[] { 1, 3, 5, 7, 9 }, keys);

            var values = Enumerable.Range(0, list.Length).Select(i => list.GetValueAtIndex(i)).ToArray();
            CollectionAssert.AreEqual(new[] { 10, 30, 50, 70, 90 }, values);

            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Add_DuplicateKey_Throws()
        {
            var list = new NativeSortedList<int, int>(Allocator.Temp);
            list.Add(1, 100);

            Assert.Throws<ArgumentException>(() => list.Add(1, 999));
            Assert.AreEqual(100, list[1]); // не перезаписалось

            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TryAdd_DuplicateKey_ReturnsFalseAndDoesNotModify()
        {
            var list = new NativeSortedList<int, int>(Allocator.Temp);
            list.Add(1, 100);

            var result = list.TryAdd(1, 999);

            Assert.IsFalse(result);
            Assert.AreEqual(1, list.Length);
            Assert.AreEqual(100, list[1]);

            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TryAdd_NewKey_ReturnsTrueAndInsertsSorted()
        {
            var list = new NativeSortedList<int, int>(Allocator.Temp);
            list.Add(1, 10);
            list.Add(3, 30);

            var result = list.TryAdd(2, 20);

            Assert.IsTrue(result);
            Assert.AreEqual(3, list.Length);
            Assert.AreEqual(1, list.GetKeyAtIndex(0));
            Assert.AreEqual(2, list.GetKeyAtIndex(1));
            Assert.AreEqual(3, list.GetKeyAtIndex(2));

            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Indexer_Get_ThrowsForMissingKey()
        {
            var list = new NativeSortedList<int, int>(Allocator.Temp);
            list.Add(1, 100);

            Assert.Throws<KeyNotFoundException>(() => _ = list[2]);

            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Indexer_Set_UpdatesExistingKeyInPlace()
        {
            var list = new NativeSortedList<int, int>(Allocator.Temp);
            list.Add(1, 100);
            list.Add(2, 200);

            list[1] = 999;

            Assert.AreEqual(2, list.Length);
            Assert.AreEqual(999, list[1]);
            Assert.AreEqual(200, list[2]);

            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Indexer_Set_InsertsNewKeySorted()
        {
            var list = new NativeSortedList<int, int>(Allocator.Temp);
            list.Add(1, 10);
            list.Add(3, 30);

            list[2] = 20;

            Assert.AreEqual(3, list.Length);
            Assert.AreEqual(1, list.GetKeyAtIndex(0));
            Assert.AreEqual(2, list.GetKeyAtIndex(1));
            Assert.AreEqual(3, list.GetKeyAtIndex(2));
            Assert.AreEqual(20, list[2]);

            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ContainsKey_ReturnsCorrectResult()
        {
            var list = new NativeSortedList<int, int>(Allocator.Temp);
            list.Add(1, 10);
            list.Add(2, 20);

            Assert.IsTrue(list.ContainsKey(1));
            Assert.IsTrue(list.ContainsKey(2));
            Assert.IsFalse(list.ContainsKey(3));

            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TryGetValue_ReturnsValueAndTrueForExistingKey()
        {
            var list = new NativeSortedList<int, int>(Allocator.Temp);
            list.Add(1, 100);

            Assert.IsTrue(list.TryGetValue(1, out var value));
            Assert.AreEqual(100, value);

            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TryGetValue_ReturnsFalseForMissingKey()
        {
            var list = new NativeSortedList<int, int>(Allocator.Temp);
            list.Add(1, 100);

            Assert.IsFalse(list.TryGetValue(2, out var value));
            Assert.AreEqual(default(int), value);

            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void IndexOfKey_ReturnsIndexOrMinusOne()
        {
            var list = new NativeSortedList<int, int>(Allocator.Temp);
            list.Add(5, 50);
            list.Add(1, 10);
            list.Add(3, 30);

            Assert.AreEqual(0, list.IndexOfKey(1));
            Assert.AreEqual(1, list.IndexOfKey(3));
            Assert.AreEqual(2, list.IndexOfKey(5));
            Assert.AreEqual(-1, list.IndexOfKey(4));

            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void LowerBound_ReturnsFirstIndexGreaterOrEqual()
        {
            var list = new NativeSortedList<int, int>(Allocator.Temp);
            foreach (var k in new[] { 10, 20, 30, 40 })
                list.Add(k, k);

            Assert.AreEqual(0, list.LowerBound(5));
            Assert.AreEqual(0, list.LowerBound(10));
            Assert.AreEqual(1, list.LowerBound(11));
            Assert.AreEqual(1, list.LowerBound(20));
            Assert.AreEqual(4, list.LowerBound(41));

            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void UpperBound_ReturnsFirstIndexStrictlyGreater()
        {
            var list = new NativeSortedList<int, int>(Allocator.Temp);
            foreach (var k in new[] { 10, 20, 30, 40 })
                list.Add(k, k);

            Assert.AreEqual(0, list.UpperBound(5));
            Assert.AreEqual(1, list.UpperBound(10));
            Assert.AreEqual(1, list.UpperBound(11));
            Assert.AreEqual(2, list.UpperBound(20));
            Assert.AreEqual(4, list.UpperBound(40));

            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Remove_ExistingKey_RemovesAndShiftsRemaining()
        {
            var list = new NativeSortedList<int, int>(Allocator.Temp);
            list.Add(1, 10);
            list.Add(2, 20);
            list.Add(3, 30);

            var result = list.Remove(2);

            Assert.IsTrue(result);
            Assert.AreEqual(2, list.Length);
            Assert.IsFalse(list.ContainsKey(2));
            Assert.AreEqual(1, list.GetKeyAtIndex(0));
            Assert.AreEqual(3, list.GetKeyAtIndex(1));

            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Remove_MissingKey_ReturnsFalseAndDoesNotModify()
        {
            var list = new NativeSortedList<int, int>(Allocator.Temp);
            list.Add(1, 10);

            var result = list.Remove(2);

            Assert.IsFalse(result);
            Assert.AreEqual(1, list.Length);

            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void RemoveAt_RemovesByPosition()
        {
            var list = new NativeSortedList<int, int>(Allocator.Temp);
            list.Add(1, 10);
            list.Add(2, 20);
            list.Add(3, 30);

            list.RemoveAt(1); // key 2

            Assert.AreEqual(2, list.Length);
            Assert.AreEqual(1, list.GetKeyAtIndex(0));
            Assert.AreEqual(3, list.GetKeyAtIndex(1));

            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void GetEntry_ReturnsKeyAndValueAtPosition()
        {
            var list = new NativeSortedList<int, int>(Allocator.Temp);
            list.Add(1, 10);
            list.Add(2, 20);

            var entry = list.GetEntry(1);

            Assert.AreEqual(2, entry.Key);
            Assert.AreEqual(20, entry.Value);

            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void SetEntry_OverwritesEntryDirectly()
        {
            var list = new NativeSortedList<int, int>(Allocator.Temp);
            list.Add(1, 10);
            list.Add(2, 20);
            list.Add(3, 30);

            list.SetEntry(1, new NativeSortedList<int, int>.Entry(99, 990)); // прямая перезапись позиции 1, ключ и значение

            Assert.AreEqual(3, list.Length); // длина не меняется - это не вставка/удаление
            Assert.AreEqual(99, list.GetKeyAtIndex(1));
            Assert.AreEqual(990, list.GetValueAtIndex(1));
            // соседние позиции не затронуты
            Assert.AreEqual(1, list.GetKeyAtIndex(0));
            Assert.AreEqual(3, list.GetKeyAtIndex(2));

            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void SetValueAtIndex_UpdatesValueWithoutChangingKeyOrder()
        {
            var list = new NativeSortedList<int, int>(Allocator.Temp);
            list.Add(1, 10);
            list.Add(2, 20);

            list.SetValueAtIndex(1, 999);

            Assert.AreEqual(2, list.GetKeyAtIndex(1)); // ключ не тронут
            Assert.AreEqual(999, list.GetValueAtIndex(1));

            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Clear_RemovesAllEntries()
        {
            var list = new NativeSortedList<int, int>(Allocator.Temp);
            list.Add(1, 10);
            list.Add(2, 20);

            list.Clear();

            Assert.AreEqual(0, list.Length);
            Assert.IsFalse(list.ContainsKey(1));

            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void GetEnumerator_IteratesInSortedOrder()
        {
            var list = new NativeSortedList<int, int>(Allocator.Temp);
            list.Add(5, 50);
            list.Add(1, 10);
            list.Add(3, 30);

            var keys = new List<int>();
            foreach (var entry in list)
                keys.Add(entry.Key);

            CollectionAssert.AreEqual(new[] { 1, 3, 5 }, keys);

            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void DifferentValueType_WorksGenerically()
        {
            var list = new NativeSortedList<int, float>(Allocator.Temp);
            list.Add(2, 2.5f);
            list.Add(1, 1.5f);

            Assert.AreEqual(1.5f, list[1]);
            Assert.AreEqual(2.5f, list[2]);
            Assert.AreEqual(1, list.GetKeyAtIndex(0));

            list.Dispose();
        }

        // ==================== AsArray / AsSlice ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AsArray_ReflectsCurrentEntries()
        {
            var list = new NativeSortedList<int, int>(Allocator.Temp);
            list.Add(2, 20);
            list.Add(1, 10);

            var array = list.AsArray();

            Assert.AreEqual(2, array.Length);
            Assert.AreEqual(1, array[0].Key);
            Assert.AreEqual(10, array[0].Value);
            Assert.AreEqual(2, array[1].Key);
            Assert.AreEqual(20, array[1].Value);

            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AsSlice_ReflectsCurrentEntries()
        {
            var list = new NativeSortedList<int, int>(Allocator.Temp);
            list.Add(2, 20);
            list.Add(1, 10);

            var slice = list.AsSlice();

            Assert.AreEqual(2, slice.Length);
            Assert.AreEqual(1, slice[0].Key);
            Assert.AreEqual(10, slice[0].Value);
            Assert.AreEqual(2, slice[1].Key);
            Assert.AreEqual(20, slice[1].Value);

            list.Dispose();
        }

        // ==================== AssertIndex / AssertFound: границы индекса и отсутствующий ключ ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void GetEntry_OutOfRange_Throws()
        {
            var list = new NativeSortedList<int, int>(Allocator.Temp);
            list.Add(1, 10);

            Assert.Throws<IndexOutOfRangeException>(() => list.GetEntry(-1));
            Assert.Throws<IndexOutOfRangeException>(() => list.GetEntry(1));

            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void SetEntry_OutOfRange_Throws()
        {
            var list = new NativeSortedList<int, int>(Allocator.Temp);
            list.Add(1, 10);
            var entry = new NativeSortedList<int, int>.Entry(2, 20);

            Assert.Throws<IndexOutOfRangeException>(() => list.SetEntry(-1, entry));
            Assert.Throws<IndexOutOfRangeException>(() => list.SetEntry(1, entry));

            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void GetKeyAtIndex_OutOfRange_Throws()
        {
            var list = new NativeSortedList<int, int>(Allocator.Temp);
            list.Add(1, 10);

            Assert.Throws<IndexOutOfRangeException>(() => list.GetKeyAtIndex(-1));
            Assert.Throws<IndexOutOfRangeException>(() => list.GetKeyAtIndex(1));

            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void GetValueAtIndex_OutOfRange_Throws()
        {
            var list = new NativeSortedList<int, int>(Allocator.Temp);
            list.Add(1, 10);

            Assert.Throws<IndexOutOfRangeException>(() => list.GetValueAtIndex(-1));
            Assert.Throws<IndexOutOfRangeException>(() => list.GetValueAtIndex(1));

            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void SetValueAtIndex_OutOfRange_Throws()
        {
            var list = new NativeSortedList<int, int>(Allocator.Temp);
            list.Add(1, 10);

            Assert.Throws<IndexOutOfRangeException>(() => list.SetValueAtIndex(-1, 999));
            Assert.Throws<IndexOutOfRangeException>(() => list.SetValueAtIndex(1, 999));

            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void RemoveAt_OutOfRange_ThrowsAndDoesNotModify()
        {
            var list = new NativeSortedList<int, int>(Allocator.Temp);
            list.Add(1, 10);

            Assert.Throws<IndexOutOfRangeException>(() => list.RemoveAt(-1));
            Assert.Throws<IndexOutOfRangeException>(() => list.RemoveAt(1));
            Assert.AreEqual(1, list.Length); // ничего не удалилось при неудачных вызовах

            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void GetEntry_OnEmptyList_Throws()
        {
            var list = new NativeSortedList<int, int>(Allocator.Temp);

            Assert.Throws<IndexOutOfRangeException>(() => list.GetEntry(0));

            list.Dispose();
        }

        // ==================== стресс-сценарий: постоянные add/remove с проверкой состояния на каждом шаге ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void RandomAddRemoveSequence_StaysSortedAndConsistentAfterEveryStep()
        {
            const int iterations = 500;
            const int keyRange = 200;

            var list = new NativeSortedList<int, int>(Allocator.Temp);
            var reference = new SortedDictionary<int, int>(); // источник истины: ключ -> значение
            var random = new Random(12345); // фиксированный seed - воспроизводимость

            for (var step = 0; step < iterations; step++)
            {
                // ~60% добавление, ~40% удаление (если есть что удалять)
                var shouldAdd = reference.Count == 0 || random.Next(100) < 60;

                if (shouldAdd)
                {
                    var key = random.Next(keyRange);
                    var value = key * 10 + 1; // легко отличить от "сырого" ключа при отладке
                    var alreadyExists = reference.ContainsKey(key);

                    var added = list.TryAdd(key, value);

                    Assert.AreEqual(!alreadyExists, added, $"step {step}: TryAdd({key}) mismatch");
                    if (added) reference[key] = value;
                }
                else
                {
                    var keys = reference.Keys.ToArray();
                    var key = keys[random.Next(keys.Length)];

                    var removed = list.Remove(key);

                    Assert.IsTrue(removed, $"step {step}: Remove({key}) should have succeeded");
                    reference.Remove(key);
                }

                // ---- assert состояния после КАЖДОЙ операции ----
                Assert.AreEqual(reference.Count, list.Length, $"step {step}: length mismatch");

                var expectedKeys = reference.Keys.ToArray(); // SortedDictionary уже отдаёт по возрастанию
                for (var i = 0; i < list.Length; i++)
                {
                    Assert.AreEqual(expectedKeys[i], list.GetKeyAtIndex(i), $"step {step}: key at index {i} mismatch");
                    Assert.AreEqual(reference[expectedKeys[i]], list.GetValueAtIndex(i), $"step {step}: value at index {i} mismatch");

                    if (i > 0)
                        Assert.Less(list.GetKeyAtIndex(i - 1), list.GetKeyAtIndex(i), $"step {step}: sort order violated at index {i}");
                }

                foreach (var key in expectedKeys)
                    Assert.IsTrue(list.ContainsKey(key), $"step {step}: missing key {key}");
            }

            list.Dispose();
        }
    }
}
