using System.Collections.Generic;
using BH.Core;
using BH.GameEditor.Operations.Beat;
using BH.GameEditor.Utils;
using BH.SDK.Models;
using BH.SDK.Models.Events;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.SDK.Utils;
using NUnit.Framework;

namespace BH.GameEditor.Tests
{
    /// <summary>
    /// The beat-grid operations' own logic: what refuses an overlap, what a cut does to the phase,
    /// and that every Undo puts back exactly what was there. Beat segments never reach LevelState
    /// (editor-only data, like Markers), so a default one is all these need.
    /// </summary>
    [TestFixture]
    public class BeatSegmentOperationTests
    {
        private const int Framerate = 60;

        private static Level LevelWith(params BeatSegment[] segments)
        {
            var level = new Level();
            level.Settings.Framerate = Framerate;
            foreach (var segment in segments) level.Game.Events.Beats.Add(segment);
            return level;
        }

        private static BeatSegment Segment(int start, int end, float bpm = 120f, float offset = 0f) =>
            new(FrameSpan.FromBounds(start, end), bpm, offset, LevelRules.DefaultBeatsPerBar,
                "test", new Color4Value());

        #region Add / Remove

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Add_InsertsSortedByStart()
        {
            var level = LevelWith(Segment(500, 600));
            var state = default(LevelState);

            var operation = new OpLevelBeatAdd();
            operation.Init(FrameSpan.FromBounds(100, 200));
            operation.Redo(level, null, ref state);

            Assert.AreEqual(2, level.Game.Events.Beats.Count);
            Assert.AreEqual(100, level.Game.Events.Beats[0].Span.StartFrame);
            Assert.AreEqual(500, level.Game.Events.Beats[1].Span.StartFrame);
        }

