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
    /// The beat grid as a timeline sees it. Everything a drawer is handed is already in that
    /// timeline's own frame space, which is the whole point of this type - see its header.
    /// </summary>
    [TestFixture]
    public class TimelineBeatMathTests
    {
        private const int Framerate = 60;

        private static List<BeatSegment> Segments(params BeatSegment[] segments) => new(segments);

        private static BeatSegment Segment(int start, int end, float bpm = 120f, float offset = 0f,
            int beatsPerBar = 4) =>
            new(FrameSpan.FromBounds(start, end), bpm, offset, beatsPerBar, "test", new Color4Value());

        #region CollectGlobal

        // Frames are given as OFFSETS from the timeline's (or the span's) first frame - F puts
        // one on the timeline - so these read as distances rather than as raw frame numbers.
        private static int F(int offset) => FrameRules.MinFrame + offset;

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void CollectGlobal_MarksEveryBarStart()
        {
            var result = new List<TimelineBeat>();
            TimelineBeatMath.CollectGlobal(Segments(Segment(0, 240)), Framerate, 1, 0, 240, result);

            Assert.AreEqual(8, result.Count);
            Assert.IsTrue(result[0].IsDownbeat);
            Assert.IsFalse(result[1].IsDownbeat);
            Assert.IsFalse(result[3].IsDownbeat);
            Assert.IsTrue(result[4].IsDownbeat); // BeatsPerBar = 4
        }

        // Which line is a downbeat follows the segment's own first beat, not whichever line the
        // visible range happened to start on - a scrolled viewport must not shift the bars.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void CollectGlobal_DownbeatsDoNotFollowTheViewport()
        {
            var segments = Segments(Segment(0, 2400));

            var full = new List<TimelineBeat>();
            TimelineBeatMath.CollectGlobal(segments, Framerate, 1, 0, 2400, full);

            var windowed = new List<TimelineBeat>();
            TimelineBeatMath.CollectGlobal(segments, Framerate, 1, 100, 400, windowed);

            foreach (var beat in windowed)
            {
                var match = full.Find(candidate => candidate.Frame == beat.Frame);
                Assert.AreEqual(match.IsDownbeat, beat.IsDownbeat, $"frame {beat.Frame}");
            }
            Assert.Greater(windowed.Count, 0);
        }

        // With a division on, a bar still spans BeatsPerBar BEATS - not that many grid lines.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void CollectGlobal_Division_KeepsBarsOnRealBeats()
        {
            var result = new List<TimelineBeat>();
            TimelineBeatMath.CollectGlobal(Segments(Segment(0, 240, 120f, 0f, 2)), Framerate, 2, 0, 240, result);

            // 2 lines per beat, 2 beats per bar -> every fourth line is a downbeat.
            Assert.IsTrue(result[0].IsDownbeat);
            Assert.IsFalse(result[1].IsDownbeat);
            Assert.IsFalse(result[2].IsDownbeat);
            Assert.IsFalse(result[3].IsDownbeat);
            Assert.IsTrue(result[4].IsDownbeat);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CollectGlobal_CarriesTheSegmentColour()
        {
            var segment = Segment(0, 120);
            segment.Color4 = new Color4Value(1f, 0f, 0f, 1f);

            var result = new List<TimelineBeat>();
            TimelineBeatMath.CollectGlobal(Segments(segment), Framerate, 1, 0, 120, result);

            Assert.AreEqual(1f, result[0].Color.r);
            Assert.AreEqual(0f, result[0].Color.g);
        }

        #endregion

        #region CollectLocal

        // The rule this type exists for: a beat outside the bound thing's span does not exist on
        // that timeline, and what does exist is rebased into its own frame space.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void CollectLocal_RebasesAndDropsWhatIsOutside()
        {
            var result = new List<TimelineBeat>();
            TimelineBeatMath.CollectLocal(Segments(Segment(0, 600)), Framerate, 1,
                FrameSpan.FromBounds(100, 200), result);

            // The segment starts on the timeline's first frame, so its beats land on 1, 31, 61 ...
            // and the three inside [100, 200) are 121, 151 and 181 - twenty-one, fifty-one and
            // eighty-one frames into the span, which as LOCAL frames are those offsets past its own
            // first one.
            CollectionAssert.AreEqual(new[] { F(21), F(51), F(81) },
                result.ConvertAll(beat => beat.Frame));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CollectLocal_SpanOutsideEverySegment_IsEmpty()
        {
            var result = new List<TimelineBeat>();
            TimelineBeatMath.CollectLocal(Segments(Segment(0, 100)), Framerate, 1,
                FrameSpan.FromBounds(500, 600), result);

            CollectionAssert.IsEmpty(result);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CollectLocal_NoSegments_ClearsDestination()
        {
            var result = new List<TimelineBeat> { new(5, true, UnityEngine.Color.white) };
            TimelineBeatMath.CollectLocal(null, Framerate, 1, FrameSpan.FromBounds(0, 100), result);

            CollectionAssert.IsEmpty(result);
        }

        #endregion

        #region CollectFrames

        // What a drag snaps to comes out of the same collection the drawing does, so the two can
        // never disagree - the pairing TimelineMarkerMath's header warns about.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void CollectFrames_MatchesWhatIsDrawn()
        {
            var segments = Segments(Segment(0, 240, 174f, 5f));

            var drawn = new List<TimelineBeat>();
            TimelineBeatMath.CollectGlobal(segments, Framerate, 2, 0, 240, drawn);

            var snapped = new List<int>();
            TimelineBeatMath.CollectFrames(segments, Framerate, 2, 0, 240, snapped);

            CollectionAssert.AreEqual(drawn.ConvertAll(beat => beat.Frame), snapped);
        }

        #endregion

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void MaxGridPoints_IsRespected()
        {
            var result = new List<int>();
            TimelineBeatMath.CollectFrames(Segments(Segment(0, FrameRules.MaxFrameDuration - 1, 600f)),
                Framerate, 8, 0, FrameRules.MaxFrameDuration, result);

            Assert.LessOrEqual(result.Count, LevelRules.MaxBeatGridPoints);
        }
    }
}
