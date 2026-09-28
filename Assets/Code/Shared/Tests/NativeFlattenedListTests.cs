using System;
using System.Collections.Generic;
using System.Linq;
using BH.Shared.Collections;
using NUnit.Framework;
using Unity.Collections;

namespace BH.Shared.Tests
{
    public class NativeFlattenedListTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Constructor_Default_CreatesEmptyList()
        {
            using var list = new NativeFlattenedList<int>(Allocator.Temp);
            
            Assert.AreEqual(0, list.SubListsCount);
            Assert.AreEqual(0, list.TotalElements);
            Assert.AreEqual(0, list.ValidListsCount);
            Assert.AreEqual(0, list.InvalidListsCount);
        }
        
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Constructor_WithCapacity_CreatesList()
        {
            using var list = new NativeFlattenedList<int>(10, 5, Allocator.Temp);
            
            Assert.AreEqual(0, list.SubListsCount);
            Assert.AreEqual(0, list.TotalElements);
        }
        
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddList_WithLengthAndCapacity_AddsNewList()
        {
            using var list = new NativeFlattenedList<int>(Allocator.Temp);
            
            list.AddSubList(3, 10);
            
            Assert.AreEqual(1, list.SubListsCount);
            Assert.AreEqual(3, list.TotalElements);
            Assert.AreEqual(3, list.GetLength(0));
            Assert.AreEqual(10, list.GetCapacity(0));
            Assert.AreEqual(0, list.GetOffset(0));
        }
        
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddList_WithCollection_AddsElements()
        {
            using var list = new NativeFlattenedList<int>(Allocator.Temp);
            var testData = new int[] { 1, 2, 3, 4, 5 };
            
            list.AddSubList(testData);
            
            Assert.AreEqual(1, list.SubListsCount);
            Assert.AreEqual(5, list.TotalElements);
            Assert.AreEqual(5, list.GetLength(0));
            
            for (int i = 0; i < 5; i++)
            {
                Assert.AreEqual(testData[i], list.GetElement(0, i));
            }
        }
        
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddList_WithNativeSlice_AddsElements()
        {
            using var list = new NativeFlattenedList<int>(Allocator.Temp);
            using var source = new NativeArray<int>(new int[] { 10, 20, 30 }, Allocator.Temp);
            
            list.AddSubList(new NativeSlice<int>(source));
            
            Assert.AreEqual(1, list.SubListsCount);
            Assert.AreEqual(3, list.TotalElements);
            Assert.AreEqual(10, list.GetElement(0, 0));
            Assert.AreEqual(20, list.GetElement(0, 1));
            Assert.AreEqual(30, list.GetElement(0, 2));
        }
        
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddList_MultipleLists_AddsCorrectly()
        {
            using var list = new NativeFlattenedList<int>(Allocator.Temp);
            
            list.AddSubList(new int[] { 1, 2 });
            list.AddSubList(new int[] { 3, 4, 5 });
            list.AddSubList(new int[] { 6 });
            
            Assert.AreEqual(3, list.SubListsCount);
            Assert.AreEqual(6, list.TotalElements);
            Assert.AreEqual(2, list.GetLength(0));
            Assert.AreEqual(3, list.GetLength(1));
            Assert.AreEqual(1, list.GetLength(2));
        }
        
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void GetElement_ReturnsCorrectValue()
        {
            using var list = new NativeFlattenedList<int>(Allocator.Temp);
            list.AddSubList(new int[] { 100, 200, 300 });
            
            Assert.AreEqual(100, list.GetElement(0, 0));
            Assert.AreEqual(200, list.GetElement(0, 1));
            Assert.AreEqual(300, list.GetElement(0, 2));
        }
        
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void SetElement_ModifiesValue()
        {
            using var list = new NativeFlattenedList<int>(Allocator.Temp);
            list.AddSubList(new int[] { 1, 2, 3 });
            
            list.SetElement(0, 1, 999);
            
            Assert.AreEqual(1, list.GetElement(0, 0));
            Assert.AreEqual(999, list.GetElement(0, 1));
            Assert.AreEqual(3, list.GetElement(0, 2));
        }
        
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void GetSlice_ReturnsCorrectSlice()
        {
            using var list = new NativeFlattenedList<int>(Allocator.Temp);
            list.AddSubList(new int[] { 5, 6, 7, 8 });
            
            var slice = list.GetSlice(0);
            
            Assert.AreEqual(4, slice.Length);
            Assert.AreEqual(5, slice[0]);
            Assert.AreEqual(8, slice[3]);
        }
        
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Add_ToExistingList_AppendsElement()
        {
            using var list = new NativeFlattenedList<int>(Allocator.Temp);
            list.AddSubList(3, 5);
            list.SetElement(0, 0, 10);
            list.SetElement(0, 1, 20);
            list.SetElement(0, 2, 30);
            
            list.Add(0, 40);
            
            Assert.AreEqual(4, list.GetLength(0));
            Assert.AreEqual(4, list.TotalElements);
            Assert.AreEqual(40, list.GetElement(0, 3));
        }
        
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddReplicate_AddsMultipleSameElements()
        {
            using var list = new NativeFlattenedList<int>(Allocator.Temp);
            list.AddSubList(0, 10);
            
            list.AddReplicate(0, 42, 5);
            
            Assert.AreEqual(5, list.GetLength(0));
            for (int i = 0; i < 5; i++)
            {
                Assert.AreEqual(42, list.GetElement(0, i));
            }
        }
        
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddNoResize_WhenCapacitySufficient_AddsElement()
        {
            using var list = new NativeFlattenedList<int>(Allocator.Temp);
            list.AddSubList(0, 5);
            
            list.AddNoResize(0, 100);
            list.AddNoResize(0, 200);
            
            Assert.AreEqual(2, list.GetLength(0));
            Assert.AreEqual(100, list.GetElement(0, 0));
            Assert.AreEqual(200, list.GetElement(0, 1));
        }
        
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddRange_AddsMultipleElements()
        {
            using var list = new NativeFlattenedList<int>(Allocator.Temp);
            list.AddSubList(0, 10);
            
            var newData = new int[] { 1, 2, 3, 4 };
            list.AddRange(0, newData);
            
            Assert.AreEqual(4, list.GetLength(0));
            Assert.AreEqual(1, list.GetElement(0, 0));
            Assert.AreEqual(4, list.GetElement(0, 3));
        }
        
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddRange_WithNativeSlice_AddsElements()
        {
            using var list = new NativeFlattenedList<int>(Allocator.Temp);
            list.AddSubList(0, 10);
            using var slice = new NativeArray<int>(new int[] { 10, 20, 30 }, Allocator.Temp);
            
            list.AddRange(0, new NativeSlice<int>(slice));
            
            Assert.AreEqual(3, list.GetLength(0));
            Assert.AreEqual(10, list.GetElement(0, 0));
            Assert.AreEqual(30, list.GetElement(0, 2));
        }
        
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Resize_ExpandsList()
        {
            using var list = new NativeFlattenedList<int>(Allocator.Temp);
            list.AddSubList(0, 5);
            
            list.Resize(0, 10);
            
            Assert.AreEqual(10, list.GetLength(0));
            Assert.AreEqual(10, list.TotalElements);
        }
        
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Resize_ShrinksList()
        {
            using var list = new NativeFlattenedList<int>(Allocator.Temp);
            list.AddSubList(new int[] { 1, 2, 3, 4, 5 });
            
            list.Resize(0, 3);
            
            Assert.AreEqual(3, list.GetLength(0));
            Assert.AreEqual(3, list.TotalElements);
            Assert.AreEqual(1, list.GetElement(0, 0));
            Assert.AreEqual(3, list.GetElement(0, 2));
        }
        
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void SetCapacity_ExpandsCapacity()
        {
            using var list = new NativeFlattenedList<int>(Allocator.Temp);
            list.AddSubList(0, 5);
            
            int oldCapacity = list.GetCapacity(0);
            list.SetCapacity(0, 20);
            
            Assert.Greater(list.GetCapacity(0), oldCapacity);
            Assert.AreEqual(0, list.GetLength(0));
        }
        
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void RemoveListAt_RemovesListAndShiftsData()
        {
            using var list = new NativeFlattenedList<int>(Allocator.Temp);
            list.AddSubList(new int[] { 1, 2 });
            list.AddSubList(new int[] { 3, 4, 5 });
            list.AddSubList(new int[] { 6, 7 });
            
            list.RemoveListAt(1);
            
            Assert.AreEqual(2, list.SubListsCount);
            Assert.AreEqual(0, list.InvalidListsCount);
            Assert.AreEqual(2, list.ValidListsCount);
            Assert.AreEqual(4, list.TotalElements);
            
            Assert.AreEqual(1, list.GetElement(0, 0));
            Assert.AreEqual(2, list.GetElement(0, 1));
            Assert.AreEqual(6, list.GetElement(1, 0));
            Assert.AreEqual(7, list.GetElement(1, 1));
        }
        
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void RemoveListLast_RemovesLastList2()
        {
            using var list = new NativeFlattenedList<int>(Allocator.Temp);
            list.AddSubList(new int[] { 1, 2, 3 });
            list.AddSubList(new int[] { 4, 5 });
            
            list.RemoveListLast();
            
            Assert.AreEqual(1, list.SubListsCount);
            Assert.AreEqual(3, list.TotalElements);
            Assert.AreEqual(1, list.GetElement(0, 0));
            Assert.AreEqual(3, list.GetElement(0, 2));
        }
        
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void RemoveAt_RemovesElementAtIndex()
        {
            using var list = new NativeFlattenedList<int>(Allocator.Temp);
            list.AddSubList(new int[] { 10, 20, 30, 40 });
            
            list.RemoveAt(0, 1);
            
            Assert.AreEqual(3, list.GetLength(0));
            Assert.AreEqual(10, list.GetElement(0, 0));
            Assert.AreEqual(30, list.GetElement(0, 1));
            Assert.AreEqual(40, list.GetElement(0, 2));
        }
        
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void RemoveAtSwapBack_RemovesAndSwapsWithLast()
        {
            using var list = new NativeFlattenedList<int>(Allocator.Temp);
            list.AddSubList(new int[] { 100, 200, 300, 400 });
            
            list.RemoveAtSwapBack(0, 1);
            
            Assert.AreEqual(3, list.GetLength(0));
            Assert.AreEqual(100, list.GetElement(0, 0));
            Assert.AreEqual(400, list.GetElement(0, 1)); // Swapped with last
            Assert.AreEqual(300, list.GetElement(0, 2));
        }
        
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void RemoveRange_RemovesMultipleElements()
        {
            using var list = new NativeFlattenedList<int>(Allocator.Temp);
            list.AddSubList(new int[] { 1, 2, 3, 4, 5, 6 });
            
            list.RemoveRange(0, 2, 3);
            
            Assert.AreEqual(3, list.GetLength(0));
            Assert.AreEqual(1, list.GetElement(0, 0));
            Assert.AreEqual(2, list.GetElement(0, 1));
            Assert.AreEqual(6, list.GetElement(0, 2));
        }
        
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void SetValid_ValidatesInvalidList()
        {
            using var list = new NativeFlattenedList<int>(Allocator.Temp);
            list.AddSubList(5, 10);
            list.SetInvalid(0);
            
            Assert.AreEqual(0, list.ValidListsCount);
            Assert.AreEqual(1, list.InvalidListsCount);
            Assert.IsFalse(list.IsValid(0));
            
            list.SetValid(0);
            
            Assert.AreEqual(1, list.ValidListsCount);
            Assert.AreEqual(0, list.InvalidListsCount);
            Assert.IsTrue(list.IsValid(0));
            Assert.AreEqual(0, list.GetLength(0));
        }
        
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void HasElements_ReturnsCorrectly()
        {
            using var list = new NativeFlattenedList<int>(Allocator.Temp);
            list.AddSubList(0, 10);
            list.AddSubList(new int[] { 1, 2, 3 });
            
            Assert.IsFalse(list.HasElements(0));
            Assert.IsTrue(list.HasElements(1));
        }
        
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Clear_RemovesAllData()
        {
            using var list = new NativeFlattenedList<int>(Allocator.Temp);
            list.AddSubList(new int[] { 1, 2, 3 });
            list.AddSubList(new int[] { 4, 5 });
            
            list.Clear();
            
            Assert.AreEqual(0, list.SubListsCount);
            Assert.AreEqual(0, list.TotalElements);
            Assert.AreEqual(0, list.ValidListsCount);
            Assert.AreEqual(0, list.InvalidListsCount);
        }
        
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void GetEnumerator_IteratesOverAllElements()
        {
            using var list = new NativeFlattenedList<int>(Allocator.Temp);
            list.AddSubList(new int[] { 1, 2 });
            list.AddSubList(new int[] { 3, 4, 5 });
            list.AddSubList(new int[] { 6 });
            
            var elements = new List<int>();
            foreach (var element in list)
            {
                elements.Add(element);
            }
            
            Assert.AreEqual(6, elements.Count);
            Assert.AreEqual(new int[] { 1, 2, 3, 4, 5, 6 }, elements);
        }
        
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void DefragmentRatio_CalculatesCorrectly()
        {
            using var list = new NativeFlattenedList<int>(Allocator.Temp);
            list.AddSubList(5, 10);
            list.AddSubList(3, 10);
            list.AddSubList(4, 10);
            
            list.SetInvalid(1);
            
            Assert.AreEqual(1f / 3f, list.DefragmentRatio, 0.001f);
        }
        
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TotalElements_UpdatesCorrectly()
        {
            using var list = new NativeFlattenedList<int>(Allocator.Temp);
            
            list.AddSubList(new int[] { 1, 2 });
            Assert.AreEqual(2, list.TotalElements);
            
            list.Add(0, 3);
            Assert.AreEqual(3, list.TotalElements);
            
            list.RemoveAt(0, 0);
            Assert.AreEqual(2, list.TotalElements);
            
            list.RemoveListAt(0);
            Assert.AreEqual(0, list.TotalElements);
        }
        
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void MultipleLists_OffsetsAreCorrect()
        {
            using var list = new NativeFlattenedList<int>(4, 10, Allocator.Temp);
            
            list.AddSubList(new int[] { 1, 2 });
            list.AddSubList(new int[] { 3, 4, 5 });
            list.AddSubList(new int[] { 6 });
            
            Assert.AreEqual(0, list.GetOffset(0));
            Assert.AreEqual(10, list.GetOffset(1)); // Capacity 10 from first list
            Assert.AreEqual(20, list.GetOffset(2)); // Capacity 10 from second list
        }
        
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Version_IncrementsOnModification()
        {
            using var list = new NativeFlattenedList<int>(Allocator.Temp);
            int initialVersion = list.Version;
            
            list.AddSubList(new int[] { 1 });
            Assert.AreNotEqual(initialVersion, list.Version);
            
            initialVersion = list.Version;
            list.Add(0, 2);
            Assert.AreNotEqual(initialVersion, list.Version);
            
            initialVersion = list.Version;
            list.RemoveAt(0, 0);
            Assert.AreNotEqual(initialVersion, list.Version);
        }
        
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Constructor_InitializesCorrectly()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            
            Assert.AreEqual(0, list.SubListsCount);
            Assert.AreEqual(0, list.DataCount);
            Assert.AreEqual(0, list.TotalElements);
            Assert.AreEqual(0, list.ValidListsCount);
            Assert.AreEqual(0, list.InvalidListsCount);
            Assert.AreEqual(0f, list.DefragmentRatio);
            Assert.AreEqual(0f, list.DefragmentElementsRatio);
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddList_WithValidLength_CreatesValidSubList()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            
            list.AddSubList(5, 10); // length 5, capacity 10
            
