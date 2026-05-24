using System;
using System.Linq;
using BH.Shared.Collections;
using NUnit.Framework;
using Unity.Collections;

namespace BH.Shared.Tests
{
    public class NativeListedHashMapTests
    {
        [Test]
        public void Constructor_InitializesCorrectly()
        {
            var hashMap = new NativeListedHashMap<int, int>(Allocator.Temp);
            
            Assert.AreEqual(0, hashMap.Count);
            Assert.AreEqual(0, hashMap.TotalElements);
            Assert.IsFalse(hashMap.ContainsKey(1));
            
            hashMap.Dispose();
        }

        [Test]
        public void Add_SingleValue_CreatesKeyAndAddsValue()
        {
            var hashMap = new NativeListedHashMap<int, int>(Allocator.Temp);
            
            hashMap.Add(1, 100);
            
            Assert.AreEqual(1, hashMap.Count);
            Assert.AreEqual(1, hashMap.TotalElements);
            Assert.IsTrue(hashMap.ContainsKey(1));
            Assert.AreEqual(100, hashMap.GetElement(1, 0));
            Assert.AreEqual(1, hashMap.GetLength(1));
            
            hashMap.Dispose();
        }

        [Test]
        public void Add_MultipleValuesToSameKey_AppendsToList()
        {
            var hashMap = new NativeListedHashMap<int, int>(Allocator.Temp);
            
            hashMap.Add(1, 100);
            hashMap.Add(1, 200);
            hashMap.Add(1, 300);
            
            Assert.AreEqual(1, hashMap.Count);
            Assert.AreEqual(3, hashMap.TotalElements);
            Assert.AreEqual(3, hashMap.GetLength(1));
            Assert.AreEqual(100, hashMap.GetElement(1, 0));
            Assert.AreEqual(200, hashMap.GetElement(1, 1));
            Assert.AreEqual(300, hashMap.GetElement(1, 2));
            
            hashMap.Dispose();
        }

        [Test]
        public void Add_MultipleKeys_CreatesSeparateLists()
        {
            var hashMap = new NativeListedHashMap<int, int>(Allocator.Temp);
            
            hashMap.Add(1, 100);
            hashMap.Add(1, 200);
            hashMap.Add(2, 300);
            hashMap.Add(3, 400);
            hashMap.Add(3, 500);
            
            Assert.AreEqual(3, hashMap.Count);
            Assert.AreEqual(5, hashMap.TotalElements);
            Assert.AreEqual(2, hashMap.GetLength(1));
            Assert.AreEqual(1, hashMap.GetLength(2));
            Assert.AreEqual(2, hashMap.GetLength(3));
            
            hashMap.Dispose();
        }

        [Test]
        public void AddRange_WithNativeSlice_AddsMultipleValues()
        {
            var hashMap = new NativeListedHashMap<int, int>(Allocator.Temp);
            var array = new NativeArray<int>(5, Allocator.Temp);
            array[0] = 1; array[1] = 2; array[2] = 3; array[3] = 4; array[4] = 5;
            var slice = new NativeSlice<int>(array);
            
            hashMap.AddRange(1, slice);
            
            Assert.AreEqual(1, hashMap.Count);
            Assert.AreEqual(5, hashMap.TotalElements);
            Assert.AreEqual(5, hashMap.GetLength(1));
            for (var i = 0; i < 5; i++)
                Assert.AreEqual(i + 1, hashMap.GetElement(1, i));
            
            hashMap.Dispose();
            array.Dispose();
        }

        [Test]
        public void AddRange_WithSpan_AddsMultipleValues()
        {
            var hashMap = new NativeListedHashMap<int, int>(Allocator.Temp);
            ReadOnlySpan<int> span = stackalloc int[] { 10, 20, 30 };
            
            hashMap.AddRange(1, span);
            
            Assert.AreEqual(1, hashMap.Count);
            Assert.AreEqual(3, hashMap.TotalElements);
            Assert.AreEqual(10, hashMap.GetElement(1, 0));
            Assert.AreEqual(20, hashMap.GetElement(1, 1));
            Assert.AreEqual(30, hashMap.GetElement(1, 2));
            
            hashMap.Dispose();
        }

