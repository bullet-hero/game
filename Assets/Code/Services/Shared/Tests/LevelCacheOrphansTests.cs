using System;
using System.Collections.Generic;
using BH.SDK.Models.Primitives;
using BH.Services.Shared.Levels;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    // THE REFUSAL IS THE POINT OF THIS FIXTURE. Statistics and backups are swept by comparing what is
    // on disk against a scan of every level source, and a scan comes back empty for reasons that have
    // nothing to do with the device owning no levels - a folder not created yet, a cancelled walk, a
    // source that threw. Treated as an answer, that deletes the player's entire history from a button
    // labelled as a cleanup.
    [TestFixture]
    internal class LevelCacheOrphansTests
    {
        private readonly List<LevelId> _output = new();

        private static LevelId Id(int n)
        {
            var bytes = new byte[16];
            bytes[0] = (byte)n;
            return new LevelId(new Guid(bytes));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryResolve_RefusesWhenNothingIsKnown()
        {
            var found = new List<LevelId> { Id(1), Id(2) };

            Assert.IsFalse(LevelCacheOrphans.TryResolve(Array.Empty<LevelId>(), found, _output));
            CollectionAssert.IsEmpty(_output);

            Assert.IsFalse(LevelCacheOrphans.TryResolve(null, found, _output));
            CollectionAssert.IsEmpty(_output);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryResolve_KeepsOnlyWhatNoSourceLists()
        {
            var known = new List<LevelId> { Id(1), Id(2) };
            var found = new List<LevelId> { Id(1), Id(3), Id(2), Id(4) };

            Assert.IsTrue(LevelCacheOrphans.TryResolve(known, found, _output));
            CollectionAssert.AreEquivalent(new[] { Id(3), Id(4) }, _output);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryResolve_ReportsNoOrphansWhenEveryFileHasItsLevel()
        {
            var known = new List<LevelId> { Id(1), Id(2) };
            var found = new List<LevelId> { Id(1), Id(2) };

            Assert.IsTrue(LevelCacheOrphans.TryResolve(known, found, _output));
            CollectionAssert.IsEmpty(_output);
        }

        // Deleting the same path twice logs a second failure that reads like a real one, so a
        // duplicated input must not produce a duplicated output.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryResolve_ReportsEachOrphanOnce()
        {
            var known = new List<LevelId> { Id(1) };
            var found = new List<LevelId> { Id(2), Id(2), Id(2) };

            Assert.IsTrue(LevelCacheOrphans.TryResolve(known, found, _output));
            Assert.AreEqual(1, _output.Count);
            Assert.AreEqual(Id(2), _output[0]);
        }

        // A device with levels and no kept files at all is an ordinary state, not a refusal.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryResolve_AcceptsAnEmptyFoundList()
        {
            var known = new List<LevelId> { Id(1) };

            Assert.IsTrue(LevelCacheOrphans.TryResolve(known, null, _output));
            CollectionAssert.IsEmpty(_output);

            Assert.IsTrue(LevelCacheOrphans.TryResolve(known, Array.Empty<LevelId>(), _output));
            CollectionAssert.IsEmpty(_output);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryResolve_RefusesWithNowhereToPutTheAnswer()
        {
            Assert.IsFalse(LevelCacheOrphans.TryResolve(new List<LevelId> { Id(1) },
                new List<LevelId> { Id(2) }, null));
        }
    }
}
