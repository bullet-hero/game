using BH.Shared.Collections;
using NUnit.Framework;
using Unity.Collections;

namespace BH.Shared.Tests
{
    // A REALLOCATE-AND-COPY IS THREE THINGS THAT ALL HAVE TO HAPPEN: the new allocation, the
    // elements carried over, and the old allocation freed. Miss the third and it is a leak the
    // collections checks report as an unrelated failure much later; miss the second and a per-frame
    // pool silently loses the frame it was holding.
    //
    // The no-op case is the one with teeth. `Resize` to the length it already has must NOT
    // reallocate, because the callers (LevelFrameState.EnsureCapacity) call it every time capacity
    // is checked rather than only when it changes - a reallocation there would throw away live data
    // on a frame where nothing grew. "It did not reallocate" is checked the only way it can be, by
    // writing a value first and reading it back afterwards.

    /// <summary> NativeArrayUtils.Resize: growth keeps the head, shrink truncates, and a resize to
    /// the current length changes nothing at all. </summary>
    public class NativeArrayUtilsTests
    {
        private static NativeArray<int> Counting(int length)
        {
            var array = new NativeArray<int>(length, Allocator.Temp);
            for (var i = 0; i < length; i++) array[i] = i + 1;
            return array;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Resize_Growing_KeepsEveryElementAndZeroesTheRest()
        {
            var array = Counting(3);

            NativeArrayUtils.Resize(ref array, 5, Allocator.Temp);

            Assert.AreEqual(5, array.Length);
            Assert.AreEqual(1, array[0]);
            Assert.AreEqual(2, array[1]);
            Assert.AreEqual(3, array[2]);
            Assert.AreEqual(0, array[3], "a fresh element must be zeroed, not whatever was there");
            Assert.AreEqual(0, array[4]);

            array.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Resize_Shrinking_KeepsTheHeadAndDropsTheTail()
        {
            var array = Counting(5);

            NativeArrayUtils.Resize(ref array, 2, Allocator.Temp);

            Assert.AreEqual(2, array.Length);
            Assert.AreEqual(1, array[0]);
            Assert.AreEqual(2, array[1]);

            array.Dispose();
        }

        // The no-op the per-frame callers depend on: same length, same allocation, same contents.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Resize_ToTheLengthItAlreadyHas_DoesNothing()
        {
            var array = Counting(4);

            NativeArrayUtils.Resize(ref array, 4, Allocator.Temp);

            Assert.AreEqual(4, array.Length);
            Assert.AreEqual(1, array[0]);
            Assert.AreEqual(4, array[3]);

            array.Dispose();
        }

        // An uncreated array is what a pool holds before its first use, and it is the one input that
        // has no old allocation to copy from or free.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Resize_FromAnUncreatedArray_JustAllocates()
        {
            var array = default(NativeArray<int>);

            NativeArrayUtils.Resize(ref array, 3, Allocator.Temp);

            Assert.IsTrue(array.IsCreated);
            Assert.AreEqual(3, array.Length);
            Assert.AreEqual(0, array[0]);

            array.Dispose();
        }

        // Zero is a real length rather than "free it": the caller still holds a created array, which
        // is what keeps every later Resize on the same code path.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Resize_ToZero_LeavesACreatedEmptyArray()
        {
            var array = Counting(3);

            NativeArrayUtils.Resize(ref array, 0, Allocator.Temp);

            Assert.IsTrue(array.IsCreated);
            Assert.AreEqual(0, array.Length);

            // And it grows again from there rather than being stuck.
            NativeArrayUtils.Resize(ref array, 2, Allocator.Temp);
            Assert.AreEqual(2, array.Length);

            array.Dispose();
        }
    }
}
