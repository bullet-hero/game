using System.Collections.Generic;
using BH.Services.GameEditor.Timelines.Utils;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    /// <summary>
    /// TimelineSnapMath. The property that matters most is the one the pixel threshold exists for:
    /// the same distance IN FRAMES snaps when zoomed in and does not when zoomed out, because what
    /// the author aims with is the cursor, not the timeline's own units.
    /// </summary>
    [TestFixture]
    public class TimelineSnapMathTests
    {
        private const float ThresholdPx = 10f;

        // Exactly what BaseTimelineView.RebuildSnapCandidates does: collect, then seal.
        private static List<int> Candidates(params int[] frames)
        {
            var list = new List<int>();
            for (var i = 0; i < frames.Length; i++) TimelineSnapMath.AddCandidate(list, frames[i]);
            TimelineSnapMath.Seal(list);
            return list;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Seal_SortsAndDeduplicates()
        {
            var list = Candidates(30, 10, 20, 10);

            Assert.AreEqual(new[] { 10, 20, 30 }, list.ToArray());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Seal_DegenerateCounts_AreLeftAlone()
        {
            var empty = new List<int>();
            TimelineSnapMath.Seal(empty);
            Assert.AreEqual(0, empty.Count);

            var single = new List<int> { 7 };
            TimelineSnapMath.Seal(single);
            Assert.AreEqual(new[] { 7 }, single.ToArray());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Seal_EveryFrameEqual_CollapsesToOne()
        {
            // The AfterBeat import's own shape: hundreds of objects sharing one start frame. The
            // compaction has to survive a run that reaches the end of the list.
            var list = Candidates(5, 5, 5, 5, 5);

            Assert.AreEqual(new[] { 5 }, list.ToArray());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TrySnap_NoCandidates_RoundsAndReportsNoSnap()
        {
            var hit = TimelineSnapMath.TrySnap(12.4f, Candidates(), 20f, ThresholdPx, out var snapped);

            Assert.IsFalse(hit);
            Assert.AreEqual(12, snapped);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TrySnap_PicksTheNearestCandidate()
        {
            // 0.4 frames past 20 at 20px per frame is 8px - inside the 10px magnet, and nearer to
            // 20 than to either neighbour.
            var hit = TimelineSnapMath.TrySnap(20.4f, Candidates(10, 20, 40), 20f, ThresholdPx, out var snapped);

            Assert.IsTrue(hit);
            Assert.AreEqual(20, snapped);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TrySnap_ThresholdIsMeasuredInPixels_NotFrames()
        {
            var candidates = Candidates(20);

            // One whole frame away, twice. Zoomed in a frame is 20px wide, so it stays inside the
            // 10px magnet; zoomed out it is 2px, so the same frame distance is way outside it.
            Assert.IsTrue(TimelineSnapMath.TrySnap(20.4f, candidates, 20f, ThresholdPx, out _),
                "zoomed in, 0.4 frames is 8px and should snap");
            Assert.IsFalse(TimelineSnapMath.TrySnap(28f, candidates, 2f, ThresholdPx, out _),
                "zoomed out, 8 frames is 16px and should not");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TrySnap_OutsideThreshold_KeepsTheRoundedInput()
        {
            var hit = TimelineSnapMath.TrySnap(35.7f, Candidates(10, 20), 20f, ThresholdPx, out var snapped);

            Assert.IsFalse(hit);
            Assert.AreEqual(36, snapped);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TrySnapSpan_TheCloserEdgeWins()
        {
            // Start is 3 frames from candidate 10, end (57 + 5 = 62) is 2 from candidate 60 - so the
            // whole span moves to put its END on 60, which is what butting one clip against the next
            // actually feels like.
            var hit = TimelineSnapMath.TrySnapSpan(57f, 5, Candidates(10, 60), 20f, 100f, out var start);

            Assert.IsTrue(hit);
            Assert.AreEqual(55, start);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void TrySnapSpan_OnlyTheStartIsInRange_SnapsTheStart()
        {
            var hit = TimelineSnapMath.TrySnapSpan(10.3f, 5, Candidates(10), 20f, ThresholdPx, out var start);

            Assert.IsTrue(hit);
            Assert.AreEqual(10, start);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TrySnapSpan_NothingInRange_KeepsTheRoundedStart()
        {
            var hit = TimelineSnapMath.TrySnapSpan(41.6f, 5, Candidates(10, 100), 20f, ThresholdPx, out var start);

            Assert.IsFalse(hit);
            Assert.AreEqual(42, start);
        }
    }
}
