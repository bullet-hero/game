using System.Collections.Generic;
using BH.SDK.Models.Keyframes;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Utils;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    // The scan is what the Resolved foldout's keyframe indicator is built on, and two of its
    // properties are the reason it exists rather than a call to KeyTrackMultiEdit.FindIndexByFrame:
    // it answers three questions in one pass, and it does not assume the track is sorted.

    [TestFixture]
    public class KeyPresenceMathTests
    {
        private static List<Keyframe> Track(params int[] frames)
        {
            var list = new List<Keyframe>(frames.Length);
            foreach (var frame in frames) list.Add(new Keyframe { Frame = frame });
            return list;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Scan_NullTrack_ReportsNothing()
        {
            var scan = KeyPresenceMath.Scan<Keyframe>(null, 10);

            Assert.IsFalse(scan.Exists);
            Assert.IsFalse(scan.HasPrev);
            Assert.IsFalse(scan.HasNext);
            Assert.AreEqual(0, scan.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Scan_EmptyTrack_ReportsNothing()
        {
            var scan = KeyPresenceMath.Scan(Track(), 10);

            Assert.IsFalse(scan.Exists);
            Assert.AreEqual(0, scan.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Scan_ExactHit_ExistsAndTheKeyIsNeitherNeighbour()
        {
            var scan = KeyPresenceMath.Scan(Track(0, 10, 20), 10);

            Assert.IsTrue(scan.Exists);
            Assert.IsTrue(scan.HasPrev);
            Assert.AreEqual(0, scan.PrevFrame);
            Assert.IsTrue(scan.HasNext);
            Assert.AreEqual(20, scan.NextFrame);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Scan_BeforeFirstKey_HasNextOnly()
        {
            var scan = KeyPresenceMath.Scan(Track(10, 20), 5);

            Assert.IsFalse(scan.Exists);
            Assert.IsFalse(scan.HasPrev);
            Assert.IsTrue(scan.HasNext);
            Assert.AreEqual(10, scan.NextFrame);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Scan_AfterLastKey_HasPrevOnly()
        {
            var scan = KeyPresenceMath.Scan(Track(10, 20), 30);

            Assert.IsFalse(scan.Exists);
            Assert.IsTrue(scan.HasPrev);
            Assert.AreEqual(20, scan.PrevFrame);
            Assert.IsFalse(scan.HasNext);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Scan_BetweenKeys_PicksTheImmediateNeighbours()
        {
            var scan = KeyPresenceMath.Scan(Track(0, 10, 20, 30), 15);

            Assert.IsFalse(scan.Exists);
            Assert.AreEqual(10, scan.PrevFrame);
            Assert.AreEqual(20, scan.NextFrame);
        }

        // The whole reason this is a linear scan: the SDK pins frame UNIQUENESS per track
        // (RuleCollectionUnique) and says nothing about order, so an imported or hand-edited level
        // may hold any order at all. A binary search reports the wrong state on exactly this input.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Scan_UnsortedTrack_StillCorrect()
        {
            var scan = KeyPresenceMath.Scan(Track(30, 0, 20, 10), 15);

            Assert.IsFalse(scan.Exists);
            Assert.AreEqual(10, scan.PrevFrame);
            Assert.AreEqual(20, scan.NextFrame);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Scan_UnsortedTrack_FindsAnExactHitWhereverItSits()
        {
            var scan = KeyPresenceMath.Scan(Track(30, 20, 10, 0), 10);

            Assert.IsTrue(scan.Exists);
            Assert.AreEqual(0, scan.PrevFrame);
            Assert.AreEqual(20, scan.NextFrame);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Scan_SingleKeyOnTheFrame_HasNoNeighbours()
        {
            var scan = KeyPresenceMath.Scan(Track(10), 10);

            Assert.IsTrue(scan.Exists);
            Assert.IsFalse(scan.HasPrev);
            Assert.IsFalse(scan.HasNext);
            Assert.AreEqual(1, scan.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void StateOf_EmptyTrack_IsDefault()
            => Assert.AreEqual(ResolvedRowState.Default,
                KeyPresenceMath.StateOf(KeyPresenceMath.Scan(Track(), 10)));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void StateOf_KeyOnTheFrame_IsKey()
            => Assert.AreEqual(ResolvedRowState.Key,
                KeyPresenceMath.StateOf(KeyPresenceMath.Scan(Track(0, 10), 10)));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void StateOf_BetweenTwoKeys_IsTween()
            => Assert.AreEqual(ResolvedRowState.Tween,
                KeyPresenceMath.StateOf(KeyPresenceMath.Scan(Track(0, 20), 10)));

        // The distinction the four states exist for: no key here, but the value is an authored one
        // being held - not the engine default.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void StateOf_PastTheLastKey_IsHold()
            => Assert.AreEqual(ResolvedRowState.Hold,
                KeyPresenceMath.StateOf(KeyPresenceMath.Scan(Track(0, 10), 20)));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void StateOf_BeforeTheFirstKey_IsHold()
            => Assert.AreEqual(ResolvedRowState.Hold,
                KeyPresenceMath.StateOf(KeyPresenceMath.Scan(Track(10, 20), 5)));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Aggregate_SameState_KeepsIt()
            => Assert.AreEqual(ResolvedRowState.Key,
                KeyPresenceMath.Aggregate(ResolvedRowState.Key, ResolvedRowState.Key));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Aggregate_DifferentStates_IsMixed()
            => Assert.AreEqual(ResolvedRowState.Mixed,
                KeyPresenceMath.Aggregate(ResolvedRowState.Key, ResolvedRowState.Tween));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Aggregate_MixedStaysMixed()
            => Assert.AreEqual(ResolvedRowState.Mixed,
                KeyPresenceMath.Aggregate(ResolvedRowState.Mixed, ResolvedRowState.Key));
    }
}
