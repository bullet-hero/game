using System;
using System.Collections.Generic;
using System.Linq;
using BH.Shared.Collections;
using NUnit.Framework;
using AssertionException = UnityEngine.Assertions.AssertionException;

namespace BH.Shared.Tests
{
    public class CircularBufferTests
    {
        // ==================== Constructor ====================
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Constructor_ValidCapacity_CreatesBuffer()
        {
            var buffer = new CircularBuffer<int>(5);
            Assert.AreEqual(0, buffer.Count);
            Assert.AreEqual(5, buffer.Capacity);
            Assert.IsTrue(buffer.IsEmpty);
            Assert.IsFalse(buffer.IsFull);
        }

        // ==================== Queue: Enqueue & Dequeue ====================
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Enqueue_AddsItem_CountIncreases()
        {
            var buffer = new CircularBuffer<int>(3);
            buffer.Enqueue(10);
            Assert.AreEqual(1, buffer.Count);
            Assert.IsFalse(buffer.IsEmpty);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Dequeue_RemovesItemInOrder()
        {
            var buffer = new CircularBuffer<int>(3);
            buffer.Enqueue(1);
            buffer.Enqueue(2);
            buffer.Enqueue(3);

            Assert.AreEqual(1, buffer.Dequeue());
            Assert.AreEqual(2, buffer.Dequeue());
            Assert.AreEqual(3, buffer.Dequeue());
            Assert.IsTrue(buffer.IsEmpty);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Dequeue_OnEmpty_Throws()
        {
            var buffer = new CircularBuffer<int>(2);
            Assert.Throws<AssertionException>(() => buffer.Dequeue());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Enqueue_NullItem_Throws()
        {
            var buffer = new CircularBuffer<string>(2);
            Assert.Throws<AssertionException>(() => buffer.Enqueue(null));
        }

        // ==================== Queue: Overflow ====================
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Enqueue_Overflow_OverwritesOldest()
        {
            var buffer = new CircularBuffer<int>(3);
            buffer.Enqueue(1);
            buffer.Enqueue(2);
            buffer.Enqueue(3); // full
            buffer.Enqueue(4); // overwrites 1

            Assert.AreEqual(3, buffer.Count);
            // oldest (tail) should now be 2
            Assert.AreEqual(2, buffer.Dequeue());
            Assert.AreEqual(3, buffer.Dequeue());
            Assert.AreEqual(4, buffer.Dequeue());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Enqueue_MultipleOverflows_KeepsLatest()
        {
            var buffer = new CircularBuffer<int>(2);
            buffer.Enqueue(1);
            buffer.Enqueue(2);
            buffer.Enqueue(3); // overwrites 1
            buffer.Enqueue(4); // overwrites 2

            Assert.AreEqual(3, buffer.Dequeue());
            Assert.AreEqual(4, buffer.Dequeue());
            Assert.IsTrue(buffer.IsEmpty);
        }

        // ==================== TryEnqueue ====================
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryEnqueue_FullBufferNoOverwrite_ReturnsFalse()
        {
            var buffer = new CircularBuffer<int>(2);
            buffer.Enqueue(1);
            buffer.Enqueue(2);

            Assert.IsFalse(buffer.TryEnqueue(3, overwriteIfFull: false));
            Assert.AreEqual(2, buffer.Count);
            Assert.AreEqual(1, buffer.Dequeue());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryEnqueue_FullBufferWithOverwrite_ReturnsTrueAndOverwrites()
        {
            var buffer = new CircularBuffer<int>(2);
            buffer.Enqueue(1);
            buffer.Enqueue(2);

            bool result = buffer.TryEnqueue(3, overwriteIfFull: true);
            Assert.IsTrue(result);
            Assert.AreEqual(2, buffer.Count);
            Assert.AreEqual(2, buffer.Dequeue()); // 1 overwritten, so 2 is oldest remaining?
            // Actually after overwrite: tail advanced to 2, count=2, contents: [3,2] with tail at index of 2? Let's trace:
            // buffer: [1,2], head=0? Wait initial: head=0, tail=0, count=0. After Enqueue 1: buffer[0]=1, head=1, count=1.
            // Enqueue 2: buffer[1]=2, head=0 (wrap), count=2. Now full.
            // TryEnqueue(3, true): calls Enqueue(3) which does buffer[head]=buffer[0]=3, head=1, then sees count==capacity so tail=(tail+1)%2 = 1, count stays 2.
            // So buffer: [3,2] with tail=1. Dequeue: returns buffer[1]=2, tail=0, count=1. So indeed oldest is 2. So test correct.
            Assert.AreEqual(3, buffer.Dequeue());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryEnqueue_NullItem_Throws()
        {
            var buffer = new CircularBuffer<string>(3);
            Assert.Throws<AssertionException>(() => buffer.TryEnqueue(null));
        }

        // ==================== TryDequeue ====================
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryDequeue_Empty_ReturnsFalse()
        {
            var buffer = new CircularBuffer<int>(2);
            int item;
            Assert.IsFalse(buffer.TryDequeue(out item));
            Assert.AreEqual(default(int), item);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryDequeue_WithItems_ReturnsTrue()
        {
            var buffer = new CircularBuffer<int>(2);
            buffer.Enqueue(42);
            int item;
            Assert.IsTrue(buffer.TryDequeue(out item));
            Assert.AreEqual(42, item);
            Assert.IsTrue(buffer.IsEmpty);
        }

        // ==================== Stack: Push & Pop & Peek ====================
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Push_AddsItem_TopIsLastPushed()
        {
            var buffer = new CircularBuffer<int>(3);
            buffer.Push(1);
            buffer.Push(2);
            buffer.Push(3);
            Assert.AreEqual(3, buffer.Peek());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Pop_RemovesTopItemInLifoOrder()
        {
            var buffer = new CircularBuffer<int>(3);
            buffer.Push(1);
            buffer.Push(2);
            buffer.Push(3);
            Assert.AreEqual(3, buffer.Pop());
            Assert.AreEqual(2, buffer.Pop());
            Assert.AreEqual(1, buffer.Pop());
            Assert.IsTrue(buffer.IsEmpty);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Push_FullBuffer_Throws()
        {
            var buffer = new CircularBuffer<int>(2);
            buffer.Push(1);
            buffer.Push(2);
            Assert.Throws<AssertionException>(() => buffer.Push(3));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Pop_Empty_Throws()
        {
            var buffer = new CircularBuffer<int>(2);
            Assert.Throws<AssertionException>(() => buffer.Pop());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Peek_Empty_Throws()
        {
            var buffer = new CircularBuffer<int>(2);
            Assert.Throws<AssertionException>(() => buffer.Peek());
        }

        // ==================== Stack: TryPush / TryPop / TryPeek ====================
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryPush_Full_ReturnsFalse()
        {
            var buffer = new CircularBuffer<int>(1);
            buffer.Push(1);
            Assert.IsFalse(buffer.TryPush(2));
            Assert.AreEqual(1, buffer.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryPush_Null_ReturnsFalse()
        {
            var buffer = new CircularBuffer<string>(2);
            Assert.IsFalse(buffer.TryPush(null));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryPop_Empty_ReturnsFalse()
        {
            var buffer = new CircularBuffer<int>(3);
            int item;
            Assert.IsFalse(buffer.TryPop(out item));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryPeek_Empty_ReturnsFalse()
        {
            var buffer = new CircularBuffer<int>(3);
            int item;
            Assert.IsFalse(buffer.TryPeek(out item));
        }

        // ==================== Indexer ====================
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Indexer_GetSet_WithinBounds()
        {
            var buffer = new CircularBuffer<string>(3);
            buffer.Enqueue("a");
            buffer.Enqueue("b");
            buffer.Enqueue("c");

            Assert.AreEqual("a", buffer[0]);
            Assert.AreEqual("b", buffer[1]);
            Assert.AreEqual("c", buffer[2]);

            buffer[1] = "X";
            Assert.AreEqual("X", buffer[1]);
            Assert.AreEqual("a", buffer[0]);
            Assert.AreEqual("c", buffer[2]);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Indexer_GetOutOfRange_Throws()
        {
            var buffer = new CircularBuffer<int>(2);
            buffer.Enqueue(1);
            Assert.Throws<AssertionException>(() => { var x = buffer[1]; }); // index 1 equals count
            Assert.Throws<AssertionException>(() => { var x = buffer[-1]; });
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Indexer_SetOutOfRange_Throws()
        {
            var buffer = new CircularBuffer<int>(2);
            buffer.Enqueue(1);
            Assert.Throws<AssertionException>(() => buffer[2] = 5);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Indexer_SetNull_Throws()
        {
            var buffer = new CircularBuffer<string>(2);
            buffer.Enqueue("ok");
            Assert.Throws<AssertionException>(() => buffer[0] = null);
        }

        // ==================== Clear ====================
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Clear_ResetsCountAndMakesEmpty()
        {
            var buffer = new CircularBuffer<int>(3);
            buffer.Enqueue(1);
            buffer.Enqueue(2);
            buffer.Clear();
            Assert.AreEqual(0, buffer.Count);
            Assert.IsTrue(buffer.IsEmpty);
            // After clear, enqueue again should start from fresh
            buffer.Enqueue(10);
            Assert.AreEqual(10, buffer.Dequeue());
        }

        // ==================== Contains ====================
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Contains_FindsExistingItem()
        {
            var buffer = new CircularBuffer<int>(3);
            buffer.Enqueue(5);
            buffer.Enqueue(10);
            Assert.IsTrue(buffer.Contains(5));
            Assert.IsTrue(buffer.Contains(10));
            Assert.IsFalse(buffer.Contains(99));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Contains_Null_ReturnsFalse()
        {
            var buffer = new CircularBuffer<string>(2);
            buffer.Enqueue("hello");
            Assert.IsFalse(buffer.Contains(null));
        }

        // ==================== ToArray ====================
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ToArray_ReturnsItemsInQueueOrder()
        {
            var buffer = new CircularBuffer<int>(4);
            buffer.Enqueue(1);
            buffer.Enqueue(2);
            buffer.Enqueue(3);
            var array = buffer.ToArray();
            Assert.AreEqual(new[] { 1, 2, 3 }, array);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ToArray_AfterOverflow_ReturnsRemainingItems()
        {
            var buffer = new CircularBuffer<int>(3);
            buffer.Enqueue(1);
            buffer.Enqueue(2);
            buffer.Enqueue(3);
            buffer.Enqueue(4); // overwrites 1
            var array = buffer.ToArray();
            Assert.AreEqual(new[] { 2, 3, 4 }, array);
        }

        // ==================== Enumeration ====================
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetEnumerator_Foreach_IteratesInOrder()
        {
            var buffer = new CircularBuffer<int>(3);
            buffer.Enqueue(10);
            buffer.Enqueue(20);
            buffer.Enqueue(30);
            var list = new System.Collections.Generic.List<int>();
            foreach (var item in buffer)
            {
                list.Add(item);
            }
            Assert.AreEqual(new[] { 10, 20, 30 }, list);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Enumerator_Reset_Works()
        {
            var buffer = new CircularBuffer<int>(2);
            buffer.Enqueue(1);
            buffer.Enqueue(2);
            var enumerator = buffer.GetEnumerator();
            Assert.IsTrue(enumerator.MoveNext());
            Assert.AreEqual(1, enumerator.Current);
            Assert.IsTrue(enumerator.MoveNext());
            Assert.AreEqual(2, enumerator.Current);
            enumerator.Reset();
            Assert.IsTrue(enumerator.MoveNext());
            Assert.AreEqual(1, enumerator.Current);
        }

        // ==================== Mixed operations edge cases ====================
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void QueueAfterStack_DifferentHeads()
        {
            // Using both queue and stack on the same buffer is undefined,
            // but we can demonstrate that they operate on same head/tail.
            // This is not recommended, just verifies internal consistency.
            var buffer = new CircularBuffer<int>(5);
            // Push two items as stack: [1,2] head at 2
            buffer.Push(1);
            buffer.Push(2);
            Assert.AreEqual(2, buffer.Peek());
            // Now enqueue as queue: will write at head (2) and increment head (3)
            buffer.Enqueue(3);
            // Dequeue reads from tail (0) -> should be 1?
            Assert.AreEqual(1, buffer.Dequeue()); // Stack bottom became queue front.
            // Pop from stack should return top (2? Wait after enqueue head=3, top is at index 2 which is 2)
            Assert.AreEqual(3, buffer.Pop());
            // Remaining item 3
            Assert.AreEqual(2, buffer.Dequeue());
        }
        
        #region 1. Enumerator: регрессия на ненулевой _tail

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Foreach_AfterOneDequeue_TailNonZero_IteratesAllRemainingItemsInOrder()
        {
            // Именно этот сценарий (_tail != 0 + foreach) не был покрыт исходными тестами.
            var buffer = new CircularBuffer<int>(3);
            buffer.Enqueue(1);
            buffer.Enqueue(2);
            buffer.Enqueue(3);
            buffer.Dequeue(); // убираем 1, _tail становится 1

            var list = new List<int>();
            foreach (var item in buffer)
                list.Add(item);

            CollectionAssert.AreEqual(new[] { 2, 3 }, list);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Foreach_AfterMultipleDequeues_IteratesCorrectly()
        {
            var buffer = new CircularBuffer<int>(5);
            for (var i = 1; i <= 5; i++)
                buffer.Enqueue(i);

            buffer.Dequeue();
            buffer.Dequeue();
            buffer.Dequeue(); // _tail == 3, осталось [4, 5]

            var list = new List<int>();
            foreach (var item in buffer)
                list.Add(item);

            CollectionAssert.AreEqual(new[] { 4, 5 }, list);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Foreach_AfterOverflow_TailAdvancedInternally_IteratesRemainingItems()
        {
            // Enqueue при переполнении сам сдвигает _tail - раньше это ломало последующий foreach.
            var buffer = new CircularBuffer<int>(3);
            buffer.Enqueue(1);
            buffer.Enqueue(2);
            buffer.Enqueue(3);
            buffer.Enqueue(4); // переполнение, вытесняет 1, _tail сдвигается

            var list = new List<int>();
            foreach (var item in buffer)
                list.Add(item);

            CollectionAssert.AreEqual(new[] { 2, 3, 4 }, list);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Foreach_WrappedAroundBuffer_MultipleOverflowsAndDequeues_MatchesToArray()
        {
            var buffer = new CircularBuffer<int>(4);
            for (var i = 1; i <= 10; i++)
                buffer.Enqueue(i); // много раз переполняется, _tail далеко не 0

            buffer.Dequeue(); // ещё и вручную сдвигаем

            var viaForeach = new List<int>();
            foreach (var item in buffer)
                viaForeach.Add(item);

            CollectionAssert.AreEqual(buffer.ToArray(), viaForeach);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Foreach_OnEmptyBuffer_YieldsNothing()
        {
            var buffer = new CircularBuffer<int>(3);
            var list = new List<int>();
            Assert.DoesNotThrow(() =>
            {
                foreach (var item in buffer)
                    list.Add(item);
            });
            Assert.AreEqual(0, list.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Foreach_OnEmptyBuffer_AfterDequeuesLeftTailNonZero_YieldsNothing()
        {
            var buffer = new CircularBuffer<int>(3);
            buffer.Enqueue(1);
            buffer.Enqueue(2);
            buffer.Dequeue();
            buffer.Dequeue(); // пусто, но _tail == 2, не 0

            var list = new List<int>();
            foreach (var item in buffer)
                list.Add(item);

            Assert.AreEqual(0, list.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Foreach_PureStackUsage_TailStaysZero_StillWorksAsControl()
        {
            // Контрольный тест: чистое использование как стека никогда не двигает _tail,
            // так что этот сценарий и раньше работал - проверяем, что фикс его не сломал.
            var buffer = new CircularBuffer<int>(3);
            buffer.Push(1);
            buffer.Push(2);
            buffer.Push(3);

            var list = new List<int>();
            foreach (var item in buffer)
                list.Add(item);

            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, list);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void GetEnumerator_CalledMultipleTimes_EachIsIndependentAndCorrect()
        {
            var buffer = new CircularBuffer<int>(3);
            buffer.Enqueue(1);
            buffer.Enqueue(2);
            buffer.Enqueue(3);
            buffer.Dequeue();

            var first = buffer.ToList();
            var second = buffer.ToList();

            CollectionAssert.AreEqual(new[] { 2, 3 }, first);
            CollectionAssert.AreEqual(new[] { 2, 3 }, second);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Enumerator_MoveNext_AfterEnd_KeepsReturningFalse()
        {
            var buffer = new CircularBuffer<int>(3);
            buffer.Enqueue(1);
            buffer.Enqueue(2);
            buffer.Dequeue();

            var e = buffer.GetEnumerator();
            Assert.IsTrue(e.MoveNext());
            Assert.AreEqual(2, e.Current);
            Assert.IsFalse(e.MoveNext());
            Assert.IsFalse(e.MoveNext()); // повторный вызов не должен падать/восстанавливаться
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Foreach_RandomizedOperations_AlwaysMatchesToArray()
        {
            var random = new Random(123);
            var buffer = new CircularBuffer<int>(7);
            var nextValue = 1;

            for (var op = 0; op < 500; op++)
            {
                if (buffer.IsEmpty || random.NextDouble() < 0.6)
                    buffer.Enqueue(nextValue++);
                else
                    buffer.Dequeue();

                var expected = buffer.ToArray();
                var actual = buffer.ToList();
                CollectionAssert.AreEqual(expected, actual, $"mismatch after op {op}");
            }
        }

        #endregion

        #region 2. Конструктор: безусловная проверка capacity (обновлённый тип исключения)

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Constructor_NegativeCapacity_ThrowsArgumentOutOfRangeException()
        {
            // ВАЖНО: тип исключения изменился с UnityEngine.Assertions.AssertionException
            // на System.ArgumentOutOfRangeException - старые тесты нужно обновить на этот вариант.
            Assert.Throws<ArgumentOutOfRangeException>(() => new CircularBuffer<int>(-1));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Constructor_ZeroCapacity_ThrowsArgumentOutOfRangeException()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new CircularBuffer<int>(0));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Constructor_PositiveCapacity_DoesNotThrow()
        {
            Assert.DoesNotThrow(() => new CircularBuffer<int>(1));
        }

        #endregion
    }
}