using System.Collections.Generic;
using BH.Core.Services;
using BH.Core.Services.Pools;
using BH.SDK.Models.Primitives;
using NUnit.Framework;

namespace BH.Core.Tests
{
    // A POOL THAT HANDS OUT A DUPLICATE ID IS A CRASH, and the two concrete pools here have each
    // reached that state a different way. `EffectId` is Guid-backed, so the obvious
    // `CreateNew() => new()` resolved to `Guid.Empty` every single time - which is `EffectId.Null` -
    // and every avatar past the first effect threw out of `NativeHashMap.Add` on a duplicate key and
    // aborted the creation silently. Its own source carries that note; this is the test.
    //
    // `InframeObjectIdPool` counts DOWNWARD from `ObjectId.MaxInframeValue`, because an inframe id
    // has to stay out of the level's own namespace (which mints upward from 1) - a pool that walked
    // up would collide with authored content the moment a level got large enough, which is exactly
    // the kind of bug that only appears on somebody else's level.
    //
    // The base is a free list, so the third property worth pinning is the one that makes it a POOL
    // rather than a counter: a returned id comes back out before a new one is minted, and returning
    // something that was never taken changes nothing.

    /// <summary> BaseIdPool's take/return cycle, and that each concrete pool mints ids that are
    /// genuinely distinct and out of the level's own range. </summary>
    public class IdPoolTests
    {
        private static ResourceSettings Settings()
            => UnityEngine.ScriptableObject.CreateInstance<ResourceSettings>();

        #region Objects

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ObjectPool_MintsDistinctIds()
        {
            var pool = new InframeObjectIdPool(Settings());
            var seen = new HashSet<ObjectId>();

            for (var i = 0; i < 64; i++)
                Assert.IsTrue(seen.Add(pool.Get()), $"the pool handed out a duplicate on take {i}");
        }

        // Inframe ids live at the TOP of the range and count down; the level's own counter mints
        // upward from 1. A pool walking the wrong way collides with authored content on a big level
        // and nowhere else.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ObjectPool_MintsFromTheInframeRangeAndCountsDown()
        {
            var pool = new InframeObjectIdPool(Settings());

            var first = pool.Get();
            var second = pool.Get();

            Assert.AreEqual(ObjectId.MaxInframeValue, first.value, "the first id is not the top of the range");
            Assert.Less(second.value, first.value, "the counter walks upward, into the level's own namespace");
            Assert.IsTrue(first.IsInframe(), "the first id is not an inframe one");
            Assert.IsTrue(second.IsInframe());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ObjectPool_ReusesWhatWasReturnedBeforeMintingAgain()
        {
            var pool = new InframeObjectIdPool(Settings());

            var first = pool.Get();
            var second = pool.Get();

            pool.Return(first);

            Assert.AreEqual(first, pool.Get(), "a returned id was not reused - the pool is a counter");
            Assert.AreNotEqual(second, pool.Get(), "an id still in use was handed out again");
        }

        // Returning something never taken has to be a no-op: the pool would otherwise grow a free
        // entry that was never minted, and hand out an id somebody else already holds.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ObjectPool_IgnoresAReturnOfSomethingItNeverGaveOut()
        {
            var pool = new InframeObjectIdPool(Settings());

            var taken = pool.Get();
            pool.Return(new ObjectId(12345));

            Assert.AreNotEqual(taken, pool.Get(), "a foreign return let the pool re-issue a live id");
        }

        // Returning the same id twice must leave ONE entry in the free list, or the next two takes
        // answer with the same id.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ObjectPool_IgnoresADoubleReturn()
        {
            var pool = new InframeObjectIdPool(Settings());

            var id = pool.Get();
            pool.Return(id);
            pool.Return(id);

            Assert.AreEqual(id, pool.Get());
            Assert.AreNotEqual(id, pool.Get(), "the id was queued twice and handed out twice");
        }

        #endregion

        #region Effects

        // THE ONE WITH A SHIPPED BUG BEHIND IT. `new()` on a Guid-backed id is `Guid.Empty`, so the
        // pool used to answer with `EffectId.Null` for every take after the first free one.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EffectPool_MintsDistinctNonNullIds()
        {
            var pool = new InframeEffectIdPool(Settings());
            var seen = new HashSet<EffectId>();

            for (var i = 0; i < 32; i++)
            {
                var id = pool.Get();

                Assert.AreNotEqual(EffectId.Null, id,
                    $"take {i} answered with Null - CreateNew resolves to the struct default again");
                Assert.IsTrue(seen.Add(id), $"the pool handed out a duplicate on take {i}");
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EffectPool_ReusesWhatWasReturned()
        {
            var pool = new InframeEffectIdPool(Settings());

            var id = pool.Get();
            pool.Return(id);

            Assert.AreEqual(id, pool.Get());
        }

        #endregion
    }
}
