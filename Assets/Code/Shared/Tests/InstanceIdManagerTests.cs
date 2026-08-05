using System;
using NUnit.Framework;
using AssertionException = UnityEngine.Assertions.AssertionException;

namespace BH.Shared.Tests
{
    public class InstanceIdManagerTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Constructor_NegativeMaxInstances_Throws()
        {
            Assert.Throws<AssertionException>(() => new InstanceIdManager(-1));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Constructor_ZeroMaxInstances_DoesNotThrow()
        {
            InstanceIdManager manager = null;
            Assert.DoesNotThrow(() => manager = new InstanceIdManager(0));
            manager?.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void AllocateInstanceId_First_ReturnsOne()
        {
            using var manager = new InstanceIdManager(10);
            Assert.AreEqual(1, manager.AllocateInstanceId());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void AllocateInstanceId_Sequential_ReturnsIncrementingIds()
        {
            using var manager = new InstanceIdManager(10);
            Assert.AreEqual(1, manager.AllocateInstanceId());
            Assert.AreEqual(2, manager.AllocateInstanceId());
            Assert.AreEqual(3, manager.AllocateInstanceId());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AllocateInstanceId_AtCapacity_ThrowsOutOfMemory()
        {
            // maxInstances=3 with the reserved-0 + strict "<" comparison in AllocateInstanceId
            // means only ids 1 and 2 are ever allocatable before it's exhausted.
            using var manager = new InstanceIdManager(3);
            manager.AllocateInstanceId();
            manager.AllocateInstanceId();
            Assert.Throws<OutOfMemoryException>(() => manager.AllocateInstanceId());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ReleaseInstanceId_ThenAllocate_ReusesFreedId()
        {
            using var manager = new InstanceIdManager(10);
            var first = manager.AllocateInstanceId();
            manager.AllocateInstanceId();
            manager.ReleaseInstanceId(first);

            Assert.AreEqual(first, manager.AllocateInstanceId());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ReleaseInstanceId_MultipleReleased_ReusedInReleaseOrder()
        {
            using var manager = new InstanceIdManager(10);
            var a = manager.AllocateInstanceId();
            var b = manager.AllocateInstanceId();
            manager.ReleaseInstanceId(a);
            manager.ReleaseInstanceId(b);

            // Backed by a FIFO NativeQueue - ids come back out in the order they were released.
            Assert.AreEqual(a, manager.AllocateInstanceId());
            Assert.AreEqual(b, manager.AllocateInstanceId());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ReleaseInstanceId_Zero_Throws()
        {
            using var manager = new InstanceIdManager(10);
            Assert.Throws<AssertionException>(() => manager.ReleaseInstanceId(0));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ReleaseInstanceId_Negative_Throws()
        {
            using var manager = new InstanceIdManager(10);
            Assert.Throws<AssertionException>(() => manager.ReleaseInstanceId(-1));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ReleaseInstanceId_NotCurrentlyAllocated_Throws()
        {
            using var manager = new InstanceIdManager(10);
            Assert.Throws<AssertionException>(() => manager.ReleaseInstanceId(1));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ReleaseInstanceId_AlreadyReleased_ThrowsOnDoubleRelease()
        {
            using var manager = new InstanceIdManager(10);
            var id = manager.AllocateInstanceId();
            manager.ReleaseInstanceId(id);

            Assert.Throws<AssertionException>(() => manager.ReleaseInstanceId(id));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void IsValid_AllocatedId_ReturnsTrue()
        {
            using var manager = new InstanceIdManager(10);
            var id = manager.AllocateInstanceId();
            Assert.IsTrue(manager.IsValid(id));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void IsValid_ReleasedId_ReturnsFalse()
        {
            using var manager = new InstanceIdManager(10);
            var id = manager.AllocateInstanceId();
            manager.ReleaseInstanceId(id);
            Assert.IsFalse(manager.IsValid(id));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void IsValid_NeverAllocatedId_ReturnsFalse()
        {
            using var manager = new InstanceIdManager(10);
            manager.AllocateInstanceId();
            Assert.IsFalse(manager.IsValid(2));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void IsValid_Zero_Throws()
        {
            using var manager = new InstanceIdManager(10);
            Assert.Throws<AssertionException>(() => manager.IsValid(0));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void IsValid_Negative_Throws()
        {
            using var manager = new InstanceIdManager(10);
            Assert.Throws<AssertionException>(() => manager.IsValid(-5));
        }

        #region Resize

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Resize_ToLargerCapacity_IncreasesMaxInstances()
        {
            using var manager = new InstanceIdManager(3);
            manager.Resize(10);
            Assert.AreEqual(10, manager.MaxInstances);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Resize_ToLargerCapacity_AllowsAllocatingBeyondOldLimit()
        {
            // Regression: Resize used to guard with "MaxInstances <= maxInstances -> return",
            // which is backwards - it made growing (the whole point of Resize) a silent no-op,
            // so hitting the OutOfMemoryException cap could never actually be fixed by resizing.
            using var manager = new InstanceIdManager(3);
            manager.AllocateInstanceId();
            manager.AllocateInstanceId();
            Assert.Throws<OutOfMemoryException>(() => manager.AllocateInstanceId());

            manager.Resize(10);

            Assert.DoesNotThrow(() => manager.AllocateInstanceId());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Resize_ToSmallerCapacity_IsNoOp()
        {
            using var manager = new InstanceIdManager(10);
            manager.Resize(3);
            Assert.AreEqual(10, manager.MaxInstances);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Resize_ToSameCapacity_IsNoOp()
        {
            using var manager = new InstanceIdManager(10);
            manager.Resize(10);
            Assert.AreEqual(10, manager.MaxInstances);
        }

        #endregion
    }
}