        // Overlapping segments are a graph-level defect (GraphRule.BeatSegmentsOverlap), so the edit
        // that would create one refuses instead of authoring a level that fails validation.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Add_OverlappingSpan_IsRefused()
        {
            var level = LevelWith(Segment(100, 300));
            var state = default(LevelState);

            var operation = new OpLevelBeatAdd();
            operation.Init(FrameSpan.FromBounds(200, 400));

            operation.Redo(level, null, ref state);

            Assert.AreEqual(1, level.Game.Events.Beats.Count);

            // A refused Redo must leave Undo with nothing to do - not remove the segment that was
            // already there and happens to be the only one left.
            operation.Undo(level, null, ref state);
            Assert.AreEqual(1, level.Game.Events.Beats.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Add_RedoAfterUndo_ReusesTheSameInstance()
        {
            var level = LevelWith();
            var state = default(LevelState);

            var operation = new OpLevelBeatAdd();
            operation.Init(FrameSpan.FromBounds(0, 100), 128f, 3.5f, 3);

            operation.Redo(level, null, ref state);
            var first = level.Game.Events.Beats[0];

            operation.Undo(level, null, ref state);
            Assert.AreEqual(0, level.Game.Events.Beats.Count);

            operation.Redo(level, null, ref state);
            Assert.AreSame(first, level.Game.Events.Beats[0]);
            Assert.AreEqual(128f, level.Game.Events.Beats[0].Bpm);
            Assert.AreEqual(3.5f, level.Game.Events.Beats[0].Offset);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Remove_UndoRestoresTheSameInstance()
        {
            var segment = Segment(100, 200);
            var level = LevelWith(segment);
            var state = default(LevelState);

            var operation = new OpLevelBeatRemove();
            operation.Init(100);

            operation.Redo(level, null, ref state);
            Assert.AreEqual(0, level.Game.Events.Beats.Count);

            operation.Undo(level, null, ref state);
            Assert.AreSame(segment, level.Game.Events.Beats[0]);
        }

        #endregion

        #region Span

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Span_Move_KeepsListSortedAndUndoes()
        {
            var level = LevelWith(Segment(0, 100), Segment(400, 500));
            var state = default(LevelState);

            var operation = new OpLevelBeatSpan();
            operation.Init(0, FrameSpan.FromBounds(600, 700));

            operation.Redo(level, null, ref state);
            Assert.AreEqual(400, level.Game.Events.Beats[0].Span.StartFrame);
            Assert.AreEqual(600, level.Game.Events.Beats[1].Span.StartFrame);

            operation.Undo(level, null, ref state);
            Assert.AreEqual(0, level.Game.Events.Beats[0].Span.StartFrame);
            Assert.AreEqual(400, level.Game.Events.Beats[1].Span.StartFrame);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Span_OverlappingNeighbour_IsRefused()
        {
            var level = LevelWith(Segment(0, 100), Segment(400, 500));
            var state = default(LevelState);

            var operation = new OpLevelBeatSpan();
            operation.Init(0, FrameSpan.FromBounds(0, 450));

            operation.Redo(level, null, ref state);

            Assert.AreEqual(100, level.Game.Events.Beats[0].Span.EndFrame);
        }

        // Growing a segment over its own current span is not an overlap with itself.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Span_GrowingIntoFreeSpace_IsApplied()
        {
            var level = LevelWith(Segment(0, 100), Segment(400, 500));
            var state = default(LevelState);

            var operation = new OpLevelBeatSpan();
            operation.Init(0, FrameSpan.FromBounds(0, 400));
            operation.Redo(level, null, ref state);

            Assert.AreEqual(400, level.Game.Events.Beats[0].Span.EndFrame);
        }

        #endregion

        #region Split

        // The phase is measured from a segment's own start, so the right half needs its own number
        // for the grid to keep landing on the same frames. 120 BPM at 60 fps is a beat every 30
        // frames; cutting at 45 leaves the right half half a beat out of phase.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SplitOffset_KeepsTheGridInPlace()
        {
            Assert.AreEqual(15f, OpLevelBeatSplit.SplitOffset(0f, 0, 45, 30f), 1e-4f);
            Assert.AreEqual(0f, OpLevelBeatSplit.SplitOffset(0f, 0, 60, 30f), 1e-4f);
            Assert.AreEqual(5f, OpLevelBeatSplit.SplitOffset(5f, 0, 30, 30f), 1e-4f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Split_BothHalvesHoldTheSameBeatFrames()
        {
            var level = LevelWith(Segment(0, 200, 120f, 7f));
            var state = default(LevelState);

            var before = new List<int>();
            BeatMath.CollectBeats(level.Game.Events.Beats, Framerate, before);

            var operation = new OpLevelBeatSplit();
            operation.Init(0, 45);
            operation.Redo(level, null, ref state);

            Assert.AreEqual(2, level.Game.Events.Beats.Count);
            Assert.AreEqual(45, level.Game.Events.Beats[0].Span.EndFrame);
            Assert.AreEqual(45, level.Game.Events.Beats[1].Span.StartFrame);

            var after = new List<int>();
            BeatMath.CollectBeats(level.Game.Events.Beats, Framerate, after);

            CollectionAssert.AreEqual(before, after);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Split_Undo_RestoresOneSegment()
        {
            var level = LevelWith(Segment(0, 200, 120f, 7f));
            var state = default(LevelState);

            var operation = new OpLevelBeatSplit();
            operation.Init(0, 45);
            operation.Redo(level, null, ref state);
            operation.Undo(level, null, ref state);

            Assert.AreEqual(1, level.Game.Events.Beats.Count);
            Assert.AreEqual(0, level.Game.Events.Beats[0].Span.StartFrame);
            Assert.AreEqual(200, level.Game.Events.Beats[0].Span.EndFrame);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Split_OutsideTheSegment_DoesNothing()
        {
            var level = LevelWith(Segment(100, 200));
            var state = default(LevelState);

            var operation = new OpLevelBeatSplit();
            operation.Init(100, 300);

            operation.Redo(level, null, ref state);

            Assert.AreEqual(1, level.Game.Events.Beats.Count);
        }

        #endregion

        #region Field operations

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Bpm_RedoAndUndo()
        {
            var level = LevelWith(Segment(0, 100, 120f));
            var state = default(LevelState);

            var operation = new OpLevelBeatBpm();
            operation.Init(0, 174f);

            operation.Redo(level, null, ref state);
            Assert.AreEqual(174f, level.Game.Events.Beats[0].Bpm);

            operation.Undo(level, null, ref state);
            Assert.AreEqual(120f, level.Game.Events.Beats[0].Bpm);
        }

        // Every field operation addresses its segment by start frame, so one aimed at a frame no
        // segment starts on is a no-op rather than a crash - an undo stack can be replayed against a
        // level whose segment an operation below it already removed.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FieldOperation_UnknownSegment_IsNoOp()
        {
            var level = LevelWith(Segment(0, 100, 120f));
            var state = default(LevelState);

            var operation = new OpLevelBeatOffset();
            operation.Init(999, 5f);

            operation.Redo(level, null, ref state);
            operation.Undo(level, null, ref state);

            Assert.AreEqual(0f, level.Game.Events.Beats[0].Offset);
        }

        #endregion

        #region BeatSegmentUtils

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryBuildFreeSpan_StopsAtTheNextSegment()
        {
            var beats = new List<BeatSegment> { Segment(300, 400) };

            Assert.IsTrue(BeatSegmentUtils.TryBuildFreeSpan(beats, 100, 1000, 10_000, out var span));
            Assert.AreEqual(100, span.StartFrame);
            Assert.AreEqual(300, span.EndFrame);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryBuildFreeSpan_InsideAnExistingSegment_Fails()
        {
            var beats = new List<BeatSegment> { Segment(300, 400) };

            Assert.IsFalse(BeatSegmentUtils.TryBuildFreeSpan(beats, 350, 100, 10_000, out _));
        }

        // The playhead landing inside a segment is ordinary once a level has a few of them, so
        // "create one here" walks past whatever covers it rather than refusing - that refusal read
        // as a dead button.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FindFreeStart_SkipsPastCoveringSegments()
        {
            var beats = new List<BeatSegment> { Segment(0, 100), Segment(100, 200), Segment(400, 500) };

            Assert.AreEqual(200, BeatSegmentUtils.FindFreeStart(beats, 50, 10_000));
            Assert.AreEqual(200, BeatSegmentUtils.FindFreeStart(beats, 150, 10_000));
            Assert.AreEqual(300, BeatSegmentUtils.FindFreeStart(beats, 300, 10_000));
            Assert.AreEqual(500, BeatSegmentUtils.FindFreeStart(beats, 450, 10_000));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FindFreeStart_NothingFreeBeforeTheLevelEnds_ReturnsMinusOne()
        {
            var beats = new List<BeatSegment> { Segment(0, 1000) };

            Assert.AreEqual(-1, BeatSegmentUtils.FindFreeStart(beats, 500, 1000));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryBuildFreeSpan_ClampsToTheLevelEnd()
        {
            Assert.IsTrue(BeatSegmentUtils.TryBuildFreeSpan(null, 900, 1000, 1000, out var span));
            Assert.AreEqual(1000, span.EndFrame);
        }

        #endregion
    }
}
