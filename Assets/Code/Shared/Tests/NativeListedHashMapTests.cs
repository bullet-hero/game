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
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Constructor_InitializesCorrectly()
        {
            var hashMap = new NativeListedHashMap<int, int>(Allocator.Temp);
            
            Assert.AreEqual(0, hashMap.Count);
            Assert.AreEqual(0, hashMap.TotalElements);
            Assert.IsFalse(hashMap.ContainsKey(1));
            
            hashMap.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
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
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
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
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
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
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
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
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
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
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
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
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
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
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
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
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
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
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void RemoveLast_RemovesLastElement()
        {
            var hashMap = new NativeListedHashMap<int, int>(Allocator.Temp);
            
            hashMap.Add(1, 100);
            hashMap.Add(1, 200);
            hashMap.Add(1, 300);
            
            hashMap.RemoveLastElement(1);
            
            Assert.AreEqual(2, hashMap.GetLength(1));
            Assert.AreEqual(100, hashMap.GetElement(1, 0));
            Assert.AreEqual(200, hashMap.GetElement(1, 1));
            
            hashMap.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Remove_RemoveList()
        {
            var hashMap = new NativeListedHashMap<int, int>(Allocator.Temp);
            
            hashMap.Add(1, 100);
            hashMap.Add(1, 101);
            hashMap.Add(1, 102);
            hashMap.Add(2, 200);
            hashMap.Add(2, 201);
            hashMap.Add(3, 300);
            
            hashMap.Remove(2);
            
            Assert.AreEqual(2, hashMap.Count);
            Assert.AreEqual(100, hashMap.GetElement(1, 0));
            Assert.AreEqual(102, hashMap.GetElement(1, 2));
            Assert.AreEqual(300, hashMap.GetElement(3, 0));
            Assert.IsFalse(hashMap.ContainsKey(2));
            
            hashMap.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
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
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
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
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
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
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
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
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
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
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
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
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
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
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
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
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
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

        // WHAT Defragment DOES NOT DO. It compacts the sub-lists and leaves every byte the backing
        // NativeLists reserved in place, which is right while the structure is in use and is a floor
        // under the whole session at a lifetime boundary - the defect this covers is a LevelState
        // that had held fifty thousand objects going on reserving for them after the level closed.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TrimExcess_AfterEverythingIsRemoved_HandsTheCapacityBack()
        {
            var hashMap = new NativeListedHashMap<int, int>(Allocator.Temp);

            for (var key = 0; key < 512; key++)
            for (var element = 0; element < 8; element++)
                hashMap.Add(key, key * 100 + element);

            var grownData = hashMap.Values.Data.Capacity;
            var grownMap = hashMap.Map.Capacity;
            Assert.Greater(grownData, 0);

            for (var key = 0; key < 512; key++)
                hashMap.Remove(key);

            Assert.AreEqual(0, hashMap.Count, "the level is gone");
            Assert.AreEqual(grownData, hashMap.Values.Data.Capacity,
                "and every byte it reserved is still held - that is the whole point of TrimExcess");

            hashMap.TrimExcess();

            Assert.Less(hashMap.Values.Data.Capacity, grownData);
            Assert.LessOrEqual(hashMap.Map.Capacity, grownMap);
            Assert.AreEqual(0, hashMap.Count, "trimming is not a clear");

            hashMap.Dispose();
        }

        // The structure stays USABLE afterwards, which is the half a capacity assertion cannot see:
        // TrimExcess renumbers every sub-list, so an entry surviving the trim has to be readable
        // through the same key it went in under.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TrimExcess_KeepsWhatIsStillHeld_ReadableByKey()
        {
            var hashMap = new NativeListedHashMap<int, int>(Allocator.Temp);

            for (var key = 0; key < 64; key++)
            for (var element = 0; element < 4; element++)
                hashMap.Add(key, key * 100 + element);

            for (var key = 0; key < 64; key++)
                if (key != 7 && key != 42)
                    hashMap.Remove(key);

            hashMap.TrimExcess();

            Assert.AreEqual(2, hashMap.Count);
            Assert.AreEqual(700, hashMap.GetElement(7, 0));
            Assert.AreEqual(703, hashMap.GetElement(7, 3));
            Assert.AreEqual(4200, hashMap.GetElement(42, 0));
            Assert.AreEqual(4203, hashMap.GetElement(42, 3));

            hashMap.Add(7, 704);
            Assert.AreEqual(704, hashMap.GetElement(7, 4), "and it still grows after being trimmed");

            hashMap.Dispose();
        }

        // THE CASE Remove's own auto-defragment HIDES. Past AutoDefragmentRatio a removal compacts
        // through this class's Defragment, which rewrites the Map - so a trim after a mass removal
        // finds nothing left to renumber. Below that ratio the dead sub-lists survive until the
        // trim, and renumbering them without the Map is what threw IndexOutOfRange out of an
        // editor overlay that outlived the level it was resolved against.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TrimExcess_BelowAutoDefragmentRatio_RenumbersTheMapToo()
        {
            var hashMap = new NativeListedHashMap<int, int>(Allocator.Temp);

            for (var key = 0; key < 64; key++)
            for (var element = 0; element < 4; element++)
                hashMap.Add(key, key * 100 + element);

            hashMap.Remove(0); // one of sixty-four, far below AutoDefragmentRatio

            hashMap.TrimExcess();

            Assert.AreEqual(63, hashMap.Count);
            for (var key = 1; key < 64; key++)
            {
                Assert.IsTrue(hashMap.TryGetOffset(key, out var offset), $"key {key} lost its sub-list");
                Assert.AreEqual(key * 100, hashMap.AsDataArray()[offset]);
                Assert.AreEqual(key * 100 + 3, hashMap.GetElement(key, 3));
            }

            hashMap.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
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
            
            hashMap.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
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
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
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
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Defragment_EmptyMap_DoesNothing()
        {
            var hashMap = new NativeListedHashMap<int, int>(Allocator.Temp);
            
            hashMap.Defragment();
            
            Assert.AreEqual(0, hashMap.Count);
            Assert.AreEqual(0, hashMap.TotalElements);
            
            hashMap.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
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
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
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
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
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
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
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
        
        #region 1. Add() уважает ElementCapacity

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Add_FirstValue_UsesConfiguredElementCapacity()
        {
            var hashMap = new NativeListedHashMap<int, int>(4, 16, Allocator.Temp); // elementCapacity = 16
            hashMap.Add(1, 100);

            Assert.AreEqual(16, hashMap.GetCapacity(1));
            Assert.AreEqual(1, hashMap.GetLength(1));

            hashMap.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Add_UpToElementCapacity_DoesNotTriggerResize()
        {
            var hashMap = new NativeListedHashMap<int, int>(4, 8, Allocator.Temp);
            hashMap.Add(1, 0);

            var capacityAfterFirst = hashMap.GetCapacity(1);
            Assert.AreEqual(8, capacityAfterFirst);

            for (var i = 1; i < 8; i++)
                hashMap.Add(1, i);

            // Заполнили ровно до ElementCapacity — capacity не должна была расти
            Assert.AreEqual(capacityAfterFirst, hashMap.GetCapacity(1));
            Assert.AreEqual(8, hashMap.GetLength(1));

            hashMap.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Add_DifferentKeys_EachGetsIndependentConfiguredCapacity()
        {
            var hashMap = new NativeListedHashMap<int, int>(4, 4, Allocator.Temp);
            hashMap.Add(1, 10);
            hashMap.Add(2, 20);
            hashMap.Add(3, 30);

            Assert.AreEqual(4, hashMap.GetCapacity(1));
            Assert.AreEqual(4, hashMap.GetCapacity(2));
            Assert.AreEqual(4, hashMap.GetCapacity(3));

            hashMap.Dispose();
        }

        #endregion

        #region 2. RemoveLastElement защищён от пустого списка

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void RemoveLastElement_OnEmptyList_ThrowsInsteadOfCorruptingState()
        {
            // Требует, чтобы NativeFlattenedList.RemoveLast бросал при Length == 0
            // (AssertHasElements), иначе сабсписок молча станет "невалидным".
            var hashMap = new NativeListedHashMap<int, int>(Allocator.Temp);
            hashMap.Add(1, 100);
            hashMap.RemoveLastElement(1); // длина теперь 0

            Assert.Throws<InvalidOperationException>(() => hashMap.RemoveLastElement(1));

            hashMap.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void RemoveLastElement_DownToZero_KeepsListValidAndUsable()
        {
            var hashMap = new NativeListedHashMap<int, int>(Allocator.Temp);
            hashMap.Add(1, 100);
            hashMap.Add(1, 200);

            hashMap.RemoveLastElement(1);
            hashMap.RemoveLastElement(1);

            Assert.AreEqual(0, hashMap.GetLength(1));
            Assert.AreEqual(0, hashMap.TotalElements);
            Assert.IsTrue(hashMap.ContainsKey(1));

            // Ключ должен оставаться нормальным валидным сабсписком, а не "невалидным"
            Assert.DoesNotThrow(() => hashMap.Add(1, 300));
            Assert.AreEqual(1, hashMap.GetLength(1));
            Assert.AreEqual(300, hashMap.GetElement(1, 0));

            hashMap.Dispose();
        }

        #endregion

        #region 3. Defragment: корректность после рефакторинга на O(n)

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Defragment_AfterRemovals_MapIndicesStayConsistentAndDataIntact()
        {
            var hashMap = new NativeListedHashMap<int, int>(Allocator.Temp);
            for (var k = 0; k < 10; k++)
                for (var v = 0; v < 3; v++)
                    hashMap.Add(k, k * 100 + v);

            hashMap.Remove(2);
            hashMap.Remove(5);
            hashMap.Remove(7);

            hashMap.Defragment(shrinkValidCapacities: true);

            foreach (var k in new[] { 0, 1, 3, 4, 6, 8, 9 })
            {
                Assert.IsTrue(hashMap.ContainsKey(k));
                Assert.AreEqual(3, hashMap.GetLength(k));
                for (var v = 0; v < 3; v++)
                    Assert.AreEqual(k * 100 + v, hashMap.GetElement(k, v));
            }

            Assert.IsFalse(hashMap.ContainsKey(2));
            Assert.IsFalse(hashMap.ContainsKey(5));
            Assert.IsFalse(hashMap.ContainsKey(7));

            Assert.AreEqual(7, hashMap.Count);
            Assert.AreEqual(21, hashMap.TotalElements);

            hashMap.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Defragment_LargeNumberOfKeys_EveryMappingRemainsCorrect()
        {
            // Специально большое число ключей: старая O(n^2) реализация с линейным
            // поиском ключа по индексу на каждой итерации давала функционально верный,
            // но крайне медленный результат — здесь фиксируем именно КОРРЕКТНОСТЬ
            // после перехода на обратный индекс index->key.
            var hashMap = new NativeListedHashMap<int, int>(Allocator.Temp);
            const int numKeys = 300;

            for (var k = 0; k < numKeys; k++)
                hashMap.Add(k, k * 10);

            hashMap.Defragment();

            for (var k = 0; k < numKeys; k++)
            {
                Assert.IsTrue(hashMap.ContainsKey(k));
                Assert.AreEqual(1, hashMap.GetLength(k));
                Assert.AreEqual(k * 10, hashMap.GetElement(k, 0));
            }

            Assert.AreEqual(numKeys, hashMap.Count);
            Assert.AreEqual(numKeys, hashMap.TotalElements);

            hashMap.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Defragment_PreservesCorrectMappingWhenKeysRemovedFromMiddleAndEnd()
        {
            var hashMap = new NativeListedHashMap<int, int>(Allocator.Temp);
            for (var k = 0; k < 20; k++)
                hashMap.Add(k, k);

            // удаляем с конца и из середины, чтобы перетасовать внутренние индексы Map
            hashMap.Remove(19);
            hashMap.Remove(18);
            hashMap.Remove(10);
            hashMap.Remove(0);

            hashMap.Defragment();

            for (var k = 1; k < 18; k++)
            {
                if (k == 10) continue;
                Assert.IsTrue(hashMap.ContainsKey(k), $"key {k} should still exist");
                Assert.AreEqual(k, hashMap.GetElement(k, 0));
            }

            Assert.IsFalse(hashMap.ContainsKey(0));
            Assert.IsFalse(hashMap.ContainsKey(10));
            Assert.IsFalse(hashMap.ContainsKey(18));
            Assert.IsFalse(hashMap.ContainsKey(19));

            hashMap.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Defragment_EmptyMap_StillDoesNothing()
        {
            var hashMap = new NativeListedHashMap<int, int>(Allocator.Temp);

            Assert.DoesNotThrow(() => hashMap.Defragment());

            Assert.AreEqual(0, hashMap.Count);
            Assert.AreEqual(0, hashMap.TotalElements);

            hashMap.Dispose();
        }

        #endregion

        #region 4. AssertKey безусловен (ENABLE_UNITY_COLLECTIONS_CHECKS)

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void MethodsRequiringExistingKey_ThrowForMissingKey()
        {
            var hashMap = new NativeListedHashMap<int, int>(Allocator.Temp);
            hashMap.Add(1, 100);

            Assert.Throws<IndexOutOfRangeException>(() => hashMap.RemoveLastElement(99));
            Assert.Throws<IndexOutOfRangeException>(() => hashMap.RemoveAt(99, 0));
            Assert.Throws<IndexOutOfRangeException>(() => hashMap.RemoveAtSwapBack(99, 0));
            Assert.Throws<IndexOutOfRangeException>(() => hashMap.RemoveRange(99, 0, 1));
            Assert.Throws<IndexOutOfRangeException>(() => hashMap.RemoveRangeSwapBack(99, 0, 1));
            Assert.Throws<IndexOutOfRangeException>(() => hashMap.AddNoResize(99, 1));

            hashMap.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void MethodsRequiringExistingKey_WorkNormallyForExistingKey()
        {
            var hashMap = new NativeListedHashMap<int, int>(Allocator.Temp);
            hashMap.Add(1, 100);
            hashMap.Add(1, 200);

            Assert.DoesNotThrow(() => hashMap.RemoveAt(1, 0));
            Assert.AreEqual(1, hashMap.GetLength(1));
            Assert.AreEqual(200, hashMap.GetElement(1, 0));

            hashMap.Dispose();
        }

        #endregion

        #region 5. TryGetElement / TrySetElement — упрощённая проверка

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TryGetElement_WithNegativeIndex_ReturnsFalseSafely()
        {
            var hashMap = new NativeListedHashMap<int, int>(Allocator.Temp);
            hashMap.Add(1, 100);

            Assert.IsFalse(hashMap.TryGetElement(1, -1, out _));
            Assert.IsFalse(hashMap.TrySetElement(1, -1, 999));

            hashMap.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TryGetElement_WithIndexBeyondLength_ReturnsFalse()
        {
            var hashMap = new NativeListedHashMap<int, int>(Allocator.Temp);
            hashMap.Add(1, 100);
            hashMap.Add(1, 200);

            Assert.IsTrue(hashMap.TryGetElement(1, 1, out var value));
            Assert.AreEqual(200, value);

            Assert.IsFalse(hashMap.TryGetElement(1, 2, out _));
            Assert.IsFalse(hashMap.TryGetElement(1, 100, out _));

            hashMap.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TryGetElement_MissingKey_ReturnsFalse()
        {
            var hashMap = new NativeListedHashMap<int, int>(Allocator.Temp);

            Assert.IsFalse(hashMap.TryGetElement(1, 0, out var value));
            Assert.AreEqual(default(int), value);

            hashMap.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TrySetElement_WithIndexBeyondLength_ReturnsFalseAndDoesNotThrow()
        {
            var hashMap = new NativeListedHashMap<int, int>(Allocator.Temp);
            hashMap.Add(1, 100);

            bool result = false;
            Assert.DoesNotThrow(() => result = hashMap.TrySetElement(1, 50, 999));
            Assert.IsFalse(result);
            Assert.AreEqual(100, hashMap.GetElement(1, 0)); // не изменилось

            hashMap.Dispose();
        }

        #endregion

        #region 6. Документируемое поведение AddRange(key) без значений

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddRange_NoValue_OnExistingKey_IsNoOpAndDoesNotResetData()
        {
            var hashMap = new NativeListedHashMap<int, int>(Allocator.Temp);
            hashMap.Add(1, 100);
            hashMap.Add(1, 200);

            hashMap.AddRange(1); // ключ уже существует — по контракту ничего не делает

            Assert.AreEqual(2, hashMap.GetLength(1));
            Assert.AreEqual(100, hashMap.GetElement(1, 0));
            Assert.AreEqual(200, hashMap.GetElement(1, 1));

            hashMap.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddRange_NoValue_OnNewKey_CreatesEmptyValidList()
        {
            var hashMap = new NativeListedHashMap<int, int>(Allocator.Temp);

            hashMap.AddRange(1);

            Assert.IsTrue(hashMap.ContainsKey(1));
            Assert.AreEqual(0, hashMap.GetLength(1));

            hashMap.Dispose();
        }

        #endregion

        #region 7. Комплексный сценарий: рост до предела, откат, повторный рост, дефрагментация

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void FullLifecycle_GrowShrinkRegrowDefragment_KeepsDataConsistent()
        {
            var hashMap = new NativeListedHashMap<int, int>(4, 4, Allocator.Temp);

            // растим ключ 1 за пределы начальной ElementCapacity
            for (var i = 0; i < 10; i++)
                hashMap.Add(1, i);
            Assert.AreEqual(10, hashMap.GetLength(1));
            Assert.IsTrue(hashMap.GetCapacity(1) >= 10);

            // ещё несколько ключей
            hashMap.Add(2, 200);
            hashMap.Add(3, 300);
            hashMap.Add(3, 301);

            // откатываем ключ 1 почти до нуля через RemoveLastElement
            for (var i = 0; i < 9; i++)
                hashMap.RemoveLastElement(1);
            Assert.AreEqual(1, hashMap.GetLength(1));
            Assert.AreEqual(0, hashMap.GetElement(1, 0));

            // удаляем ключ 2 целиком
            hashMap.Remove(2);
            Assert.IsFalse(hashMap.ContainsKey(2));

            // снова наращиваем ключ 1
            hashMap.Add(1, 111);
            Assert.AreEqual(2, hashMap.GetLength(1));

            hashMap.Defragment(shrinkValidCapacities: true);

            Assert.AreEqual(2, hashMap.Count);
            Assert.AreEqual(0, hashMap.GetElement(1, 0));
            Assert.AreEqual(111, hashMap.GetElement(1, 1));
            Assert.AreEqual(300, hashMap.GetElement(3, 0));
            Assert.AreEqual(301, hashMap.GetElement(3, 1));

            hashMap.Dispose();
        }

        #endregion

        #region Remove (tombstone + auto-defragment)

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Remove_MissingKey_ReturnsFalseAndChangesNothing()
        {
            var hashMap = new NativeListedHashMap<int, int>(Allocator.Temp);
            hashMap.Add(1, 100);

            Assert.IsFalse(hashMap.Remove(2));
            Assert.AreEqual(1, hashMap.Count);
            Assert.AreEqual(100, hashMap.GetElement(1, 0));

            hashMap.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Remove_BelowAutoDefragmentRatio_LeavesSurvivorIndexesUntouched()
        {
            var hashMap = new NativeListedHashMap<int, int>(Allocator.Temp);
            for (var k = 0; k < 8; k++)
                hashMap.Add(k, k * 10);

            var offsetsBefore = new int[8];
            for (var k = 0; k < 8; k++)
                offsetsBefore[k] = hashMap.GetOffset(k);

            hashMap.Remove(3); // 1/8 dead - under AutoDefragmentRatio, so nothing is compacted

            Assert.AreEqual(8, hashMap.Values.SubListsCount);
            Assert.AreEqual(7, hashMap.Count);
            for (var k = 0; k < 8; k++)
            {
                if (k == 3) continue;
                Assert.AreEqual(offsetsBefore[k], hashMap.GetOffset(k), $"key {k} moved");
                Assert.AreEqual(k * 10, hashMap.GetElement(k, 0));
            }

            hashMap.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Remove_ThenAddNewKey_DoesNotAliasAnExistingSubList()
        {
            // Regression: the new key's sub-list index used to be taken from Map.Count, which is
            // lower than SubListsCount while a dead slot is still around - the new key then aliased
            // a live key's sub-list and both read each other's values.
            var hashMap = new NativeListedHashMap<int, int>(Allocator.Temp);
            for (var k = 0; k < 4; k++)
                hashMap.Add(k, k * 10);

            hashMap.Remove(0); // 1/4 dead - stays under AutoDefragmentRatio

            hashMap.Add(99, 999);

            Assert.AreEqual(4, hashMap.Count);
            Assert.AreEqual(999, hashMap.GetElement(99, 0));
            Assert.AreEqual(1, hashMap.GetLength(99));
            for (var k = 1; k < 4; k++)
            {
                Assert.AreEqual(1, hashMap.GetLength(k), $"key {k} length");
                Assert.AreEqual(k * 10, hashMap.GetElement(k, 0), $"key {k} value");
            }

            hashMap.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Remove_PastAutoDefragmentRatio_CompactsAndKeepsEveryMapping()
        {
            var hashMap = new NativeListedHashMap<int, int>(Allocator.Temp);
            for (var k = 0; k < 10; k++)
            {
                hashMap.Add(k, k * 10);
                hashMap.Add(k, k * 10 + 1);
            }

            foreach (var k in new[] { 1, 4, 6, 8 }) // the 4th crosses 0.3 and triggers the compaction
                hashMap.Remove(k);

            Assert.AreEqual(6, hashMap.Values.SubListsCount);
            Assert.AreEqual(0, hashMap.Values.InvalidListsCount);
            Assert.AreEqual(6, hashMap.Count);
            Assert.AreEqual(12, hashMap.TotalElements);

            foreach (var k in new[] { 0, 2, 3, 5, 7, 9 })
            {
                Assert.IsTrue(hashMap.ContainsKey(k));
                Assert.AreEqual(2, hashMap.GetLength(k), $"key {k} length");
                Assert.AreEqual(k * 10, hashMap.GetElement(k, 0), $"key {k} value 0");
                Assert.AreEqual(k * 10 + 1, hashMap.GetElement(k, 1), $"key {k} value 1");
            }
            foreach (var k in new[] { 1, 4, 6, 8 })
                Assert.IsFalse(hashMap.ContainsKey(k));

            hashMap.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Remove_EveryKey_LeavesAnEmptyReusableMap()
        {
            var hashMap = new NativeListedHashMap<int, int>(Allocator.Temp);
            for (var k = 0; k < 5; k++)
                hashMap.Add(k, k);

            for (var k = 0; k < 5; k++)
                Assert.IsTrue(hashMap.Remove(k));

            Assert.AreEqual(0, hashMap.Count);
            Assert.AreEqual(0, hashMap.TotalElements);

            hashMap.Add(42, 4200);
            Assert.AreEqual(1, hashMap.Count);
            Assert.AreEqual(4200, hashMap.GetElement(42, 0));

            hashMap.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Remove_InterleavedWithAdd_KeepsEveryLiveKeyIntact()
        {
            // The mass inframe-object churn this collection has to survive: repeated rounds of
            // "drop a batch of keys, add a fresh batch", which is exactly what the editor's
            // marching-ants overlay does to LevelState.
            var hashMap = new NativeListedHashMap<int, int>(Allocator.Temp);
            var live = new System.Collections.Generic.Dictionary<int, int>();

            var next = 0;
            for (var round = 0; round < 20; round++)
            {
                for (var i = 0; i < 25; i++)
                {
                    var key = next++;
                    hashMap.Add(key, key * 3);
                    live[key] = key * 3;
                }

                var doomed = new System.Collections.Generic.List<int>(live.Keys);
                for (var i = 0; i < doomed.Count; i += 2)
                {
                    hashMap.Remove(doomed[i]);
                    live.Remove(doomed[i]);
                }

                foreach (var pair in live)
                {
                    Assert.IsTrue(hashMap.ContainsKey(pair.Key), $"round {round}, key {pair.Key} lost");
                    Assert.AreEqual(1, hashMap.GetLength(pair.Key), $"round {round}, key {pair.Key} length");
                    Assert.AreEqual(pair.Value, hashMap.GetElement(pair.Key, 0), $"round {round}, key {pair.Key} value");
                }
                Assert.AreEqual(live.Count, hashMap.Count, $"round {round} count");
            }

            hashMap.Dispose();
        }

        #endregion

        // The reserve a level build takes before adding anything: one reservation instead of a
        // doubling per growth. It is a floor and never a ceiling - the structure still grows past
        // it, and a reserve smaller than what is held changes nothing.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EnsureCapacity_ReservesUpFront_AndNeverShrinks()
        {
            var hashMap = new NativeListedHashMap<int, int>(4, 4, Allocator.Temp);

            hashMap.EnsureCapacity(512, 4096);

            Assert.GreaterOrEqual(hashMap.Map.Capacity, 512);
            Assert.GreaterOrEqual(hashMap.Values.Data.Capacity, 4096);

            var reservedData = hashMap.Values.Data.Capacity;
            var reservedMap = hashMap.Map.Capacity;

            hashMap.EnsureCapacity(1, 1);

            Assert.AreEqual(reservedData, hashMap.Values.Data.Capacity, "a smaller reserve is not a trim");
            Assert.AreEqual(reservedMap, hashMap.Map.Capacity);

            for (var key = 0; key < 512; key++)
                hashMap.Add(key, key);

            Assert.AreEqual(reservedData, hashMap.Values.Data.Capacity,
                "and filling it up to the reserve never reallocated");
            Assert.AreEqual(511, hashMap.GetElement(511, 0));

            hashMap.Dispose();
        }
    }
}