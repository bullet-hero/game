using System.Collections.Generic;
using BH.SDK.Models.Events;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.Services.GameEditor.Timelines.Utils;
using NUnit.Framework;
using UnityEngine;
using BH.SDK.Rules;

namespace BH.Services.GameEditor.Tests
{
    /// <summary>
    /// Covers TimelineMarkerMath - the global-to-local frame conversion MarkersDrawer's three
    /// timelines feed on. The clipping half is the point: a marker outside the bound thing's span
    /// must not exist on a local timeline, not merely scroll off it.
    /// </summary>
    public class TimelineMarkerMathTests
    {
        private static Marker Make(int frame, float r = 1f, float g = 1f, float b = 1f, float a = 1f) =>
            new("m" + frame, string.Empty, new Color4Value(r, g, b, a), frame);

        // Frames are given as OFFSETS from the timeline's (or the span's) first frame - F puts
        // one on the timeline - so these read as distances rather than as raw frame numbers.
        private static int F(int offset) => FrameRules.MinFrame + offset;

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CollectGlobal_KeepsFramesColorsAndOrder()
        {
            var source = new List<Marker> { Make(3, 1f, 0f, 0f), Make(10, 0f, 1f, 0f), Make(42, 0f, 0f, 1f) };
            var destination = new List<TimelineMarker>();

            TimelineMarkerMath.CollectGlobal(source, destination);

            Assert.AreEqual(3, destination.Count);
            Assert.AreEqual(3, destination[0].Frame);
            Assert.AreEqual(10, destination[1].Frame);
            Assert.AreEqual(42, destination[2].Frame);
            Assert.AreEqual(new Color(1f, 0f, 0f, 1f), destination[0].Color);
            Assert.AreEqual(new Color(0f, 0f, 1f, 1f), destination[2].Color);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CollectLocal_RebasesOntoSpanStart()
        {
            var source = new List<Marker> { Make(100), Make(105), Make(119) };
            var destination = new List<TimelineMarker>();

            TimelineMarkerMath.CollectLocal(source, new FrameSpan(100, 20), destination);

            Assert.AreEqual(3, destination.Count);
            Assert.AreEqual(F(0), destination[0].Frame);
            Assert.AreEqual(F(5), destination[1].Frame);
            Assert.AreEqual(F(19), destination[2].Frame);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CollectLocal_DropsMarkersOutsideSpan()
        {
            // 99 is before the span, 120 is its exclusive end boundary - a half-open [100, 120)
            // covers 100..119, so both of those are outside and only 110 survives.
            var source = new List<Marker> { Make(99), Make(110), Make(120), Make(500) };
            var destination = new List<TimelineMarker>();

            TimelineMarkerMath.CollectLocal(source, new FrameSpan(100, 20), destination);

            Assert.AreEqual(1, destination.Count);
            Assert.AreEqual(F(10), destination[0].Frame);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CollectLocal_SpanOnTheFirstFrameIsIdentity()
        {
            var source = new List<Marker> { Make(F(0)), Make(F(7)) };
            var destination = new List<TimelineMarker>();

            TimelineMarkerMath.CollectLocal(source, new FrameSpan(FrameRules.MinFrame, 100), destination);

            Assert.AreEqual(2, destination.Count);
            Assert.AreEqual(F(0), destination[0].Frame);
            Assert.AreEqual(F(7), destination[1].Frame);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Collect_EmptyAndNullSourcesYieldNothing()
        {
            var destination = new List<TimelineMarker>();

            TimelineMarkerMath.CollectGlobal(new List<Marker>(), destination);
            Assert.AreEqual(0, destination.Count);

            TimelineMarkerMath.CollectGlobal(null, destination);
            Assert.AreEqual(0, destination.Count);

            TimelineMarkerMath.CollectLocal(null, new FrameSpan(0, 10), destination);
            Assert.AreEqual(0, destination.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Collect_ClearsDestinationFirst()
        {
            // Every view calls these on a full rebuild, reusing one list - accumulating instead of
            // replacing would leave a removed marker on screen until the view itself is recreated.
            var destination = new List<TimelineMarker> { new(999, Color.magenta) };

            TimelineMarkerMath.CollectGlobal(new List<Marker> { Make(4) }, destination);
            Assert.AreEqual(1, destination.Count);
            Assert.AreEqual(4, destination[0].Frame);

            TimelineMarkerMath.CollectLocal(new List<Marker> { Make(50) }, new FrameSpan(10, 5), destination);
            Assert.AreEqual(0, destination.Count);
        }
    }
}
