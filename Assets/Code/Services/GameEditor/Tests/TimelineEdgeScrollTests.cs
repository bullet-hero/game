using BH.Services.GameEditor.Timelines.Utils;
using NUnit.Framework;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Tests
{
    /// <summary>
    /// TimelineEdgeScroll - how fast a timeline scrolls while a clip or a selection box is dragged
    /// near its edge. Pure, so the whole band/ramp/clamp table is exercised without a pointer.
    /// </summary>
    [TestFixture]
    public class TimelineEdgeScrollTests
    {
        private const float Tolerance = 1e-4f;

        private static readonly float2 Viewport = new(400f, 200f);
        private const float Band = 40f;
        private const float Speed = 600f;

        private static float2 Resolve(float x, float y)
            => TimelineEdgeScroll.ResolveVelocity(new float2(x, y), Viewport, Band, Speed);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheMiddle_ScrollsNothing()
        {
            var velocity = Resolve(200f, 100f);

            Assert.AreEqual(0f, velocity.x, Tolerance);
            Assert.AreEqual(0f, velocity.y, Tolerance);
        }

        // The band's INNER boundary is where it starts, and it starts at zero - a step there would
        // make the view jump the moment the pointer crossed a line the author cannot see.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheBandsInnerEdge_IsStillZero()
        {
            Assert.AreEqual(0f, Resolve(Band, 100f).x, Tolerance);
            Assert.AreEqual(0f, Resolve(Viewport.x - Band, 100f).x, Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void EachEdge_ScrollsTowardsItself()
        {
            Assert.Less(Resolve(5f, 100f).x, 0f, "near the left edge the view travels back");
            Assert.Greater(Resolve(Viewport.x - 5f, 100f).x, 0f, "near the right edge it travels on");
            Assert.Less(Resolve(200f, 5f).y, 0f);
            Assert.Greater(Resolve(200f, Viewport.y - 5f).y, 0f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void HalfwayIntoTheBand_IsHalfSpeed()
        {
            Assert.AreEqual(-Speed * 0.5f, Resolve(Band * 0.5f, 100f).x, Tolerance);
        }

        // A captured pointer may leave the viewport entirely, and the speed has to stop there rather
        // than grow with the distance - otherwise a finger lifted off the panel edge sends the view
        // to the end of the level.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void OutsideTheViewport_IsCappedAtFullSpeed()
        {
            Assert.AreEqual(-Speed, Resolve(-500f, 100f).x, Tolerance);
            Assert.AreEqual(Speed, Resolve(Viewport.x + 500f, 100f).x, Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void BothAxesAnswerIndependently()
        {
            var corner = Resolve(5f, Viewport.y - 5f);

            Assert.Less(corner.x, 0f);
            Assert.Greater(corner.y, 0f);
        }

        // A band wider than half the viewport would have its two ends overlap and fight; capping it
        // keeps the answer continuous as a panel is dragged narrower.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ABandWiderThanTheViewport_IsCappedAtHalfOfIt()
        {
            var narrow = new float2(20f, 200f);

            var middle = TimelineEdgeScroll.ResolveVelocity(new float2(10f, 100f), narrow, 500f, Speed);
            var edge = TimelineEdgeScroll.ResolveVelocity(new float2(0f, 100f), narrow, 500f, Speed);

            Assert.AreEqual(0f, middle.x, Tolerance, "the middle of a narrow viewport is still still");
            Assert.AreEqual(-Speed, edge.x, Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ADegenerateSetup_AnswersZero()
        {
            Assert.AreEqual(float2.zero,
                TimelineEdgeScroll.ResolveVelocity(new float2(5f, 5f), Viewport, 0f, Speed));
            Assert.AreEqual(float2.zero,
                TimelineEdgeScroll.ResolveVelocity(new float2(5f, 5f), Viewport, Band, 0f));
            Assert.AreEqual(float2.zero,
                TimelineEdgeScroll.ResolveVelocity(new float2(5f, 5f), float2.zero, Band, Speed));
        }
    }
}
