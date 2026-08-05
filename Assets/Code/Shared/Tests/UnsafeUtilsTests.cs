using System.Collections.Generic;
using BH.Shared.Utils;
using NUnit.Framework;
using Unity.Collections;

namespace BH.Shared.Tests
{
    public class UnsafeUtilsTests
    {
        private static NativeArray<int> Make(Allocator allocator, params int[] values)
        {
            var array = new NativeArray<int>(values.Length, allocator);
            for (var i = 0; i < values.Length; i++)
                array[i] = values[i];
            return array;
        }

        // ==================== NativeArray vs NativeArray ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Equals_NativeArrayVsNativeArray_SameContentSameCount_ReturnsTrue()
        {
            using var a = Make(Allocator.Temp, 1, 2, 3);
            using var b = Make(Allocator.Temp, 1, 2, 3);

            Assert.IsTrue(UnsafeUtils.Equals(a, a.Length, b, b.Length));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Equals_NativeArrayVsNativeArray_DifferentContent_ReturnsFalse()
        {
            using var a = Make(Allocator.Temp, 1, 2, 3);
            using var b = Make(Allocator.Temp, 1, 2, 4);

            Assert.IsFalse(UnsafeUtils.Equals(a, a.Length, b, b.Length));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Equals_NativeArrayVsNativeArray_DifferentCount_ReturnsFalse()
        {
            using var a = Make(Allocator.Temp, 1, 2, 3);
            using var b = Make(Allocator.Temp, 1, 2, 3, 4);

            Assert.IsFalse(UnsafeUtils.Equals(a, a.Length, b, b.Length));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Equals_NativeArrayVsNativeArray_OnlyComparesRequestedCount()
        {
            // Arrays differ past index 2, but we only ask to compare the first 2 elements.
            using var a = Make(Allocator.Temp, 1, 2, 999);
            using var b = Make(Allocator.Temp, 1, 2, -999);

            Assert.IsTrue(UnsafeUtils.Equals(a, 2, b, 2));
        }

        // ==================== NativeArray vs NativeSlice ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Equals_NativeArrayVsNativeSlice_SameContent_ReturnsTrue()
        {
            using var a = Make(Allocator.Temp, 1, 2, 3);
            using var b = Make(Allocator.Temp, 1, 2, 3);
            var slice = new NativeSlice<int>(b);

            Assert.IsTrue(UnsafeUtils.Equals(a, a.Length, slice));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Equals_NativeArrayVsNativeSlice_DifferentLength_ReturnsFalse()
        {
            using var a = Make(Allocator.Temp, 1, 2, 3);
            using var b = Make(Allocator.Temp, 1, 2, 3, 4);
            var slice = new NativeSlice<int>(b);

            Assert.IsFalse(UnsafeUtils.Equals(a, a.Length, slice));
        }

        // ==================== NativeSlice vs NativeSlice ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Equals_NativeSliceVsNativeSlice_SameContent_ReturnsTrue()
        {
            using var a = Make(Allocator.Temp, 1, 2, 3);
            using var b = Make(Allocator.Temp, 1, 2, 3);

            Assert.IsTrue(UnsafeUtils.Equals(new NativeSlice<int>(a), new NativeSlice<int>(b)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Equals_NativeSliceVsNativeSlice_DifferentContent_ReturnsFalse()
        {
            using var a = Make(Allocator.Temp, 1, 2, 3);
            using var b = Make(Allocator.Temp, 1, 2, 4);

            Assert.IsFalse(UnsafeUtils.Equals(new NativeSlice<int>(a), new NativeSlice<int>(b)));
        }

        // ==================== Custom IEqualityComparer overloads ====================

        private struct AlwaysEqualComparer : IEqualityComparer<int>
        {
            public bool Equals(int x, int y) => true;
            public int GetHashCode(int obj) => 0;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Equals_NativeArrayVsNativeArray_WithCustomComparer_UsesComparer()
        {
            using var a = Make(Allocator.Temp, 1, 2, 3);
            using var b = Make(Allocator.Temp, 999, 998, 997);

            Assert.IsTrue(UnsafeUtils.Equals<int, AlwaysEqualComparer>(a, a.Length, b, b.Length));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Equals_NativeArrayVsNativeArray_WithCustomComparer_StillChecksCount()
        {
            using var a = Make(Allocator.Temp, 1, 2, 3);
            using var b = Make(Allocator.Temp, 999, 998);

            Assert.IsFalse(UnsafeUtils.Equals<int, AlwaysEqualComparer>(a, a.Length, b, b.Length));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Equals_NativeArrayVsNativeSlice_WithCustomComparer_UsesComparer()
        {
            using var a = Make(Allocator.Temp, 1, 2, 3);
            using var b = Make(Allocator.Temp, 999, 998, 997);
            var slice = new NativeSlice<int>(b);

            Assert.IsTrue(UnsafeUtils.Equals<int, AlwaysEqualComparer>(a, a.Length, slice));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Equals_NativeSliceVsNativeSlice_WithCustomComparer_UsesComparer()
        {
            using var a = Make(Allocator.Temp, 1, 2, 3);
            using var b = Make(Allocator.Temp, 999, 998, 997);

            Assert.IsTrue(UnsafeUtils.Equals<int, AlwaysEqualComparer>(new NativeSlice<int>(a), new NativeSlice<int>(b)));
        }
    }
}