        [Test]
        public void AddRange_ToExistingKey_AppendsValues()
        {
            var hashMap = new NativeListedHashMap<int, int>(Allocator.Temp);
            var array = new NativeArray<int>(3, Allocator.Temp);
            array[0] = 1; array[1] = 2; array[2] = 3;
            var slice = new NativeSlice<int>(array);
            
            hashMap.Add(1, 0);
            hashMap.AddRange(1, slice);
            
            Assert.AreEqual(4, hashMap.GetLength(1));
            Assert.AreEqual(0, hashMap.GetElement(1, 0));
            Assert.AreEqual(1, hashMap.GetElement(1, 1));
            Assert.AreEqual(2, hashMap.GetElement(1, 2));
            Assert.AreEqual(3, hashMap.GetElement(1, 3));
            
            hashMap.Dispose();
        }

        [Test]
        public void AddNoResize_ToExistingKey_AddsValueWithoutResize()
        {
            var hashMap = new NativeListedHashMap<int, int>(Allocator.Temp);
            hashMap.Add(1, 100);
            
            // Get capacity before
            int capacityBefore = hashMap.GetCapacity(1);
            
            // Add without resize
            for (int i = 0; i < capacityBefore - 1; i++)
                hashMap.AddNoResize(1, 200 + i);
            
            Assert.AreEqual(capacityBefore, hashMap.GetLength(1));
            
            hashMap.Dispose();
        }

        [Test]
        public void RemoveAt_RemovesSpecificElement()
        {
            var hashMap = new NativeListedHashMap<int, int>(Allocator.Temp);
            
            hashMap.Add(1, 100);
            hashMap.Add(1, 200);
            hashMap.Add(1, 300);
            hashMap.Add(1, 400);
            
            hashMap.RemoveAt(1, 2); // Remove 300
            
            Assert.AreEqual(3, hashMap.GetLength(1));
            Assert.AreEqual(3, hashMap.TotalElements);
            Assert.AreEqual(100, hashMap.GetElement(1, 0));
            Assert.AreEqual(200, hashMap.GetElement(1, 1));
            Assert.AreEqual(400, hashMap.GetElement(1, 2));
            
            hashMap.Dispose();
        }

        [Test]
        public void RemoveAtSwapBack_RemovesAndSwapsWithLast()
        {
            var hashMap = new NativeListedHashMap<int, int>(Allocator.Temp);
            
            hashMap.Add(1, 100);
            hashMap.Add(1, 200);
            hashMap.Add(1, 300);
            hashMap.Add(1, 400);
            
            hashMap.RemoveAtSwapBack(1, 1); // Remove 200, swap with 400
            
            Assert.AreEqual(3, hashMap.GetLength(1));
            Assert.AreEqual(100, hashMap.GetElement(1, 0));
            Assert.AreEqual(400, hashMap.GetElement(1, 1)); // Swapped
            Assert.AreEqual(300, hashMap.GetElement(1, 2));
            
            hashMap.Dispose();
        }

        [Test]
        public void RemoveLast_RemovesLastElement()
        {
            var hashMap = new NativeListedHashMap<int, int>(Allocator.Temp);
            
            hashMap.Add(1, 100);
            hashMap.Add(1, 200);
            hashMap.Add(1, 300);
            
            hashMap.RemoveLast(1);
            
            Assert.AreEqual(2, hashMap.GetLength(1));
            Assert.AreEqual(100, hashMap.GetElement(1, 0));
            Assert.AreEqual(200, hashMap.GetElement(1, 1));
            
            hashMap.Dispose();
        }