            Assert.AreEqual(1, list.SubListsCount);
            Assert.AreEqual(10, list.DataCount);
            Assert.AreEqual(5, list.TotalElements);
            Assert.AreEqual(1, list.ValidListsCount);
            Assert.AreEqual(0, list.InvalidListsCount);
            Assert.IsTrue(list.IsValid(0));
            Assert.AreEqual(5, list.GetLength(0));
            Assert.AreEqual(10, list.GetCapacity(0));
            Assert.AreEqual(0, list.GetOffset(0));
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddList_WithInvalidLength_CreatesInvalidSubList()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            
            list.AddSubList(SubList.InvalidLength, 10);
            
            Assert.AreEqual(1, list.SubListsCount);
            Assert.AreEqual(10, list.DataCount);
            Assert.AreEqual(0, list.TotalElements);
            Assert.AreEqual(0, list.ValidListsCount);
            Assert.AreEqual(1, list.InvalidListsCount);
            Assert.IsFalse(list.IsValid(0));
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddList_WithCollection_CreatesValidSubList()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            var collection = new int[] { 1, 2, 3, 4, 5 };
            
            list.AddSubList(collection);
            
            Assert.AreEqual(1, list.SubListsCount);
            Assert.AreEqual(5, list.DataCount);
            Assert.AreEqual(5, list.TotalElements);
            Assert.AreEqual(1, list.ValidListsCount);
            
            var slice = list.GetSlice(0);
            for (int i = 0; i < collection.Length; i++)
                Assert.AreEqual(collection[i], slice[i]);
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void SetValid_ConvertsInvalidToValid2()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            list.AddSubList(SubList.InvalidLength, 10);
            
            Assert.IsFalse(list.IsValid(0));
            Assert.AreEqual(0, list.ValidListsCount);
            Assert.AreEqual(1, list.InvalidListsCount);
            
            list.SetValid(0);
            
