using BH.Shared.Extensions;
using NUnit.Framework;
using Unity.Collections;

namespace BH.Shared.Tests
{
    public class NativeCollectionsExtensionsTests
    {
        [Test]
        public void Fill_SetsEveryElementToGivenValue()
        {
            using var array = new NativeArray<int>(5, Allocator.Temp);
            array.Fill(7);

            for (var i = 0; i < array.Length; i++)
                Assert.AreEqual(7, array[i]);
        }

        [Test]
        public void Fill_OverwritesExistingValues()
        {
            using var array = new NativeArray<int>(new[] { 1, 2, 3 }, Allocator.Temp);
            array.Fill(-1);

            Assert.AreEqual(new[] { -1, -1, -1 }, array.ToArray());
        }

        [Test]
        public void Fill_EmptyArray_DoesNotThrow()
        {
            using var array = new NativeArray<int>(0, Allocator.Temp);
            Assert.DoesNotThrow(() => array.Fill(1));
        }

        [Test]
        public void GetUnsafeRef_MutatingThroughRef_UpdatesReferenceValue()
        {
            using var reference = new NativeReference<int>(Allocator.Temp) { Value = 10 };

            ref var r = ref reference.GetUnsafeRef();
            r = 42;

            Assert.AreEqual(42, reference.Value);
        }

        [Test]
        public void GetUnsafeReadOnlyRef_ReturnsCurrentValue()
        {
            using var reference = new NativeReference<int>(Allocator.Temp) { Value = 99 };

            ref readonly var r = ref reference.GetUnsafeReadOnlyRef();

            Assert.AreEqual(99, r);
        }
    }
}