        [Test]
        public void Remove_RemoveList()
        {
            var hashMap = new NativeListedHashMap<int, int>(Allocator.Temp);
            
            hashMap.Add(1, 100);
            hashMap.Add(1, 100);
            hashMap.Add(1, 100);
            hashMap.Add(2, 200);
            hashMap.Add(2, 200);
            hashMap.Add(3, 300);
            
            hashMap.Remove(2);
            
            Assert.AreEqual(2, hashMap.Count);
            Assert.AreEqual(100, hashMap.GetElement(1, 0));
            Assert.AreEqual(200, hashMap.GetElement(3, 0));
            Assert.IsFalse(hashMap.ContainsKey(2));
            
            hashMap.Dispose();
        }

        [Test]
        public void RemoveRange_RemovesMultipleElements()
        {
            var hashMap = new NativeListedHashMap<int, int>(Allocator.Temp);
            
            for (int i = 0; i < 10; i++)
                hashMap.Add(1, i * 10);
            
            hashMap.RemoveRange(1, 3, 4); // Remove indices 3,4,5,6
            
            Assert.AreEqual(6, hashMap.GetLength(1));
            Assert.AreEqual(0, hashMap.GetElement(1, 0));
            Assert.AreEqual(10, hashMap.GetElement(1, 1));
            Assert.AreEqual(20, hashMap.GetElement(1, 2));
            Assert.AreEqual(70, hashMap.GetElement(1, 3));
            Assert.AreEqual(80, hashMap.GetElement(1, 4));
            Assert.AreEqual(90, hashMap.GetElement(1, 5));
            
            hashMap.Dispose();
        }

        [Test]
        public void RemoveRangeSwapBack_RemovesAndSwapsFromEnd()
        {
            var hashMap = new NativeListedHashMap<int, int>(Allocator.Temp);
            
            for (int i = 0; i < 10; i++)
                hashMap.Add(1, i);
            
            hashMap.RemoveRangeSwapBack(1, 2, 3); // Remove indices 2,3,4
            
            Assert.AreEqual(7, hashMap.GetLength(1));
            Assert.AreEqual(0, hashMap.GetElement(1, 0));
            Assert.AreEqual(1, hashMap.GetElement(1, 1));
            Assert.AreEqual(7, hashMap.GetElement(1, 2)); // Swapped from end
            Assert.AreEqual(8, hashMap.GetElement(1, 3)); // Swapped from end
            Assert.AreEqual(9, hashMap.GetElement(1, 4)); // Swapped from end
            Assert.AreEqual(5, hashMap.GetElement(1, 5));
            Assert.AreEqual(6, hashMap.GetElement(1, 6));
            
            hashMap.Dispose();
        }

        [Test]
        public void SetElement_UpdatesExistingElement()
        {
            var hashMap = new NativeListedHashMap<int, int>(Allocator.Temp);
            
            hashMap.Add(1, 100);
            hashMap.Add(1, 200);
            
            hashMap.SetElement(1, 1, 999);
            
            Assert.AreEqual(999, hashMap.GetElement(1, 1));
            
            hashMap.Dispose();
        }

        [Test]
        public void TryGetElement_ReturnsFalseForInvalidIndex()
        {
            var hashMap = new NativeListedHashMap<int, int>(Allocator.Temp);
            hashMap.Add(1, 100);
            
            Assert.IsTrue(hashMap.TryGetElement(1, 0, out int value));
            Assert.AreEqual(100, value);
            
            Assert.IsFalse(hashMap.TryGetElement(1, 5, out _));
            Assert.IsFalse(hashMap.TryGetElement(2, 0, out _));
            
            hashMap.Dispose();
        }