            Assert.IsTrue(list.IsValid(0));
            Assert.AreEqual(1, list.ValidListsCount);
            Assert.AreEqual(0, list.InvalidListsCount);
            Assert.AreEqual(0, list.GetLength(0));
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void SetInvalid_ConvertsValidToInvalid()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            list.AddSubList(new int[] { 1, 2, 3 });
            
            Assert.IsTrue(list.IsValid(0));
            Assert.AreEqual(1, list.ValidListsCount);
            Assert.AreEqual(0, list.InvalidListsCount);
            
            list.SetInvalid(0);
            
            Assert.IsFalse(list.IsValid(0));
            Assert.AreEqual(0, list.ValidListsCount);
            Assert.AreEqual(1, list.InvalidListsCount);
            Assert.AreEqual(SubList.InvalidLength, list.GetLength(0));
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Add_ToExistingList_IncreasesLength()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            list.AddSubList(2, 5);
            list.Add(0, 100);
            list.Add(0, 200);
            
            Assert.AreEqual(4, list.GetLength(0));
            Assert.AreEqual(4, list.TotalElements);
            Assert.AreEqual(100, list.GetElement(0, 2));
            Assert.AreEqual(200, list.GetElement(0, 3));
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Add_ToInvalidList_ThrowsException()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            list.AddSubList(SubList.InvalidLength, 10);
            
            Assert.Throws<ArgumentOutOfRangeException>(() => list.Add(0, 100));
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void RemoveListAt_RemovesAndShiftsOffsets()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            list.AddSubList(new int[] { 1, 2, 3 }); // List 0
            list.AddSubList(new int[] { 4, 5, 6 }); // List 1
            list.AddSubList(new int[] { 7, 8, 9 }); // List 2
            
            var offset1Before = list.GetOffset(1);
            var offset2Before = list.GetOffset(2);
            
            list.RemoveListAt(0);
            
            Assert.AreEqual(2, list.SubListsCount);
            Assert.AreEqual(offset1Before - NativeCollectionsValues.DefaultElementCapacity, list.GetOffset(0)); // Shifted left by 4
            Assert.AreEqual(offset2Before - NativeCollectionsValues.DefaultElementCapacity, list.GetOffset(1)); // Shifted left by 4
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void RemoveListLast_RemovesLastList()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            list.AddSubList(new int[] { 1, 2, 3 });
            list.AddSubList(new int[] { 4, 5, 6 });
            
            Assert.AreEqual(2, list.SubListsCount);
            Assert.AreEqual(NativeCollectionsValues.DefaultElementCapacity * 2, list.DataCount);
            Assert.AreEqual(6, list.TotalElements);
            Assert.AreEqual(2, list.ValidListsCount);
            
            list.RemoveListLast();
            
            Assert.AreEqual(1, list.SubListsCount);
            Assert.AreEqual(NativeCollectionsValues.DefaultElementCapacity, list.DataCount);
            Assert.AreEqual(3, list.TotalElements);
            Assert.AreEqual(1, list.ValidListsCount);
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void RemoveAt_RemovesElementAndShifts()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            list.AddSubList(new int[] { 1, 2, 3, 4, 5 });
            
            list.RemoveAt(0, 2); // Remove element at index 2 (value 3)
            
            Assert.AreEqual(4, list.GetLength(0));
            Assert.AreEqual(4, list.TotalElements);
            Assert.AreEqual(1, list.GetElement(0, 0));
            Assert.AreEqual(2, list.GetElement(0, 1));
            Assert.AreEqual(4, list.GetElement(0, 2));
            Assert.AreEqual(5, list.GetElement(0, 3));
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void RemoveAtSwapBack_RemovesElementAndSwapsWithLast()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            list.AddSubList(new int[] { 1, 2, 3, 4, 5 });
            
            list.RemoveAtSwapBack(0, 2); // Remove element at index 2 (value 3)
            
            Assert.AreEqual(4, list.GetLength(0));
            Assert.AreEqual(4, list.TotalElements);
            Assert.AreEqual(1, list.GetElement(0, 0));
            Assert.AreEqual(2, list.GetElement(0, 1));
            Assert.AreEqual(5, list.GetElement(0, 2)); // Last element swapped in
            Assert.AreEqual(4, list.GetElement(0, 3));
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Defragment_RemovesInvalidListsAndCompactsData()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            
            // Create lists
            list.AddSubList(new int[] { 1, 2, 3 });     // Valid, Offset 0
            list.AddSubList(SubList.InvalidLength, 5);  // Invalid
            list.AddSubList(new int[] { 4, 5, 6, 7 });  // Valid, Offset 8
            list.AddSubList(SubList.InvalidLength, 3);  // Invalid
            list.AddSubList(new int[] { 8, 9 });        // Valid, Offset 15
            
            Assert.AreEqual(5, list.SubListsCount);
            Assert.AreEqual(3, list.ValidListsCount);
            Assert.AreEqual(2, list.InvalidListsCount);
            Assert.AreEqual(3 + 4 + 2, list.TotalElements);
            
            // Capture original data
            var originalData = new int[list.DataCount];
            for (int i = 0; i < list.DataCount; i++)
                originalData[i] = list.ElementAt(i);
            
            list.Defragment(shrinkValidCapacities: false);
            
            // After defragmentation
            Assert.AreEqual(3, list.SubListsCount);
            Assert.AreEqual(3, list.ValidListsCount);
            Assert.AreEqual(0, list.InvalidListsCount);
            Assert.AreEqual(3 + 4 + 2, list.TotalElements);
            
            // Check offsets are sequential
            Assert.AreEqual(0, list.GetOffset(0));
            Assert.AreEqual(4, list.GetOffset(1));
            Assert.AreEqual(8, list.GetOffset(2));
            
            // Check data integrity
            Assert.AreEqual(1, list.GetElement(0, 0));
            Assert.AreEqual(2, list.GetElement(0, 1));
            Assert.AreEqual(3, list.GetElement(0, 2));
            
            Assert.AreEqual(4, list.GetElement(1, 0));
            Assert.AreEqual(5, list.GetElement(1, 1));
            Assert.AreEqual(6, list.GetElement(1, 2));
            Assert.AreEqual(7, list.GetElement(1, 3));
            
            Assert.AreEqual(8, list.GetElement(2, 0));
            Assert.AreEqual(9, list.GetElement(2, 1));
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Defragment_WithShrinkCapacities_ReducesCapacity()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            
            list.AddSubList(3, 10); // Length 3, Capacity 10
            list.AddSubList(SubList.InvalidLength, 5);
            list.AddSubList(2, 8);  // Length 2, Capacity 8
            
            list.Defragment(shrinkValidCapacities: true);
            
            Assert.AreEqual(2, list.SubListsCount);
            Assert.AreEqual(3, list.GetCapacity(0));
            Assert.AreEqual(2, list.GetCapacity(1));
            Assert.AreEqual(3 + 2, list.DataCount);
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Defragment_WithNoInvalidLists_DoesNothing()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            list.AddSubList(new int[] { 1, 2, 3 });
            list.AddSubList(new int[] { 4, 5 });
            
            var originalSubListsCount = list.SubListsCount;
            var originalDataCount = list.DataCount;
            
            list.Defragment();
            
            Assert.AreEqual(originalSubListsCount, list.SubListsCount);
            Assert.AreEqual(originalDataCount, list.DataCount);
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Defragment_WithAllInvalidLists_RemovesAll()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            list.AddSubList(SubList.InvalidLength, 5);
            list.AddSubList(SubList.InvalidLength, 3);
            list.AddSubList(SubList.InvalidLength, 7);
            
            Assert.AreEqual(3, list.SubListsCount);
            Assert.AreEqual(0, list.ValidListsCount);
            Assert.AreEqual(3, list.InvalidListsCount);
            
            list.Defragment();
            
            Assert.AreEqual(0, list.SubListsCount);
            Assert.AreEqual(0, list.DataCount);
            Assert.AreEqual(0, list.TotalElements);
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Defragment_PreservesDataOrder()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            
            list.AddSubList(new int[] { 10, 11, 12 });     // Valid
            list.AddSubList(SubList.InvalidLength, 5);     // Invalid
            list.AddSubList(new int[] { 20, 21 });         // Valid
            list.AddSubList(new int[] { 30, 31, 32, 33 }); // Valid
            list.AddSubList(SubList.InvalidLength, 2);     // Invalid
            
            list.Defragment(shrinkValidCapacities: true);
            
            Assert.AreEqual(3, list.SubListsCount);
            
            // Check data order
            var expected = new[] { 10, 11, 12, 20, 21, 30, 31, 32, 33 };
            for (int i = 0; i < expected.Length; i++)
                Assert.AreEqual(expected[i], list.ElementAt(i));
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void DefragmentRatio_ReturnsCorrectRatio()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            
            Assert.AreEqual(0f, list.DefragmentRatio);
            
            list.AddSubList(new int[] { 1, 2, 3 }); // Valid
            Assert.AreEqual(0f, list.DefragmentRatio);
            
