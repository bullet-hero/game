using System.Collections.Generic;
using BH.SDK.Models.Events;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.Services.GameEditor.Timelines.Utils;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    /// <summary>
    /// The ghost grid a pending tap fit draws. It has exactly one failure mode worth a test - lying
    /// about what a commit would produce - so that is what these check: the preview's lines and the
    /// real grid's lines for the same numbers must be the same lines.
    /// </summary>
    [TestFixture]
    public class BeatTapPreviewSourceTests
    {
        private const int Framerate = 60;
        private const int Division = 1;

        private static List<int> PreviewFrames(in FrameSpan span, float bpm, float offset)
        {
            var source = new BeatTapPreviewSource();
            source.SetFit(span, bpm, offset, Framerate);

            var frames = new List<int>();
            foreach (var beat in ((ITimelineBeatSource)source).Beats) frames.Add(beat.Frame);
            return frames;
        }

        private static List<int> CommittedFrames(in FrameSpan span, float bpm, float offset)
        {
            var segments = new List<BeatSegment>
            {
                new(span, bpm, offset, LevelRules.DefaultBeatsPerBar, string.Empty, new Color4Value()),
            };

            var beats = new List<TimelineBeat>();
            TimelineBeatMath.CollectGlobal(segments, Framerate, Division,
                span.StartFrame, span.EndFrame, beats);

            var frames = new List<int>();
            foreach (var beat in beats) frames.Add(beat.Frame);
            return frames;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void SetFit_DrawsExactlyTheGridACommitWouldProduce()
        {
            var span = new FrameSpan(120, 600);

            CollectionAssert.AreEqual(CommittedFrames(span, 128f, 0.25f),
                PreviewFrames(span, 128f, 0.25f));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void SetFit_FractionalPhase_MatchesTheCommittedGrid()
        {
            // The half-frame phase is the whole reason Offset is a float; a preview that rounded it
            // differently from BeatMath would drift against the grid it is predicting.
            var span = new FrameSpan(0, 900);

            CollectionAssert.AreEqual(CommittedFrames(span, 137.3f, 0.5f),
                PreviewFrames(span, 137.3f, 0.5f));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void SetFit_StaysInsideItsOwnSpan()
        {
            var span = new FrameSpan(300, 240);
            var frames = PreviewFrames(span, 120f, 0f);

            Assert.IsNotEmpty(frames);
            foreach (var frame in frames)
            {
                Assert.GreaterOrEqual(frame, span.StartFrame);
                Assert.Less(frame, span.EndFrame);
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void SetFit_ThenClear_LeavesNothingDrawn()
        {
            var source = new BeatTapPreviewSource();
            source.SetFit(new FrameSpan(0, 600), 120f, 0f, Framerate);
            Assert.IsTrue(source.HasPreview);

            source.Clear();

            Assert.IsFalse(source.HasPreview);
            CollectionAssert.IsEmpty(((ITimelineBeatSource)source).Beats);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void SetFit_Twice_ReplacesRatherThanAccumulates()
        {
            // One pending fit at a time: every tap re-fits the whole take, so a source that appended
            // would draw every intermediate guess on top of the current one.
            var source = new BeatTapPreviewSource();
            var span = new FrameSpan(0, 600);

            source.SetFit(span, 120f, 0f, Framerate);
            var first = ((ITimelineBeatSource)source).Beats.Count;
            source.SetFit(span, 120f, 0f, Framerate);

            Assert.AreEqual(first, ((ITimelineBeatSource)source).Beats.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void BeatVersion_MovesOnEveryChange_SoTheDrawerRedraws()
        {
            // BeatGridDrawer redraws off this number alone; a fit that changed the lines without
            // moving it would leave the previous take's ghost on screen.
            var source = new BeatTapPreviewSource();
            var beats = (ITimelineBeatSource)source;
            var span = new FrameSpan(0, 600);

            var before = beats.BeatVersion;
            source.SetFit(span, 120f, 0f, Framerate);
            var afterFit = beats.BeatVersion;
            source.Clear();

            Assert.AreNotEqual(before, afterFit);
            Assert.AreNotEqual(afterFit, beats.BeatVersion);
        }
    }
}