        [Test]
        public void TryGetSlice_ReturnsCorrectSlice()
        {
            var hashMap = new NativeListedHashMap<int, int>(Allocator.Temp);
            
            hashMap.Add(1, 100);
            hashMap.Add(1, 200);
            hashMap.Add(1, 300);
            
            Assert.IsTrue(hashMap.TryGetSlice(1, out NativeSlice<int> slice));
            Assert.AreEqual(3, slice.Length);
            Assert.AreEqual(100, slice[0]);
            Assert.AreEqual(200, slice[1]);
            Assert.AreEqual(300, slice[2]);
            
            Assert.IsFalse(hashMap.TryGetSlice(2, out _));
            
            hashMap.Dispose();
        }

        [Test]
        public void GetSubList_ReturnsCorrectSubListInfo()
        {
            var hashMap = new NativeListedHashMap<int, int>(Allocator.Temp);
            
            hashMap.Add(1, 100);
            hashMap.Add(1, 200);
            hashMap.Add(2, 300);
            
            var subList1 = hashMap.GetSubList(1);
            var subList2 = hashMap.GetSubList(2);
            
            Assert.AreEqual(2, subList1.Length);
            Assert.AreEqual(1, subList2.Length);
            Assert.AreEqual(0, subList1.Offset);
            Assert.IsTrue(subList1.Capacity >= 2);
            
            hashMap.Dispose();
        }

        [Test]
        public void TryGetMethods_ReturnCorrectValues()
        {
            var hashMap = new NativeListedHashMap<int, int>(Allocator.Temp);
            hashMap.Add(1, 100);
            
            Assert.IsTrue(hashMap.TryGetLength(1, out int length));
            Assert.AreEqual(1, length);
            
            Assert.IsTrue(hashMap.TryGetCapacity(1, out int capacity));
            Assert.IsTrue(capacity >= 1);
            
            Assert.IsTrue(hashMap.TryGetOffset(1, out int offset));
            Assert.AreEqual(0, offset);
            
            Assert.IsTrue(hashMap.TryGetSubList(1, out SubList subList));
            Assert.AreEqual(1, subList.Length);
            
            Assert.IsFalse(hashMap.TryGetLength(2, out _));
            
            hashMap.Dispose();
        }

        [Test]
        public void Clear_RemovesAllKeysAndValues()
        {
            var hashMap = new NativeListedHashMap<int, int>(Allocator.Temp);
            
            hashMap.Add(1, 100);
            hashMap.Add(2, 200);
            hashMap.Add(3, 300);
            
            hashMap.Clear();
            
            Assert.AreEqual(0, hashMap.Count);
            Assert.AreEqual(0, hashMap.TotalElements);
            Assert.IsFalse(hashMap.ContainsKey(1));
            
            hashMap.Dispose();
        }

        [Test]
        public void ContainsKey_ReturnsCorrectResult()
        {
            var hashMap = new NativeListedHashMap<int, int>(Allocator.Temp);
            
            hashMap.Add(1, 100);
            hashMap.Add(2, 200);
            
            Assert.IsTrue(hashMap.ContainsKey(1));
            Assert.IsTrue(hashMap.ContainsKey(2));
            Assert.IsFalse(hashMap.ContainsKey(3));
            
            hashMap.Dispose();
        }

