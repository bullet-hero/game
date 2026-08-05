using BH.Shared.Collections;
using NUnit.Framework;
using Unity.Collections;

namespace BH.Shared.Tests
{
    public class NativePoolTests
    {
        // Reports every hook call through NativeReference<int> counters (instead of instance
        // fields on the struct itself) since TPolicy is stored by value inside NativePool - a
        // copy taken before that point wouldn't observe further mutations, but a NativeReference
        // is itself just a pointer, so it stays observable across the copy.
        private struct CountingPolicy : INativePoolPolicy<int>
        {
            public NativeReference<int> NextValue;
            public NativeReference<int> CreateCount;
            public NativeReference<int> GetCount;
            public NativeReference<int> ReleaseCount;
            public NativeReference<int> DestroyCount;

            public int Create()
            {
                CreateCount.Value++;
                var value = NextValue.Value;
                NextValue.Value++;
                return value;
            }
            public void OnGet(ref int value) => GetCount.Value++;
            public void OnRelease(ref int value) => ReleaseCount.Value++;
            public void OnDestroy(ref int value) => DestroyCount.Value++;
        }

        private static CountingPolicy CreateCountingPolicy()
        {
            return new CountingPolicy
            {
                NextValue = new NativeReference<int>(0, Allocator.Temp),
                CreateCount = new NativeReference<int>(0, Allocator.Temp),
                GetCount = new NativeReference<int>(0, Allocator.Temp),
                ReleaseCount = new NativeReference<int>(0, Allocator.Temp),
                DestroyCount = new NativeReference<int>(0, Allocator.Temp),
            };
        }
        private static void DisposeCountingPolicy(CountingPolicy policy)
        {
            policy.NextValue.Dispose();
            policy.CreateCount.Dispose();
            policy.GetCount.Dispose();
            policy.ReleaseCount.Dispose();
            policy.DestroyCount.Dispose();
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Get_WhenEmpty_CallsCreateAndOnGet()
        {
            var policy = CreateCountingPolicy();
            using var pool = new NativePool<int, CountingPolicy>(policy, 4, Allocator.Temp);

            var value = pool.Get();

            Assert.AreEqual(0, value);
            Assert.AreEqual(1, policy.CreateCount.Value);
            Assert.AreEqual(1, policy.GetCount.Value);
            Assert.AreEqual(1, pool.CountAll);
            Assert.AreEqual(1, pool.CountActive);
            Assert.AreEqual(0, pool.CountInactive);

            DisposeCountingPolicy(policy);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Release_ThenGet_ReusesElementWithoutCallingCreateAgain()
        {
            var policy = CreateCountingPolicy();
            using var pool = new NativePool<int, CountingPolicy>(policy, 4, Allocator.Temp);

            var first = pool.Get();
            pool.Release(first);
            var second = pool.Get();

            Assert.AreEqual(first, second);
            Assert.AreEqual(1, policy.CreateCount.Value); // not called again
            Assert.AreEqual(1, policy.ReleaseCount.Value);
            Assert.AreEqual(2, policy.GetCount.Value);
            Assert.AreEqual(1, pool.CountAll);
            Assert.AreEqual(1, pool.CountActive);
            Assert.AreEqual(0, pool.CountInactive);

            DisposeCountingPolicy(policy);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Release_KeepsElementInactive_UntilGetAgain()
        {
            var policy = CreateCountingPolicy();
            using var pool = new NativePool<int, CountingPolicy>(policy, 4, Allocator.Temp);

            var value = pool.Get();
            pool.Release(value);

            Assert.AreEqual(1, pool.CountAll);
            Assert.AreEqual(0, pool.CountActive);
            Assert.AreEqual(1, pool.CountInactive);

            DisposeCountingPolicy(policy);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Clear_CallsOnDestroyForEveryInactiveElement_AndResetsCounts()
        {
            var policy = CreateCountingPolicy();
            using var pool = new NativePool<int, CountingPolicy>(policy, 4, Allocator.Temp);

            var a = pool.Get();
            var b = pool.Get();
            pool.Release(a);
            pool.Release(b);

            pool.Clear();

            Assert.AreEqual(2, policy.DestroyCount.Value);
            Assert.AreEqual(0, pool.CountAll);
            Assert.AreEqual(0, pool.CountInactive);

            DisposeCountingPolicy(policy);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Dispose_ClearsInactiveElements()
        {
            var policy = CreateCountingPolicy();
            var pool = new NativePool<int, CountingPolicy>(policy, 4, Allocator.Temp);

            var value = pool.Get();
            pool.Release(value);
            pool.Dispose();

            Assert.AreEqual(1, policy.DestroyCount.Value);

            DisposeCountingPolicy(policy);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void DefaultPolicy_Get_ReturnsDefaultValue()
        {
            using var pool = new NativePool<int, DefaultPolicy<int>>(new DefaultPolicy<int>(), 4, Allocator.Temp);

            var value = pool.Get();

            Assert.AreEqual(0, value);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void DefaultPolicy_ReleaseThenGet_ReusesElement()
        {
            using var pool = new NativePool<int, DefaultPolicy<int>>(new DefaultPolicy<int>(), 4, Allocator.Temp);

            var value = pool.Get();
            pool.Release(value);

            Assert.AreEqual(1, pool.CountAll);
            Assert.AreEqual(1, pool.CountInactive);

            pool.Get();

            Assert.AreEqual(1, pool.CountAll); // still just the one element, reused
        }
    }
}