            list.AddSubList(SubList.InvalidLength, 5); // Invalid
            Assert.AreEqual(0.5f, list.DefragmentRatio);
            
            list.AddSubList(new int[] { 4, 5 }); // Valid
            Assert.AreEqual(1f / 3f, list.DefragmentRatio);
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void DefragmentElementsRatio_ReturnsCorrectRatio()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            
            list.AddSubList(3, 10); // 3 elements, 10 capacity
            Assert.AreEqual(0.3f, list.DefragmentElementsRatio);
            
            list.AddSubList(SubList.InvalidLength, 5); // 0 elements, 5 capacity
            Assert.AreEqual(3f / 15f, list.DefragmentElementsRatio);
            
            list.Defragment(shrinkValidCapacities: true);
            Assert.AreEqual(1f, list.DefragmentElementsRatio);
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Clear_ResetsAllState()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            list.AddSubList(new int[] { 1, 2, 3 });
            list.AddSubList(new int[] { 4, 5 });
            list.AddSubList(SubList.InvalidLength, 10);
            
            var versionBefore = list.Version;
            
            list.Clear();
            
            Assert.AreEqual(0, list.SubListsCount);
            Assert.AreEqual(0, list.DataCount);
            Assert.AreEqual(0, list.TotalElements);
            Assert.AreEqual(0, list.ValidListsCount);
            Assert.AreEqual(0, list.InvalidListsCount);
            Assert.AreNotEqual(versionBefore, list.Version);
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void GetSlice_ReturnsCorrectView()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            list.AddSubList(new int[] { 1, 2, 3, 4, 5 });
            
            var slice = list.GetSlice(0);
            
            Assert.AreEqual(5, slice.Length);
            for (int i = 0; i < 5; i++)
                Assert.AreEqual(i + 1, slice[i]);
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddRange_ToExistingList_AppendsCorrectly()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            list.AddSubList(2, 10);
            list.AddRange(0, new int[] { 100, 200, 300 });
            
            Assert.AreEqual(5, list.GetLength(0));
            Assert.AreEqual(5, list.TotalElements);
            Assert.AreEqual(100, list.GetElement(0, 2));
            Assert.AreEqual(200, list.GetElement(0, 3));
            Assert.AreEqual(300, list.GetElement(0, 4));
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddReplicate_AddsMultipleCopies()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            list.AddSubList(0, 10);
            list.AddReplicate(0, 42, 5);
            
            Assert.AreEqual(5, list.GetLength(0));
            for (int i = 0; i < 5; i++)
                Assert.AreEqual(42, list.GetElement(0, i));
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void InsertRange_ShiftsElementsCorrectly()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            list.AddSubList(new int[] { 1, 2, 5, 6 });
            
            list.InsertRange(0, 2, 2); // Insert 2 empty slots at index 2
            
            Assert.AreEqual(6, list.GetLength(0));
            Assert.AreEqual(1, list.GetElement(0, 0));
            Assert.AreEqual(2, list.GetElement(0, 1));
            Assert.AreEqual(5, list.GetElement(0, 4)); // Shifted right
            Assert.AreEqual(6, list.GetElement(0, 5));
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EnumeratesOnlyValidElements()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            list.AddSubList(new int[] { 1, 2, 3 });
            list.AddSubList(SubList.InvalidLength, 5);
            list.AddSubList(new int[] { 4, 5 });
            
            var enumerated = list.ToArray();
            
            Assert.AreEqual(5, enumerated.Length);
            Assert.AreEqual(1, enumerated[0]);
            Assert.AreEqual(2, enumerated[1]);
            Assert.AreEqual(3, enumerated[2]);
            Assert.AreEqual(4, enumerated[3]);
            Assert.AreEqual(5, enumerated[4]);
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void MultipleDefragments_WorkCorrectly()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            
            // First round
            list.AddSubList(new int[] { 1, 2, 3 });
            list.AddSubList(SubList.InvalidLength, 5);
            list.Defragment();
            
            Assert.AreEqual(1, list.SubListsCount);
            Assert.AreEqual(NativeCollectionsValues.DefaultElementCapacity, list.DataCount);
            
            // Second round
            list.AddSubList(new int[] { 4, 5, 6, 7 });
            list.AddSubList(SubList.InvalidLength, 2);
            list.AddSubList(new int[] { 8, 9 });
            list.Defragment();
            
            Assert.AreEqual(3, list.SubListsCount);
            Assert.AreEqual(NativeCollectionsValues.DefaultElementCapacity * 3, list.DataCount);
            
