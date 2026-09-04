using System.Collections.Generic;
using BH.Services.GameEditor.Timelines.Utils;
using NUnit.Framework;
using UnityEngine;

namespace BH.Services.GameEditor.Tests
{
    /// <summary>
    /// The bar ruler: numbering a beat grid, and thinning it down to what fits. The cases that matter
    /// are the ones a level with a real tempo map produces - a stretch the map does not cover, and a
    /// zoom coarse enough that beats stop being labelled at all.
    /// </summary>
    public class TimelineBarRulerTests
    {
        /// <summary> A grid handed over verbatim - the drawers' own source is rebuilt per redraw. </summary>
        private sealed class FakeBeatSource : ITimelineBeatSource
        {
            private readonly List<TimelineBeat> _beats = new();

            public int BeatVersion { get; private set; }
            public IReadOnlyList<TimelineBeat> Beats => _beats;

            /// <summary> A steady grid: <paramref name="count"/> beats every
            /// <paramref name="framesPerBeat"/> frames, a downbeat every <paramref name="perBar"/>. </summary>
            public FakeBeatSource Fill(int count, int framesPerBeat, int perBar, int startFrame = 0)
            {
                _beats.Clear();
                for (var i = 0; i < count; i++)
                    _beats.Add(new TimelineBeat(startFrame + i * framesPerBeat, i % perBar == 0, Color.white));

                BeatVersion++;
                return this;
            }
        }

        // ==================== Numbering ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void BuildNumbers_CountsBarsAndBeatsFromOne()
        {
            var beats = new FakeBeatSource().Fill(9, 30, 4).Beats;
            var bars = new int[beats.Count];
            var inBar = new int[beats.Count];

            TimelineBarRulerMath.BuildNumbers(beats, bars, inBar);

            Assert.AreEqual(new[] { 1, 1, 1, 1, 2, 2, 2, 2, 3 }, bars);
            Assert.AreEqual(new[] { 1, 2, 3, 4, 1, 2, 3, 4, 1 }, inBar);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void MeasureBeatsPerBar_ReadsItOffTheFirstTwoDownbeats()
        {
            Assert.AreEqual(4, TimelineBarRulerMath.MeasureBeatsPerBar(
                new FakeBeatSource().Fill(9, 30, 4).Beats));
            Assert.AreEqual(3, TimelineBarRulerMath.MeasureBeatsPerBar(
                new FakeBeatSource().Fill(9, 30, 3).Beats));

            // A grid with fewer than two downbeats has nothing to measure and takes the default.
            Assert.AreEqual(TimelineBarRulerMath.DefaultBeatsPerBar,
                TimelineBarRulerMath.MeasureBeatsPerBar(new FakeBeatSource().Fill(2, 30, 99).Beats));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SelectStride_DoublesLikeBarsDo()
        {
            Assert.AreEqual(1, TimelineBarRulerMath.SelectStride(0.4f));
            Assert.AreEqual(1, TimelineBarRulerMath.SelectStride(1f));
            Assert.AreEqual(2, TimelineBarRulerMath.SelectStride(1.2f));
            Assert.AreEqual(4, TimelineBarRulerMath.SelectStride(3f));
            Assert.AreEqual(16, TimelineBarRulerMath.SelectStride(9f));
        }

        // ==================== Collecting ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryCollect_CloseZoom_LabelsEveryBeat()
        {
            var index = new TimelineBarIndex(new FakeBeatSource().Fill(16, 30, 4));
            var labels = new List<BarLabel>();

            Assert.IsTrue(index.TryCollect(0, 450, 20f, labels, out var withBeat));
            Assert.IsTrue(withBeat);
            Assert.AreEqual(16, labels.Count);
            Assert.AreEqual(0, labels[0].Frame);
            Assert.AreEqual(1, labels[0].Bar);
            Assert.AreEqual(1, labels[0].Beat);
            Assert.AreEqual(2, labels[4].Bar);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryCollect_CoarseZoom_LabelsWholeBarsOnly()
        {
            var index = new TimelineBarIndex(new FakeBeatSource().Fill(64, 30, 4));
            var labels = new List<BarLabel>();

            // A whole bar is 120 frames; asking for 200 between labels cannot keep beats.
            Assert.IsTrue(index.TryCollect(0, 1890, 200f, labels, out var withBeat));
            Assert.IsFalse(withBeat);

            foreach (var label in labels)
            {
                Assert.AreEqual(1, label.Beat, "a bar label must sit on a downbeat");
                Assert.AreEqual(0, label.Frame % 120);
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryCollect_OutsideTheTempoMap_CollectsNothing()
        {
            // This is what makes an unmapped intro fall back to a timecode rather than draw nothing.
            var index = new TimelineBarIndex(new FakeBeatSource().Fill(8, 30, 4, startFrame: 1000));
            var labels = new List<BarLabel>();

            Assert.IsFalse(index.TryCollect(0, 500, 20f, labels, out _));
            Assert.AreEqual(0, labels.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryCollect_NoTempoMapAtAll_CollectsNothing()
        {
            var index = new TimelineBarIndex(new FakeBeatSource().Fill(0, 30, 4));
            var labels = new List<BarLabel>();

            Assert.IsFalse(index.TryCollect(0, 500, 20f, labels, out _));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryCollect_IsIndependentOfWhereTheWindowStarts()
        {
            // Scrolling must not renumber the labels or move them onto different beats.
            var index = new TimelineBarIndex(new FakeBeatSource().Fill(64, 30, 4));
            var wide = new List<BarLabel>();
            var narrow = new List<BarLabel>();

            index.TryCollect(0, 1890, 200f, wide, out _);
            index.TryCollect(600, 1200, 200f, narrow, out _);

            foreach (var label in narrow)
            {
                var found = false;
                foreach (var other in wide)
                    if (other.Frame == label.Frame && other.Bar == label.Bar)
                        found = true;

                Assert.IsTrue(found, "frame " + label.Frame + " bar " + label.Bar);
            }
        }
    }
}