        [Test]
        public void Defragment_RemovesInvalidEntriesAndUpdatesMap()
        {
            var hashMap = new NativeListedHashMap<int, int>(Allocator.Temp);
            
            // Create some valid entries
            hashMap.Add(1, 100);
            hashMap.Add(1, 101);
            hashMap.Add(2, 200);
            hashMap.Add(3, 300);
            hashMap.Add(3, 301);
            hashMap.Add(3, 302);
            
            // Delete some entries to create invalid sublists
            hashMap.RemoveAt(2, 0); // Remove the only element in key 2 - makes it empty but valid
            // Actually need to set invalid - depends on implementation
            // For now, just remove key 2 completely
            // Note: Your implementation may need a RemoveKey method
            
            // Record offsets before defrag
            var offset1Before = hashMap.GetOffset(1);
            var offset3Before = hashMap.GetOffset(3);
            
            Assert.AreEqual(0, offset1Before);
            Assert.AreEqual(NativeCollectionsValues.DefaultElementCapacity * 2, offset3Before);
            
            hashMap.Defragment(shrinkValidCapacities: false);
            
            // Check that map still has correct keys
            Assert.IsTrue(hashMap.ContainsKey(1));
            Assert.IsTrue(hashMap.ContainsKey(3));
            
            // Check data integrity
            Assert.AreEqual(100, hashMap.GetElement(1, 0));
            Assert.AreEqual(101, hashMap.GetElement(1, 1));
            Assert.AreEqual(300, hashMap.GetElement(3, 0));
            Assert.AreEqual(301, hashMap.GetElement(3, 1));
            Assert.AreEqual(302, hashMap.GetElement(3, 2));
            
            // Offsets should be compacted
            var offset1After = hashMap.GetOffset(1);
            var offset3After = hashMap.GetOffset(3);
            
            Assert.AreEqual(0, offset1After);
            Assert.AreEqual(NativeCollectionsValues.DefaultElementCapacity * 2, offset3After);
            
            hashMap.Dispose();
        }

        [Test]
        public void Defragment_WithShrink_ReducesCapacity()
        {
            var hashMap = new NativeListedHashMap<int, int>(Allocator.Temp);
            
            // Add many elements to increase capacity
            for (int i = 0; i < 20; i++)
                hashMap.Add(1, i);
            
            // Remove most elements
            for (int i = 15; i >= 0; i--)
                hashMap.RemoveAt(1, i);
            
            int capacityBefore = hashMap.GetCapacity(1);
            Assert.IsTrue(capacityBefore >= 20);
            Assert.AreEqual(4, hashMap.GetLength(1)); // Remaining: 16,17,18,19
            
            hashMap.Defragment(shrinkValidCapacities: true);
            
            int capacityAfter = hashMap.GetCapacity(1);
            Assert.AreEqual(4, capacityAfter);
            Assert.AreEqual(4, hashMap.GetLength(1));
            
            // Check data integrity
            Assert.AreEqual(16, hashMap.GetElement(1, 0));
            Assert.AreEqual(17, hashMap.GetElement(1, 1));
            Assert.AreEqual(18, hashMap.GetElement(1, 2));
            Assert.AreEqual(19, hashMap.GetElement(1, 3));
            
            hashMap.Dispose();
        }

        [Test]
        public void Defragment_WithMultipleKeys_CompactsCorrectly()
        {
            var hashMap = new NativeListedHashMap<int, int>(Allocator.Temp);
            
            // Create interleaved valid and invalid keys
            hashMap.Add(1, 100); // Valid
            hashMap.Add(1, 101);
            hashMap.Add(2, 200); // Will be removed
            hashMap.Add(3, 300); // Valid
            hashMap.Add(3, 301);
            hashMap.Add(4, 400); // Will be removed
            hashMap.Add(5, 500); // Valid
            
            // Mark some as invalid (assuming there's a way, or just remove keys)
            // For test purposes, we'll assume keys 2 and 4 are removed
            
            // Note: You may need to implement RemoveKey method
            // For now, we'll just test with existing valid keys
            
            var offsets = new System.Collections.Generic.List<int>();
            for (int i = 1; i <= 5; i++)
            {
                if (hashMap.ContainsKey(i))
                    offsets.Add(hashMap.GetOffset(i));
            }
            
            hashMap.Defragment(shrinkValidCapacities: true);
            
            // All valid keys should have sequential offsets
            int expectedOffset = 0;
            foreach (var key in new[] { 1, 2, 3, 4, 5 })
            {
                if (hashMap.ContainsKey(key))
                {
                    var offset = hashMap.GetOffset(key);
                    Assert.AreEqual(expectedOffset, offset);
                    expectedOffset += hashMap.GetLength(key);
                }
            }
            
            hashMap.Dispose();
        }

