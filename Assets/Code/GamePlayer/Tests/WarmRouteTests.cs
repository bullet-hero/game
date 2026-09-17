using BH.GamePlayer.Bots.Warm.Models;
using NUnit.Framework;
using Unity.Mathematics;

namespace BH.GamePlayer.Tests
{
    // WHAT THE FOLLOWER ASKS THE ROUTE, EVERY FRAME OF EVERY PLAYTHROUGH. Three properties here are
    // not conveniences:
    //
    //   CLAMPING PAST EITHER END. Before the first waypoint nothing has started moving; past the last
    //   there is nothing left to dodge. Standing on the nearest planned point is right in both cases,
    //   and it is what removes a special case from the driver.
    //
    //   INTERPOLATING BETWEEN TWO POINTS. The plan says where to be at the ENDS of a slot, and the
    //   straight line between them is the only reading of it the avatar can walk - a target that
    //   jumped a whole slot would have it sprinting and stopping dead, several times a second. A
    //   DASHED leg is the exception: the dash is scaled to the distance the cursor asks for, so a
    //   paced target is refused as a dash outright and the aim is the leg's far end throughout.
    //
    //   THE DASH FLAG LEAVING a waypoint rather than arriving at one. It is what makes the lookup
    //   stateless: the frame-to-waypoint division already lands on the point a frame is leaving.

    /// <summary> <see cref="WarmRoute"/> - the product of a bake, as the follower reads it. </summary>
    [TestFixture]
    public class WarmRouteTests
    {
        private const float Tolerance = 1e-4f;
        private const int Stride = 10;

        private static WarmRoute Route(params WarmWaypoint[] waypoints)
            => new(waypoints, Stride, new WarmBakeKey(1234u, 60, 100), default);

        /// <summary> Three points ten frames apart, walking along x. </summary>
        private static WarmRoute Straight(bool dashAtFirst = false)
            => Route(
                new WarmWaypoint(0, new float2(0f, 0f), dashAtFirst),
                new WarmWaypoint(10, new float2(10f, 0f)),
                new WarmWaypoint(20, new float2(20f, 0f)));

        #region Empty

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Empty_AnswersNothingRatherThanThrowing()
        {
            var route = Route();

            Assert.IsTrue(route.IsEmpty);
            Assert.AreEqual(0, route.Count);
            Assert.IsFalse(route.TryGetPosition(0, out _));
            Assert.IsFalse(route.IsDashing(0));
            Assert.AreEqual(-1, route.IndexOfFrame(0));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Null_IsTreatedAsEmpty()
            => Assert.IsTrue(new WarmRoute(null, Stride, WarmBakeKey.Invalid, default).IsEmpty);

        #endregion

        #region Lookup

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void OnAWaypoint_IsExactlyThatWaypoint()
        {
            var route = Straight();

            Assert.IsTrue(route.TryGetPosition(10, out var position));
            Assert.AreEqual(10f, position.x, Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void BetweenTwoWaypoints_IsInterpolated()
        {
            var route = Straight();

            Assert.IsTrue(route.TryGetPosition(15, out var position));
            Assert.AreEqual(15f, position.x, Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void BeforeTheRoute_ClampsToItsStart()
        {
            var route = Straight();

            Assert.IsTrue(route.TryGetPosition(-500, out var position));
            Assert.AreEqual(0f, position.x, Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void PastTheRoute_ClampsToItsEnd()
        {
            var route = Straight();

            Assert.IsTrue(route.TryGetPosition(9999, out var position));
            Assert.AreEqual(20f, position.x, Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void OneWaypoint_IsStoodOnForever()
        {
            var route = Route(new WarmWaypoint(0, new float2(3f, 4f)));

            Assert.IsTrue(route.TryGetPosition(0, out var start));
            Assert.IsTrue(route.TryGetPosition(5000, out var later));
            Assert.AreEqual(start.x, later.x, Tolerance);
            Assert.AreEqual(start.y, later.y, Tolerance);
        }

        // Every frame of the level, in order, and the target never jumps: a discontinuity here is the
        // avatar being told to be somewhere it cannot walk to in one frame.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AcrossTheWholeRoute_TheTargetMovesSmoothly()
        {
            var route = Straight();
            var previous = float2.zero;

            for (var frame = 0; frame <= 20; frame++)
            {
                Assert.IsTrue(route.TryGetPosition(frame, out var position));
                if (frame > 0) Assert.LessOrEqual(math.distance(previous, position), 1f + Tolerance);
                previous = position;
            }
        }

        #endregion

        #region Dash

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Dashing_CoversTheSlotThatLeavesTheFlaggedWaypoint()
        {
            var route = Straight(dashAtFirst: true);

            Assert.IsTrue(route.IsDashing(0));
            Assert.IsTrue(route.IsDashing(9));
            Assert.IsFalse(route.IsDashing(10));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void DashingLeg_AimsAtItsFarEndRatherThanPacingAlongIt()
        {
            var route = Straight(dashAtFirst: true);

            Assert.IsTrue(route.TryGetPosition(0, out var launch));
            Assert.IsTrue(route.TryGetPosition(5, out var middle));

            // The whole leg from its first frame: the game scales a cursor dash to the distance it is
            // asked for, so a paced target is a dash that is refused outright.
            Assert.AreEqual(10f, launch.x, Tolerance);
            Assert.AreEqual(10f, middle.x, Tolerance);

            // And the leg AFTER it is paced as before - the rule is the flag's, not the route's.
            Assert.IsTrue(route.TryGetPosition(15, out var walked));
            Assert.AreEqual(15f, walked.x, Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void NoFlag_NeverDashes()
        {
            var route = Straight();
            for (var frame = 0; frame <= 25; frame++) Assert.IsFalse(route.IsDashing(frame));
        }

        // Stateless on purpose: asking twice about one frame answers the same thing both times, which
        // is what lets a route be followed again after a restart with nothing to reset. Turning the
        // span into a single press is the follower's job.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Dashing_IsNotConsumedByAsking()
        {
            var route = Straight(dashAtFirst: true);

            Assert.IsTrue(route.IsDashing(3));
            Assert.IsTrue(route.IsDashing(3));
        }

        #endregion

        #region Repair

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Set_RewritesAPointWithoutMovingTheFrames()
        {
            var route = Straight();
            route.Set(1, new WarmWaypoint(10, new float2(10f, 5f), true));

            Assert.AreEqual(5f, route[1].Position.y, Tolerance);
            Assert.AreEqual(10, route[1].Frame);
            Assert.IsTrue(route.IsDashing(10));

            // Through the follower's own lookup as well, on the leg that ARRIVES at the rewritten
            // point - that one is walked, so it is paced towards the new position rather than the old.
            Assert.IsTrue(route.TryGetPosition(9, out var position));
            Assert.AreEqual(4.5f, position.y, Tolerance);
        }

        #endregion

        #region Key

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Key_DiffersWithTheSeed()
            => Assert.AreNotEqual(new WarmBakeKey(1u, 60, 100), new WarmBakeKey(2u, 60, 100));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Key_DiffersWithTheLevelLength()
            => Assert.AreNotEqual(new WarmBakeKey(1u, 60, 100), new WarmBakeKey(1u, 60, 101));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Key_Invalid_NamesNoRun()
            => Assert.IsFalse(WarmBakeKey.Invalid.IsValid);

        #endregion
    }
}