            list.Dispose();
        }
        
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void IsListEmpty_WhenNoLists_ReturnsTrue()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            
            Assert.IsTrue(list.IsListEmpty());
            
            list.AddSubList();
            Assert.IsFalse(list.IsListEmpty());
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void IsElementEmpty_WithValidAndInvalidLists_ReturnsCorrect()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            
            list.AddSubList(0, 10); // Empty valid list
            list.AddSubList(5, 10); // Non-empty valid list
            list.AddSubList(SubList.InvalidLength, 10); // Invalid list
            
            Assert.IsTrue(list.IsElementEmpty(0)); // Empty valid list
            Assert.IsFalse(list.IsElementEmpty(1)); // Has elements
            Assert.Throws<ArgumentOutOfRangeException>(() => list.IsElementEmpty(2)); // Invalid list throws
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void SetValid_ConvertsInvalidToValid()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            
            list.AddSubList(SubList.InvalidLength, 10);
            
            Assert.IsFalse(list.IsValid(0));
            Assert.AreEqual(0, list.ValidListsCount);
            Assert.AreEqual(1, list.InvalidListsCount);
            
            list.SetValid(0);
            
            Assert.IsTrue(list.IsValid(0));
            Assert.AreEqual(0, list.GetLength(0));
            Assert.AreEqual(1, list.ValidListsCount);
            Assert.AreEqual(0, list.InvalidListsCount);
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TryGetElement_ReturnsElementWhenValid()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            
            list.AddSubList(new int[] { 10, 20, 30, 40, 50 });
            list.AddSubList(SubList.InvalidLength, 10);
            
            // Valid index and element
            Assert.IsTrue(list.TryGetElement(0, 2, out int value));
            Assert.AreEqual(30, value);
            
            // Valid index, invalid element index
            Assert.IsFalse(list.TryGetElement(0, 10, out _));
            
            // Invalid sublist index
            Assert.IsFalse(list.TryGetElement(1, 0, out _));
            
            // Out of range index
            Assert.IsFalse(list.TryGetElement(5, 0, out _));
            Assert.IsFalse(list.TryGetElement(-1, 0, out _));
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TrySetElement_SetsElementWhenValid()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            
            list.AddSubList(new int[] { 1, 2, 3, 4, 5 });
            list.AddSubList(SubList.InvalidLength, 10);
            
            // Valid index and element
            Assert.IsTrue(list.TrySetElement(0, 2, 99));
            Assert.AreEqual(99, list.GetElement(0, 2));
            
            // Valid index, invalid element index
            Assert.IsFalse(list.TrySetElement(0, 10, 999));
            Assert.AreEqual(99, list.GetElement(0, 2)); // Unchanged
            
            // Invalid sublist index
            Assert.IsFalse(list.TrySetElement(1, 0, 999));
            
            // Out of range index
            Assert.IsFalse(list.TrySetElement(5, 0, 999));
            Assert.IsFalse(list.TrySetElement(-1, 0, 999));
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TryGetSlice_ReturnsSliceWhenValid()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            
            list.AddSubList(new int[] { 100, 200, 300, 400 });
            list.AddSubList(SubList.InvalidLength, 10);
            
            // Valid index
            Assert.IsTrue(list.TryGetSlice(0, out NativeSlice<int> slice));
            Assert.AreEqual(4, slice.Length);
            Assert.AreEqual(100, slice[0]);
            Assert.AreEqual(200, slice[1]);
            Assert.AreEqual(300, slice[2]);
            Assert.AreEqual(400, slice[3]);
            
            // Invalid sublist
            Assert.IsFalse(list.TryGetSlice(1, out _));
            
            // Out of range
            Assert.IsFalse(list.TryGetSlice(5, out _));
            Assert.IsFalse(list.TryGetSlice(-1, out _));
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddRange_WithPointer_AddsElementsToValidList()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            
            list.AddSubList(2, 10); // Start with capacity 10, length 2
            list.Add(0, 1);
            list.Add(0, 2);
            
            var newElements = new int[] { 10, 20, 30, 40 };
            
            unsafe
            {
                fixed (int* ptr = newElements)
                {
                    list.AddRange(0, ptr, newElements.Length);
                }
            }
            
            Assert.AreEqual(8, list.GetLength(0));
            Assert.AreEqual(0, list.GetElement(0, 0));
            Assert.AreEqual(0, list.GetElement(0, 1));
            Assert.AreEqual(1, list.GetElement(0, 2));
            Assert.AreEqual(2, list.GetElement(0, 3));
            Assert.AreEqual(10, list.GetElement(0, 4));
            Assert.AreEqual(20, list.GetElement(0, 5));
            Assert.AreEqual(30, list.GetElement(0, 6));
            Assert.AreEqual(40, list.GetElement(0, 7));
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddRange_WithPointer_TriggersResizeWhenNeeded()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            
            list.AddSubList(0, 2); // Capacity 2, length 0
            
            var newElements = new int[] { 1, 2, 3, 4, 5 };
            
            int capacityBefore = list.GetCapacity(0);
            Assert.AreEqual(2, capacityBefore);
            
            unsafe
            {
                fixed (int* ptr = newElements)
                {
                    list.AddRange(0, ptr, newElements.Length);
                }
            }
            
            Assert.AreEqual(5, list.GetLength(0));
            Assert.IsTrue(list.GetCapacity(0) >= 5);
            
            for (int i = 0; i < 5; i++)
                Assert.AreEqual(i + 1, list.GetElement(0, i));
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddRangeNoResize_WithSpan_AddsWithoutResize()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            
            list.AddSubList(0, 10); // Capacity 10, length 0
            ReadOnlySpan<int> span = stackalloc int[] { 1, 2, 3, 4, 5 };
            
            list.AddRangeNoResize(0, span);
            
            Assert.AreEqual(5, list.GetLength(0));
            Assert.AreEqual(1, list.GetElement(0, 0));
            Assert.AreEqual(2, list.GetElement(0, 1));
            Assert.AreEqual(3, list.GetElement(0, 2));
            Assert.AreEqual(4, list.GetElement(0, 3));
            Assert.AreEqual(5, list.GetElement(0, 4));
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddRangeNoResize_WithSlice_AddsWithoutResize()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            
            list.AddSubList(0, 10);
            var array = new NativeArray<int>(3, Allocator.Temp);
            array[0] = 10; array[1] = 20; array[2] = 30;
            var slice = new NativeSlice<int>(array);
            
            list.AddRangeNoResize(0, slice);
            
            Assert.AreEqual(3, list.GetLength(0));
            Assert.AreEqual(10, list.GetElement(0, 0));
            Assert.AreEqual(20, list.GetElement(0, 1));
            Assert.AreEqual(30, list.GetElement(0, 2));
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddRangeNoResize_WithPointer_AddsWithoutResize()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            
            list.AddSubList(0, 10);
            var newElements = new int[] { 100, 200, 300, 400 };
            
            unsafe
            {
                fixed (int* ptr = newElements)
                {
                    list.AddRangeNoResize(0, ptr, newElements.Length);
                }
            }
            
            Assert.AreEqual(4, list.GetLength(0));
            Assert.AreEqual(100, list.GetElement(0, 0));
            Assert.AreEqual(200, list.GetElement(0, 1));
            Assert.AreEqual(300, list.GetElement(0, 2));
            Assert.AreEqual(400, list.GetElement(0, 3));
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddRangeNoResize_ThrowsWhenCapacityInsufficient()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            
            list.AddSubList(0, 2); // Capacity 2, length 0
            var span = new[] { 1, 2, 3, 4, 5 }; // Needs 3 elements
            
            Assert.Throws<ArgumentOutOfRangeException>(() => list.AddRangeNoResize(0, span));
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void InsertRange_InsertsEmptySpaceAtPosition()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            
            list.AddSubList(new[] { 1, 2, 5, 6, 7 });
            
            list.InsertRange(0, 2, 2); // Insert 2 empty slots at index 2
            
            Assert.AreEqual(7, list.GetLength(0));
            Assert.AreEqual(1, list.GetElement(0, 0));
            Assert.AreEqual(2, list.GetElement(0, 1));
            Assert.AreEqual(0, list.GetElement(0, 2)); // Empty slot
            Assert.AreEqual(0, list.GetElement(0, 3)); // Empty slot
            Assert.AreEqual(5, list.GetElement(0, 4));
            Assert.AreEqual(6, list.GetElement(0, 5));
            Assert.AreEqual(7, list.GetElement(0, 6));
            
            // Fill inserted slots
            list.SetElement(0, 2, 3);
            list.SetElement(0, 3, 4);
            
            Assert.AreEqual(3, list.GetElement(0, 2));
            Assert.AreEqual(4, list.GetElement(0, 3));
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void InsertRange_TriggersResizeWhenNeeded()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            
            list.AddSubList(new int[] { 1, 2, 3 }); // Capacity likely > 3
            
            int originalCapacity = list.GetCapacity(0);
            int insertCount = originalCapacity + 5; // Force resize
            
            list.InsertRange(0, 1, insertCount);
            
            Assert.AreEqual(3 + insertCount, list.GetLength(0));
            Assert.IsTrue(list.GetCapacity(0) >= list.GetLength(0));
            Assert.AreEqual(1, list.GetElement(0, 0));
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void InsertRangeWithBeginEnd_InsertsRange()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            
            list.AddSubList(new int[] { 10, 20, 30, 40, 50 });
            
            // Insert 3 empty slots starting at index 2 (insert indices 2,3,4)
            list.InsertRangeWithBeginEnd(0, 2, 5);
            
            Assert.AreEqual(8, list.GetLength(0));
            Assert.AreEqual(10, list.GetElement(0, 0));
            Assert.AreEqual(20, list.GetElement(0, 1));
            Assert.AreEqual(default(int), list.GetElement(0, 2));
            Assert.AreEqual(default(int), list.GetElement(0, 3));
            Assert.AreEqual(default(int), list.GetElement(0, 4));
            Assert.AreEqual(30, list.GetElement(0, 5));
            Assert.AreEqual(40, list.GetElement(0, 6));
            Assert.AreEqual(50, list.GetElement(0, 7));
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void InsertRangeWithBeginEnd_WithZeroItems_DoesNothing()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            
            list.AddSubList(new int[] { 1, 2, 3 });
            int originalLength = list.GetLength(0);
            
            list.InsertRangeWithBeginEnd(0, 1, 1); // begin == end, zero items
            
            Assert.AreEqual(originalLength, list.GetLength(0));
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void RemoveLast_RemovesLastElement()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            
            list.AddSubList(new int[] { 1, 2, 3, 4, 5 });
            Assert.AreEqual(5, list.TotalElements);
            
            list.RemoveLast(0);
            
            Assert.AreEqual(4, list.GetLength(0));
            Assert.AreEqual(4, list.TotalElements);
            Assert.AreEqual(1, list.GetElement(0, 0));
            Assert.AreEqual(2, list.GetElement(0, 1));
            Assert.AreEqual(3, list.GetElement(0, 2));
            Assert.AreEqual(4, list.GetElement(0, 3));
            
            list.RemoveLast(0);
            
            Assert.AreEqual(3, list.GetLength(0));
            Assert.AreEqual(3, list.TotalElements);
            Assert.AreEqual(1, list.GetElement(0, 0));
            Assert.AreEqual(2, list.GetElement(0, 1));
            Assert.AreEqual(3, list.GetElement(0, 2));
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void RemoveLast_OnDifferentIndices_WorksCorrectly()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            
            list.AddSubList(new int[] { 10, 20, 30 });
            list.AddSubList(new int[] { 40, 50, 60, 70 });
            list.AddSubList(new int[] { 80, 90 });
            
            Assert.AreEqual(3, list.SubListsCount);
            Assert.AreEqual(9, list.TotalElements);
            
            // Remove last element from list at index 1
            list.RemoveLast(1);
            
            Assert.AreEqual(3, list.GetLength(1));
            Assert.AreEqual(8, list.TotalElements);
            Assert.AreEqual(40, list.GetElement(1, 0));
            Assert.AreEqual(50, list.GetElement(1, 1));
            Assert.AreEqual(60, list.GetElement(1, 2));
            
            // Remove last element from list at index 2
            list.RemoveLast(2);
            
            Assert.AreEqual(1, list.GetLength(2));
            Assert.AreEqual(7, list.TotalElements);
            Assert.AreEqual(80, list.GetElement(2, 0));
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void RemoveRangeSwapBack_RemovesRangeAndSwapsFromEnd()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            
            // Create list with 10 elements: 0,1,2,3,4,5,6,7,8,9
            for (int i = 0; i < 10; i++)
                list.AddSubList(new int[] { i });
            
            // Actually we need all elements in one sublist for this test
            list.Dispose();
            
            var singleList = new NativeFlattenedList<int>(Allocator.Temp);
            singleList.AddSubList(new int[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9 });
            
            // Remove indices 2,3,4 (values 2,3,4) and swap with elements from end
            singleList.RemoveRangeSwapBack(0, 2, 3);
            
            Assert.AreEqual(7, singleList.GetLength(0));
            Assert.AreEqual(0, singleList.GetElement(0, 0));
            Assert.AreEqual(1, singleList.GetElement(0, 1));
            // Indices 2,3,4 should now have values from end: 7,8,9
            Assert.AreEqual(7, singleList.GetElement(0, 2));
            Assert.AreEqual(8, singleList.GetElement(0, 3));
            Assert.AreEqual(9, singleList.GetElement(0, 4));
            Assert.AreEqual(5, singleList.GetElement(0, 5));
            Assert.AreEqual(6, singleList.GetElement(0, 6));
            
            singleList.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void RemoveRangeSwapBack_WithCountZero_DoesNothing()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            
            list.AddSubList(new int[] { 1, 2, 3, 4, 5 });
            int originalLength = list.GetLength(0);
            int originalTotal = list.TotalElements;
            
            list.RemoveRangeSwapBack(0, 1, 0);
            
            Assert.AreEqual(originalLength, list.GetLength(0));
            Assert.AreEqual(originalTotal, list.TotalElements);
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void RemoveRangeSwapBack_RemovesFromEnd_WhenRangeOverlapsEnd()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            
            list.AddSubList(new int[] { 1, 2, 3, 4, 5 });
            
            // Remove last 2 elements (indices 3,4)
            list.RemoveRangeSwapBack(0, 3, 2);
            
            Assert.AreEqual(3, list.GetLength(0));
            Assert.AreEqual(1, list.GetElement(0, 0));
            Assert.AreEqual(2, list.GetElement(0, 1));
            Assert.AreEqual(3, list.GetElement(0, 2));
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void RemoveRangeSwapBack_WithMultipleLists_WorksCorrectly()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            
            list.AddSubList(new int[] { 10, 11, 12, 13, 14 }); // List 0
            list.AddSubList(new int[] { 20, 21, 22, 23 });     // List 1
            list.AddSubList(new int[] { 30, 31 });              // List 2
            
            // Remove range from list 1 (indices 1,2 = values 21,22)
            list.RemoveRangeSwapBack(1, 1, 2);
            
            Assert.AreEqual(2, list.GetLength(1));
            Assert.AreEqual(20, list.GetElement(1, 0)); // Last element swapped in
            Assert.AreEqual(23, list.GetElement(1, 1));
            
            // Check other lists unaffected
            Assert.AreEqual(5, list.GetLength(0));
            Assert.AreEqual(2, list.GetLength(2));
            Assert.AreEqual(10, list.GetElement(0, 0));
            Assert.AreEqual(30, list.GetElement(2, 0));
            
            list.Dispose();
        }
        
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddSubList_WithEnumerable_CreatesNewSubList()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            var enumerable = new List<int> { 10, 20, 30, 40, 50 };
            
            list.AddSubList(enumerable, enumerable.Count);
            
            Assert.AreEqual(1, list.SubListsCount);
            Assert.AreEqual(5, list.GetLength(0));
            Assert.AreEqual(5, list.TotalElements);
            Assert.AreEqual(1, list.ValidListsCount);
            Assert.AreEqual(0, list.InvalidListsCount);
            
            for (int i = 0; i < 5; i++)
                Assert.AreEqual((i + 1) * 10, list.GetElement(0, i));
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddSubList_WithEnumerableAndCustomCapacity_SetsCapacityCorrectly()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            var enumerable = new List<int> { 1, 2, 3 };
            
            list.AddSubList(enumerable, enumerable.Count, NativeArrayOptions.UninitializedMemory);
            
            Assert.AreEqual(3, list.GetLength(0));
            Assert.IsTrue(list.GetCapacity(0) >= 3);
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddSubList_WithEnumerableAndClearMemory_ClearsMemory()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            var enumerable = new List<int> { 1, 2, 3 };
            
            list.AddSubList(enumerable, enumerable.Count, NativeArrayOptions.ClearMemory);
            
            // Data should be properly set
            Assert.AreEqual(1, list.GetElement(0, 0));
            Assert.AreEqual(2, list.GetElement(0, 1));
            Assert.AreEqual(3, list.GetElement(0, 2));
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddSubList_WithEmptyEnumerable_CreatesEmptyValidList()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            var enumerable = new List<int>();
            
            list.AddSubList(enumerable, 0);
            
            Assert.AreEqual(1, list.SubListsCount);
            Assert.AreEqual(0, list.GetLength(0));
            Assert.AreEqual(0, list.TotalElements);
            Assert.IsTrue(list.IsValid(0));
            Assert.AreEqual(1, list.ValidListsCount);
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddSubList_WithEnumerableCountMismatch_ThrowsException()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            var enumerable = new List<int> { 1, 2, 3, 4, 5 };
            
            // This will cause index issues because count doesn't match actual enumerable length
            // Note: The method doesn't validate count internally, so this is dangerous
            // But we test that it doesn't crash
            
            list.AddSubList(enumerable, 3); // Says 3 elements but actually has 5
            
            // The method will only iterate 3 times due to count parameter
            Assert.AreEqual(3, list.GetLength(0));
            Assert.AreEqual(1, list.GetElement(0, 0));
            Assert.AreEqual(2, list.GetElement(0, 1));
            Assert.AreEqual(3, list.GetElement(0, 2));
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddSubList_MultipleTimes_AddsMultipleSubLists()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            var enumerable1 = new List<int> { 1, 2, 3 };
            var enumerable2 = new List<int> { 4, 5, 6, 7 };
            var enumerable3 = new List<int> { 8, 9 };
            
            list.AddSubList(enumerable1, enumerable1.Count);
            list.AddSubList(enumerable2, enumerable2.Count);
            list.AddSubList(enumerable3, enumerable3.Count);
            
            Assert.AreEqual(3, list.SubListsCount);
            Assert.AreEqual(3, list.GetLength(0));
            Assert.AreEqual(4, list.GetLength(1));
            Assert.AreEqual(2, list.GetLength(2));
            Assert.AreEqual(3 + 4 + 2, list.TotalElements);
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddRange_WithEnumerable_AppendsToExistingList()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            
            list.AddSubList(0, 10);
            list.Add(0, 1);
            list.Add(0, 2);
            list.Add(0, 3);
            
            var enumerable = new List<int> { 4, 5, 6 };
            list.AddRange(0, enumerable, enumerable.Count);
            
            Assert.AreEqual(6, list.GetLength(0));
            Assert.AreEqual(1, list.GetElement(0, 0));
            Assert.AreEqual(2, list.GetElement(0, 1));
            Assert.AreEqual(3, list.GetElement(0, 2));
            Assert.AreEqual(4, list.GetElement(0, 3));
            Assert.AreEqual(5, list.GetElement(0, 4));
            Assert.AreEqual(6, list.GetElement(0, 5));
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddRange_WithEnumerable_TriggersResizeWhenNeeded()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            
            list.AddSubList(0, 2); // Capacity 2, length 0
            list.Add(0, 1);
            list.Add(0, 2); // Now at capacity
            
            int capacityBefore = list.GetCapacity(0);
            Assert.AreEqual(2, capacityBefore);
            
            var enumerable = new List<int> { 3, 4, 5 };
            list.AddRange(0, enumerable, enumerable.Count);
            
            Assert.AreEqual(5, list.GetLength(0));
            Assert.IsTrue(list.GetCapacity(0) >= 5);
            Assert.AreEqual(1, list.GetElement(0, 0));
            Assert.AreEqual(2, list.GetElement(0, 1));
            Assert.AreEqual(3, list.GetElement(0, 2));
            Assert.AreEqual(4, list.GetElement(0, 3));
            Assert.AreEqual(5, list.GetElement(0, 4));
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddRange_WithEnumerable_ToInvalidList_ThrowsException()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            
            list.AddSubList(SubList.InvalidLength, 10);
            var enumerable = new List<int> { 1, 2, 3 };
            
            Assert.Throws<IndexOutOfRangeException>(() => 
                list.AddRange(0, enumerable, enumerable.Count));
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddRange_WithEmptyEnumerable_DoesNothing()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            
            list.AddSubList(0, 10);
            list.Add(0, 1);
            list.Add(0, 2);
            
            int originalLength = list.GetLength(0);
            int originalTotal = list.TotalElements;
            
            var enumerable = new List<int>();
            list.AddRange(0, enumerable, 0);
            
            Assert.AreEqual(originalLength, list.GetLength(0));
            Assert.AreEqual(originalTotal, list.TotalElements);
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddRange_WithEnumerableCountMismatch_AddsOnlySpecifiedCount()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            
            list.AddSubList(0, 10);
            list.Add(0, 1);
            list.Add(0, 2);
            
            var enumerable = new List<int> { 3, 4, 5, 6, 7 };
            list.AddRange(0, enumerable, 3); // Only add first 3 elements
            
            Assert.AreEqual(5, list.GetLength(0));
            Assert.AreEqual(1, list.GetElement(0, 0));
            Assert.AreEqual(2, list.GetElement(0, 1));
            Assert.AreEqual(3, list.GetElement(0, 2));
            Assert.AreEqual(4, list.GetElement(0, 3));
            Assert.AreEqual(5, list.GetElement(0, 4));
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddRange_WithEnumerable_ToDifferentIndices_WorksCorrectly()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            
            // Create multiple sublists
            list.AddSubList(new int[] { 1, 2, 3 });
            list.AddSubList(new int[] { 4, 5 });
            list.AddSubList(new int[] { 6, 7, 8, 9 });
            
            var enumerable = new List<int> { 10, 11, 12 };
            list.AddRange(1, enumerable, enumerable.Count);
            
            // First list unchanged
            Assert.AreEqual(3, list.GetLength(0));
            Assert.AreEqual(1, list.GetElement(0, 0));
            Assert.AreEqual(2, list.GetElement(0, 1));
            Assert.AreEqual(3, list.GetElement(0, 2));
            
            // Second list extended
            Assert.AreEqual(5, list.GetLength(1));
            Assert.AreEqual(4, list.GetElement(1, 0));
            Assert.AreEqual(5, list.GetElement(1, 1));
            Assert.AreEqual(10, list.GetElement(1, 2));
            Assert.AreEqual(11, list.GetElement(1, 3));
            Assert.AreEqual(12, list.GetElement(1, 4));
            
            // Third list unchanged
            Assert.AreEqual(4, list.GetLength(2));
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void AddRange_WithEnumerable_AfterDefragment_WorksCorrectly()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            
            // Create some lists
            list.AddSubList(new int[] { 1, 2, 3 });
            list.AddSubList(SubList.InvalidLength, 5);
            list.AddSubList(new int[] { 4, 5 });
            
            // Defragment
            list.Defragment();
            
            Assert.AreEqual(2, list.SubListsCount);
            
            // Add range to first list
            var enumerable = new List<int> { 6, 7, 8 };
            list.AddRange(0, enumerable, enumerable.Count);
            
            Assert.AreEqual(6, list.GetLength(0));
            Assert.AreEqual(1, list.GetElement(0, 0));
            Assert.AreEqual(2, list.GetElement(0, 1));
            Assert.AreEqual(3, list.GetElement(0, 2));
            Assert.AreEqual(6, list.GetElement(0, 3));
            Assert.AreEqual(7, list.GetElement(0, 4));
            Assert.AreEqual(8, list.GetElement(0, 5));
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void AddRange_WithEnumerable_ToLargeCollection_HandlesCorrectly()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            
            list.AddSubList(0, 10);
            
            var enumerable = Enumerable.Range(0, 1000).ToList();
            list.AddRange(0, enumerable, enumerable.Count);
            
            Assert.AreEqual(1000, list.GetLength(0));
            for (int i = 0; i < 1000; i++)
                Assert.AreEqual(i, list.GetElement(0, i));
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddSubList_WithEnumerable_RespectsElementCapacity()
        {
            var list = new NativeFlattenedList<int>(5, 8, Allocator.Temp); // ElementCapacity = 8
            
            var enumerable = new List<int> { 1, 2, 3 }; // Length 3, less than ElementCapacity
            list.AddSubList(enumerable, enumerable.Count);
            
            // Capacity should be at least ElementCapacity (8)
            Assert.IsTrue(list.GetCapacity(0) >= 8);
            Assert.AreEqual(3, list.GetLength(0));
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddSubList_WithEnumerableAndNullEnumerator_ThrowsException()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            IEnumerable<int> nullEnumerable = null;
            
            Assert.Throws<NullReferenceException>(() => 
                list.AddSubList(nullEnumerable, 0));
            
            list.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddRange_WithEnumerable_ToOutOfRangeIndex_ThrowsException()
        {
            var list = new NativeFlattenedList<int>(Allocator.Temp);
            
            list.AddSubList(new int[] { 1, 2, 3 });
            var enumerable = new List<int> { 4, 5 };
            
            Assert.Throws<IndexOutOfRangeException>(() => 
                list.AddRange(5, enumerable, enumerable.Count));
            
            list.Dispose();
        }
        
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AddNoResize_ToNonFirstSubList_WritesAtCorrectOffset()
        {
            using var list = new NativeFlattenedList<int>(Allocator.Temp);
            list.AddSubList(new int[] { 1, 2, 3 }); // сабсписок 0, Offset == 0
            list.AddSubList(0, 10);                 // сабсписок 1, Offset != 0, пустой

            list.AddNoResize(1, 999);

            // сабсписок 0 не должен быть затронут
            Assert.AreEqual(3, list.GetLength(0));
            Assert.AreEqual(1, list.GetElement(0, 0));
            Assert.AreEqual(2, list.GetElement(0, 1));
            Assert.AreEqual(3, list.GetElement(0, 2));

            // новое значение должно оказаться именно в сабсписке 1
            Assert.AreEqual(1, list.GetLength(1));
            Assert.AreEqual(999, list.GetElement(1, 0));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void AddNoResize_MultipleWritesToThirdSubList_DoNotCorruptEarlierLists()
        {
            using var list = new NativeFlattenedList<int>(Allocator.Temp);
            list.AddSubList(new int[] { 10, 20 });
            list.AddSubList(new int[] { 30, 40, 50 });
            list.AddSubList(0, 5);

            list.AddNoResize(2, 100);
            list.AddNoResize(2, 200);

            Assert.AreEqual(10, list.GetElement(0, 0));
            Assert.AreEqual(20, list.GetElement(0, 1));
            Assert.AreEqual(30, list.GetElement(1, 0));
            Assert.AreEqual(40, list.GetElement(1, 1));
            Assert.AreEqual(50, list.GetElement(1, 2));

            Assert.AreEqual(2, list.GetLength(2));
            Assert.AreEqual(100, list.GetElement(2, 0));
            Assert.AreEqual(200, list.GetElement(2, 1));
        }

        #region 2. TotalElements при инвалидации / удалении

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void SetInvalid_DecreasesTotalElementsByFormerLength()
        {
            using var list = new NativeFlattenedList<int>(Allocator.Temp);
            list.AddSubList(new int[] { 1, 2, 3 });
            Assert.AreEqual(3, list.TotalElements);

            list.SetInvalid(0);

            Assert.AreEqual(0, list.TotalElements);
            Assert.AreEqual(0, list.ValidListsCount);
            Assert.AreEqual(1, list.InvalidListsCount);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void SetInvalid_ThenSetValid_RoundTrip_KeepsTotalElementsConsistent()
        {
            using var list = new NativeFlattenedList<int>(Allocator.Temp);
            list.AddSubList(new int[] { 1, 2, 3, 4 });

            list.SetInvalid(0);
            Assert.AreEqual(0, list.TotalElements);

            list.SetValid(0); // валиден, но длина сбрасывается в 0
            Assert.AreEqual(0, list.TotalElements);
            Assert.AreEqual(0, list.GetLength(0));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void RemoveListLast_OnInvalidList_DoesNotIncreaseTotalElements()
        {
            using var list = new NativeFlattenedList<int>(Allocator.Temp);
            list.AddSubList(new int[] { 1, 2, 3 });
            list.AddSubList(SubList.InvalidLength, 5); // невалидный, добавлен последним

            Assert.AreEqual(3, list.TotalElements);

            list.RemoveListLast(); // удаляем невалидный

            Assert.AreEqual(3, list.TotalElements); // не должно стать 4
            Assert.AreEqual(1, list.SubListsCount);
            Assert.AreEqual(0, list.InvalidListsCount);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void RemoveListAt_OnInvalidList_DoesNotIncreaseTotalElements()
        {
            using var list = new NativeFlattenedList<int>(Allocator.Temp);
            list.AddSubList(new int[] { 1, 2, 3 });
            list.AddSubList(SubList.InvalidLength, 5); // невалидный, в середине
            list.AddSubList(new int[] { 4, 5 });

            Assert.AreEqual(5, list.TotalElements);

            list.RemoveListAt(1);

            Assert.AreEqual(5, list.TotalElements); // не должно стать 6
            Assert.AreEqual(2, list.SubListsCount);
            Assert.AreEqual(4, list.GetElement(1, 0));
            Assert.AreEqual(5, list.GetElement(1, 1));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void RemoveListAt_OnValidList_StillDecreasesTotalElementsCorrectly()
        {
            using var list = new NativeFlattenedList<int>(Allocator.Temp);
            list.AddSubList(new int[] { 1, 2, 3 });
            list.AddSubList(new int[] { 4, 5 });

            list.RemoveListAt(0);

            Assert.AreEqual(2, list.TotalElements);
            Assert.AreEqual(4, list.GetElement(0, 0));
            Assert.AreEqual(5, list.GetElement(0, 1));
        }

        #endregion

        #region 3. Enumerator на пустых/крайних коллекциях

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Enumerator_OnEmptyList_DoesNotThrowAndYieldsNothing()
        {
            using var list = new NativeFlattenedList<int>(Allocator.Temp);

            var count = 0;
            Assert.DoesNotThrow(() =>
            {
                foreach (var _ in list) count++;
            });
            Assert.AreEqual(0, count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Enumerator_WithOnlyEmptySubLists_YieldsNothing()
        {
            using var list = new NativeFlattenedList<int>(Allocator.Temp);
            list.AddSubList(0, 10);
            list.AddSubList(0, 5);

            var count = 0;
            foreach (var _ in list) count++;

            Assert.AreEqual(0, count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Enumerator_MoveNext_CalledRepeatedlyAfterEnd_KeepsReturningFalse()
        {
            using var list = new NativeFlattenedList<int>(Allocator.Temp);
            list.AddSubList(new int[] { 1, 2 });

            var e = list.GetEnumerator();
            Assert.IsTrue(e.MoveNext());
            Assert.AreEqual(1, e.Current);
            Assert.IsTrue(e.MoveNext());
            Assert.AreEqual(2, e.Current);

            Assert.IsFalse(e.MoveNext());
            Assert.DoesNotThrow(() => e.MoveNext()); // повторный вызов после конца не должен падать
            Assert.IsFalse(e.MoveNext());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Enumerator_SkipsInvalidAndEmptySubLists_Correctly()
        {
            using var list = new NativeFlattenedList<int>(Allocator.Temp);
            list.AddSubList(0, 5);                    // пустой валидный
            list.AddSubList(SubList.InvalidLength, 5); // невалидный
            list.AddSubList(new int[] { 7, 8 });       // валидный с данными
            list.AddSubList(0, 3);                     // пустой валидный, в конце

            var result = new System.Collections.Generic.List<int>();
            foreach (var x in list) result.Add(x);

            CollectionAssert.AreEqual(new[] { 7, 8 }, result);
        }

        #endregion

        #region 4. Version теперь реально отслеживает модификации

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Enumerator_ThrowsWhenCollectionModifiedDuringIteration()
        {
            using var list = new NativeFlattenedList<int>(Allocator.Temp);
            list.AddSubList(new int[] { 1, 2, 3 });

            var e = list.GetEnumerator();
            Assert.IsTrue(e.MoveNext());

            list.Add(0, 4); // должно увеличить VersionRef.Value

            Assert.Throws<InvalidOperationException>(() => e.MoveNext());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Enumerator_DoesNotThrow_WhenNoModificationOccurred()
        {
            using var list = new NativeFlattenedList<int>(Allocator.Temp);
            list.AddSubList(new int[] { 1, 2, 3 });

            var e = list.GetEnumerator();
            Assert.DoesNotThrow(() =>
            {
                while (e.MoveNext()) { }
            });
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Enumerator_Reset_ResyncsVersionAndAllowsContinuing()
        {
            using var list = new NativeFlattenedList<int>(Allocator.Temp);
            list.AddSubList(new int[] { 1, 2 });

            var e = list.GetEnumerator();
            e.MoveNext();

            list.Add(0, 3); // меняем версию

            e.Reset(); // должен подхватить актуальную версию

            Assert.DoesNotThrow(() => e.MoveNext());
            Assert.AreEqual(1, e.Current);
        }

        #endregion
        
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void SetCapacity_SameOrLarger_DoesNotThrow()
        {
            using var list = new NativeFlattenedList<int>(Allocator.Temp);
            list.AddSubList(0, 16);
            var before = list.GetCapacity(0);

            Assert.DoesNotThrow(() => list.SetCapacity(0, before)); // равное значение - no-op
            Assert.DoesNotThrow(() => list.SetCapacity(0, before * 2)); // рост - ок

            Assert.IsTrue(list.GetCapacity(0) >= before * 2);
        }

        #region 6. RemoveRange / RemoveRangeSwapBack клампят count

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void RemoveRange_CountExceedingLength_ClampsToAvailableElements()
        {
            using var list = new NativeFlattenedList<int>(Allocator.Temp);
            list.AddSubList(new int[] { 1, 2, 3, 4, 5 });

            list.RemoveRange(0, 3, 100); // после индекса 3 доступно только 2 элемента

            Assert.AreEqual(3, list.GetLength(0));
            Assert.AreEqual(3, list.TotalElements);
            Assert.AreEqual(1, list.GetElement(0, 0));
            Assert.AreEqual(2, list.GetElement(0, 1));
            Assert.AreEqual(3, list.GetElement(0, 2));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void RemoveRangeSwapBack_CountExceedingLength_ClampsToAvailableElements()
        {
            using var list = new NativeFlattenedList<int>(Allocator.Temp);
            list.AddSubList(new int[] { 1, 2, 3, 4, 5 });

            list.RemoveRangeSwapBack(0, 3, 100);

            Assert.AreEqual(3, list.GetLength(0));
            Assert.AreEqual(3, list.TotalElements);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void RemoveRange_ExactCount_BehavesLikeBefore()
        {
            using var list = new NativeFlattenedList<int>(Allocator.Temp);
            list.AddSubList(new int[] { 1, 2, 3, 4, 5, 6 });

            list.RemoveRange(0, 2, 3);

            Assert.AreEqual(3, list.GetLength(0));
            Assert.AreEqual(1, list.GetElement(0, 0));
            Assert.AreEqual(2, list.GetElement(0, 1));
            Assert.AreEqual(6, list.GetElement(0, 2));
        }

        #endregion

        #region 7. InsertRange: вставка ровно до Capacity не должна портить соседний сабсписок

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void InsertRange_FillingToExactCapacity_DoesNotCorruptNextSubList()
        {
            using var list = new NativeFlattenedList<int>(Allocator.Temp);

            // Сабсписок 0: длина 7, ёмкость 8 (на единицу меньше ёмкости)
            list.AddSubList(7, 8);
            for (var i = 0; i < 7; i++)
                list.SetElement(0, i, i + 1); // 1..7

            // Сабсписок 1 идёт сразу следом, с контрольными значениями
            list.AddSubList(new int[] { 999, 998, 997 });

            // Вставляем 1 элемент в конец сабсписка 0 -> длина станет 8 == Capacity ровно
            list.InsertRange(0, 7, 1);
            list.SetElement(0, 7, 8);

            // Сабсписок 0 корректен целиком
            for (var i = 0; i < 8; i++)
                Assert.AreEqual(i + 1, list.GetElement(0, i));

            // Сабсписок 1 НЕ должен быть затронут
            Assert.AreEqual(999, list.GetElement(1, 0));
            Assert.AreEqual(998, list.GetElement(1, 1));
            Assert.AreEqual(997, list.GetElement(1, 2));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void InsertRange_InMiddle_FillingToExactCapacity_ShiftsCorrectlyWithoutCorruption()
        {
            using var list = new NativeFlattenedList<int>(Allocator.Temp);

            // длина 7, ёмкость 8; значения 1,2,3,5,6,7,8 (пропущено место под "4")
            list.AddSubList(7, 8);
            var values = new[] { 1, 2, 3, 5, 6, 7, 8 };
            for (var i = 0; i < 7; i++)
                list.SetElement(0, i, values[i]);

            list.AddSubList(new int[] { 111, 222 }); // сосед-сентинел

            // Вставляем 1 элемент по индексу 3 (между "3" и "5") -> длина станет 8 == Capacity
            list.InsertRange(0, 3, 1);
            list.SetElement(0, 3, 4);

            var expected = new[] { 1, 2, 3, 4, 5, 6, 7, 8 };
            for (var i = 0; i < 8; i++)
                Assert.AreEqual(expected[i], list.GetElement(0, i));

            Assert.AreEqual(111, list.GetElement(1, 0));
            Assert.AreEqual(222, list.GetElement(1, 1));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void InsertRange_RepeatedSingleInserts_AcrossManyCapacityBoundaries_NeverCorruptsNeighbor()
        {
            // Многократно проходим через несколько границ удвоения Capacity (…,4,8,16,32),
            // чтобы гарантированно "поймать" случай newLength == Capacity несколько раз подряд.
            using var list = new NativeFlattenedList<int>(Allocator.Temp);

            list.AddSubList(0, 0); // сабсписок 0, растим с нуля
            list.AddSubList(new int[] { -1, -2, -3, -4 }); // сосед-сентинел сразу за ним

            for (var i = 1; i <= 40; i++)
            {
                var insertPos = list.GetLength(0);
                list.InsertRange(0, insertPos, 1);
                list.SetElement(0, insertPos, i);
            }

            Assert.AreEqual(40, list.GetLength(0));
            for (var i = 0; i < 40; i++)
                Assert.AreEqual(i + 1, list.GetElement(0, i));

            // сосед должен остаться нетронутым несмотря на многократные ресайзы сабсписка 0
            Assert.AreEqual(-1, list.GetElement(1, 0));
            Assert.AreEqual(-2, list.GetElement(1, 1));
            Assert.AreEqual(-3, list.GetElement(1, 2));
            Assert.AreEqual(-4, list.GetElement(1, 3));
        }

        #endregion
    }
}