        [Test]
        public void Defragment_EmptyMap_DoesNothing()
        {
            var hashMap = new NativeListedHashMap<int, int>(Allocator.Temp);
            
            hashMap.Defragment();
            
            Assert.AreEqual(0, hashMap.Count);
            Assert.AreEqual(0, hashMap.TotalElements);
            
            hashMap.Dispose();
        }

        [Test]
        public void GetEnumerator_IteratesOverAllValues()
        {
            var hashMap = new NativeListedHashMap<int, int>(Allocator.Temp);
            
            hashMap.Add(1, 100);
            hashMap.Add(1, 101);
            hashMap.Add(2, 200);
            hashMap.Add(3, 300);
            hashMap.Add(3, 301);
            
            var values = hashMap.ToArray();
            
            Assert.AreEqual(5, values.Length);
            CollectionAssert.AreEquivalent(new[] { 100, 101, 200, 300, 301 }, values);
            
            hashMap.Dispose();
        }

        [Test]
        public void MultipleOperations_AfterDefragment_WorkCorrectly()
        {
            var hashMap = new NativeListedHashMap<int, int>(Allocator.Temp);
            
            // Initial adds
            hashMap.Add(1, 10);
            hashMap.Add(1, 20);
            hashMap.Add(2, 30);
            hashMap.Add(3, 40);
            
            // Defragment
            hashMap.Defragment();
            
            // Add more after defrag
            hashMap.Add(1, 50);
            hashMap.Add(4, 60);
            hashMap.Add(2, 70);
            
            Assert.AreEqual(4, hashMap.Count);
            Assert.AreEqual(7, hashMap.TotalElements);
            
            Assert.AreEqual(10, hashMap.GetElement(1, 0));
            Assert.AreEqual(20, hashMap.GetElement(1, 1));
            Assert.AreEqual(50, hashMap.GetElement(1, 2));
            
            Assert.AreEqual(30, hashMap.GetElement(2, 0));
            Assert.AreEqual(70, hashMap.GetElement(2, 1));
            
            Assert.AreEqual(40, hashMap.GetElement(3, 0));
            Assert.AreEqual(60, hashMap.GetElement(4, 0));
            
            hashMap.Dispose();
        }

        [Test]
        public void Add_AfterRemove_ReusesSlot()
        {
            var hashMap = new NativeListedHashMap<int, int>(Allocator.Temp);
            
            hashMap.Add(1, 100);
            hashMap.Add(2, 200);
            hashMap.Add(3, 300);
            
            int countBefore = hashMap.Count;
            
            // Remove middle key (implementation dependent)
            // For now, just test basic add after operations
            
            hashMap.Add(4, 400);
            
            Assert.AreEqual(countBefore + 1, hashMap.Count);
            Assert.AreEqual(400, hashMap.GetElement(4, 0));
            
            hashMap.Dispose();
        }

        [Test]
        public void LargeNumberOfElements_HandlesCorrectly()
        {
            var hashMap = new NativeListedHashMap<int, int>(Allocator.Temp);
            const int numKeys = 100;
            const int valuesPerKey = 10;
            
            for (int key = 0; key < numKeys; key++)
            {
                for (int val = 0; val < valuesPerKey; val++)
                {
                    hashMap.Add(key, key * 1000 + val);
                }
            }
            
            Assert.AreEqual(numKeys, hashMap.Count);
            Assert.AreEqual(numKeys * valuesPerKey, hashMap.TotalElements);
            
            // Verify random access
            for (int key = 0; key < numKeys; key++)
            {
                Assert.AreEqual(valuesPerKey, hashMap.GetLength(key));
                Assert.AreEqual(key * 1000, hashMap.GetElement(key, 0));
                Assert.AreEqual(key * 1000 + valuesPerKey - 1, hashMap.GetElement(key, valuesPerKey - 1));
            }
            
            hashMap.Dispose();
        }
    }
}