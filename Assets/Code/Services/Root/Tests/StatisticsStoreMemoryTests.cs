using System;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.Services.Root.Services;
using NUnit.Framework;

namespace BH.Services.Root.Tests
{
    // THE IN-MEMORY HALF, AND THE FLUSH IS DELIBERATELY LEFT ALONE. Everything this store writes
    // goes to the REAL persistentDataPath - `stats/statistics.json` and one file per level - which
    // in the Editor is the author's own history. A test that exercised a write would either clobber
    // it or, worse, prove the write gate works only by destroying the thing the gate protects. So
    // what is covered here is the half that decides WHAT gets written and never the writing:
    // the cache, the created flag, the dirty set, and the two guards that keep a Null id out of
    // both. `IsLoaded` is checked as a starting state for the same reason - it is the flag whose
    // failure overwrites a real history with an empty one, and reading it costs nothing.
    //
    // The file loader is null on purpose: nothing reached from here touches it. The one thing that
    // does reach the disk is `GetOrCreate`'s `File.Exists` probe, which is a READ and is what the
    // created flag means - "this device has never stored anything for this level".

    /// <summary> StatisticsStore's cache, its created flag, its dirty set and the identity it
    /// remembers - everything decided before a byte is written. </summary>
    public class StatisticsStoreMemoryTests
    {
        private static StatisticsStore Store() => new(null);

        private static LevelId Fresh() => new(Guid.NewGuid());

        #region The cache

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetOrCreate_OnALevelNeverSeen_CreatesItAndSaysSo()
        {
            var store = Store();
            var levelId = Fresh();

            var stats = store.GetOrCreate(levelId, out var created);

            Assert.IsNotNull(stats);
            Assert.IsTrue(created, "a level with no file on disk did not report as created");
            Assert.AreEqual(levelId, stats.LevelId);
            Assert.AreEqual(1, store.CachedLevelCount);
        }

        // The second call is the one the distinct-levels counter depends on: a cached level was not
        // created, whatever the disk says.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetOrCreate_Twice_AnswersTheSameInstanceAndCreatesNothing()
        {
            var store = Store();
            var levelId = Fresh();

            var first = store.GetOrCreate(levelId, out _);
            var second = store.GetOrCreate(levelId, out var created);

            Assert.AreSame(first, second);
            Assert.IsFalse(created, "a cached level counted as created a second time");
            Assert.AreEqual(1, store.CachedLevelCount);
        }

        // A Null id is what an unidentified level answers with, and a file named after Guid.Empty is
        // a history nothing can ever be matched back to.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetOrCreate_OnANullId_CreatesNothingAtAll()
        {
            var store = Store();

            var stats = store.GetOrCreate(LevelId.Null, out var created);

            Assert.IsNull(stats);
            Assert.IsFalse(created);
            Assert.AreEqual(0, store.CachedLevelCount);
        }

        // What a list calls per row, per keystroke: memory only, and false rather than a read.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryGet_AnswersFromMemoryAlone()
        {
            var store = Store();
            var levelId = Fresh();

            Assert.IsFalse(store.TryGet(levelId, out _), "an unseen level answered from memory");

            var created = store.GetOrCreate(levelId, out _);

            Assert.IsTrue(store.TryGet(levelId, out var cached));
            Assert.AreSame(created, cached);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TwoLevels_AreCachedIndependently()
        {
            var store = Store();
            var first = Fresh();
            var second = Fresh();

            Assert.AreNotSame(store.GetOrCreate(first, out _), store.GetOrCreate(second, out _));
            Assert.AreEqual(2, store.CachedLevelCount);
        }

        #endregion

        #region The dirty set

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AFreshStore_HasNothingToWriteAndHasNotLoaded()
        {
            var store = Store();

            Assert.IsFalse(store.HasPendingWrites);
            Assert.IsFalse(store.IsLoaded,
                "the store claims to have read the device file before anything read it");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void MarkingEitherHalfDirty_IsAPendingWrite()
        {
            var global = Store();
            global.MarkGlobalDirty();
            Assert.IsTrue(global.HasPendingWrites);

            var level = Store();
            level.MarkLevelDirty(Fresh());
            Assert.IsTrue(level.HasPendingWrites);
        }

        // The same guard as GetOrCreate's, on the other end: a Null id in the dirty set is a write
        // queued against a file that names nothing.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void MarkLevelDirty_IgnoresANullId()
        {
            var store = Store();

            store.MarkLevelDirty(LevelId.Null);

            Assert.IsFalse(store.HasPendingWrites);
        }

        // Marking the same level twice is one write, since the set is a set.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void MarkLevelDirty_IsIdempotent()
        {
            var store = Store();
            var levelId = Fresh();

            store.MarkLevelDirty(levelId);
            store.MarkLevelDirty(levelId);

            Assert.IsTrue(store.HasPendingWrites);
        }

        #endregion

        #region The remembered identity

        // COPIED, NEVER ALIASED. A level's name is an IString the editor goes on editing, and the
        // statistics file exists precisely so a level whose folder was deleted can still be named -
        // sharing the instance would let a later edit rewrite history that is supposed to be a
        // record of what was played.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void RememberIdentity_CopiesTheNameRatherThanHoldingIt()
        {
            var store = Store();
            var stats = store.GetOrCreate(Fresh(), out _);
            var name = new StringValue("Original");

            store.RememberIdentity(stats, name, new Version(1, 2, 3));

            name.Value = "Renamed";

            Assert.AreNotSame(name, stats.LevelName);
            Assert.AreEqual("Original", ((StringValue)stats.LevelName).Value,
                "the stored name followed a later edit of the level's own");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void RememberIdentity_CopiesTheVersionRatherThanHoldingIt()
        {
            var store = Store();
            var stats = store.GetOrCreate(Fresh(), out _);
            var version = new Version(1, 2, 3);

            store.RememberIdentity(stats, null, version);

            Assert.AreNotSame(version, stats.LevelVersion);
            Assert.AreEqual(version, stats.LevelVersion);
        }

        // Null means "nothing new to say about this half", not "forget it" - a run that knows the
        // version but not the name must not erase the name.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void RememberIdentity_LeavesWhateverItIsNotGiven()
        {
            var store = Store();
            var stats = store.GetOrCreate(Fresh(), out _);

            store.RememberIdentity(stats, new StringValue("Name"), new Version(1, 0, 0));
            store.RememberIdentity(stats, null, null);

            Assert.AreEqual("Name", ((StringValue)stats.LevelName).Value);
            Assert.AreEqual(new Version(1, 0, 0), stats.LevelVersion);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void RememberIdentity_OnNothing_IsANoOp()
        {
            Assert.DoesNotThrow(() => Store().RememberIdentity(null, new StringValue("x"), new Version(1, 0)));
        }

        #endregion
    }
}
