using BH.GamePlayer.Utils;
using BH.SDK;
using BH.Shared;
using BH.SDK.Transforms;
using NUnit.Framework;
using Unity.Mathematics;

namespace BH.GamePlayer.Tests
{
    // THE BROADPHASE AND THE TWO SPACE CONVERSIONS. LocalToGlobal - the narrowphase's own mapping -
    // is pinned by ColliderMappingTests against the render matrix and is deliberately not repeated
    // here; what is left is everything that runs BEFORE a triangle test and decides whether one
    // happens at all.
    //
    // GetAABB is the pre-check every collision job runs per object, so an AABB smaller than the
    // shape it wraps means bullets that pass through the player. It has to account for SIZE, SCALE,
    // PIVOT and ROTATION - a rotated rect no longer fits inside its own FullSize, and pivot is what
    // decides where `position` actually sits on the rect.
    //
    // ClampCircleInRect is the avatar's own bound (the screen limit it cannot leave), and its two
    // interesting cases are both degenerate: a circle wider than the rect must resolve to the
    // centre rather than to a negative bound, and a rotated rect must clamp along its OWN axes.

    public class CollisionUtilsTests
    {
        private const float Tolerance = 1e-4f;

        private static RectTransform2D Rect(float2 position, float rotation = 0f,
            float2? size = null, float2? scale = null, float2? pivot = null)
            => new(position, defaults.layer, rotation,
                size ?? new float2(1f, 1f), scale ?? new float2(1f, 1f),
                defaults.anchor_min, defaults.anchor_max, pivot ?? defaults.pivot);

        // ------------------------------------------------------------------------------------
        // GetAABB
        // ------------------------------------------------------------------------------------

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetAABB_FromCentreAndRadius_IsTheSquareAroundTheCircle()
        {
            var aabb = CollisionUtils.GetAABB(new float2(2f, -3f), 0.5f);

            Assert.AreEqual(1.5f, aabb.Min.x, Tolerance);
            Assert.AreEqual(-3.5f, aabb.Min.y, Tolerance);
            Assert.AreEqual(2.5f, aabb.Max.x, Tolerance);
            Assert.AreEqual(-2.5f, aabb.Max.y, Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetAABB_OfAnUnrotatedRect_IsThatRect()
        {
            var aabb = Rect(float2.zero).GetAABB();

            Assert.AreEqual(-0.5f, aabb.Min.x, Tolerance);
            Assert.AreEqual(-0.5f, aabb.Min.y, Tolerance);
            Assert.AreEqual(0.5f, aabb.Max.x, Tolerance);
            Assert.AreEqual(0.5f, aabb.Max.y, Tolerance);
        }

        /// <summary> A rotated rect no longer fits inside its own FullSize - the box has to grow. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetAABB_OfARotatedRect_GrowsToTheDiagonal()
        {
            var aabb = Rect(float2.zero, math.PI * 0.25f).GetAABB();
            var halfDiagonal = 0.5f * math.sqrt(2f);

            Assert.AreEqual(-halfDiagonal, aabb.Min.x, Tolerance);
            Assert.AreEqual(halfDiagonal, aabb.Max.x, Tolerance);
            Assert.AreEqual(-halfDiagonal, aabb.Min.y, Tolerance);
            Assert.AreEqual(halfDiagonal, aabb.Max.y, Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetAABB_TakesBothSizeAndScale()
        {
            var aabb = Rect(float2.zero, size: new float2(2f, 1f), scale: new float2(3f, 4f)).GetAABB();

            Assert.AreEqual(6f, aabb.Extents.x, Tolerance);
            Assert.AreEqual(4f, aabb.Extents.y, Tolerance);
        }

        // `position` is the PIVOT point, not the centre - which is why an object with an off-centre
        // pivot has its box hanging off its position rather than around it. The narrowphase makes
        // the same assumption, and a broadphase that disagreed would reject hits the triangle test
        // would have found.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetAABB_HangsTheBoxOffThePivotRatherThanTheCentre()
        {
            var aabb = Rect(float2.zero, pivot: float2.zero).GetAABB();

            Assert.AreEqual(0f, aabb.Min.x, Tolerance);
            Assert.AreEqual(0f, aabb.Min.y, Tolerance);
            Assert.AreEqual(1f, aabb.Max.x, Tolerance);
            Assert.AreEqual(1f, aabb.Max.y, Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetAABB_MovesWithThePosition()
        {
            var aabb = Rect(new float2(10f, -10f)).GetAABB();

            Assert.AreEqual(9.5f, aabb.Min.x, Tolerance);
            Assert.AreEqual(-10.5f, aabb.Min.y, Tolerance);
            Assert.AreEqual(10.5f, aabb.Max.x, Tolerance);
            Assert.AreEqual(-9.5f, aabb.Max.y, Tolerance);
        }

        // ------------------------------------------------------------------------------------
        // GlobalToLocal
        // ------------------------------------------------------------------------------------

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GlobalToLocal_ThePositionItself_IsTheLocalOrigin()
        {
            var transform = Rect(new float2(5f, 7f), math.PI * 0.5f, scale: new float2(2f, 2f));

            transform.GlobalToLocal(new float2(5f, 7f), 1f, out var localCentre, out var localRadius);

            Assert.AreEqual(0f, localCentre.x, Tolerance);
            Assert.AreEqual(0f, localCentre.y, Tolerance);
            Assert.AreEqual(0.5f, localRadius, Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GlobalToLocal_UndoesTheRotationAndTheScale()
        {
            var transform = Rect(new float2(5f, 0f), math.PI * 0.5f, scale: new float2(2f, 2f));

            // Two world units "up" from the object, which its own rotation turns into +x.
            transform.GlobalToLocal(new float2(5f, 2f), 1f, out var localCentre, out _);

            Assert.AreEqual(1f, localCentre.x, Tolerance);
            Assert.AreEqual(0f, localCentre.y, Tolerance);
        }

        // A circle stays a circle in local space, so a non-uniform scale has to pick ONE divisor -
        // and it is the smaller absolute axis, which grows the local radius rather than shrinking
        // it. Erring the other way would make a squashed object miss along its narrow axis.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GlobalToLocal_UnderNonUniformScale_TakesTheSmallerAxisForTheRadius()
        {
            var transform = Rect(float2.zero, scale: new float2(4f, 2f));

            transform.GlobalToLocal(float2.zero, 1f, out _, out var localRadius);

            Assert.AreEqual(0.5f, localRadius, Tolerance);
        }

        /// <summary> A mirrored object covers as much ground as an unmirrored one. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GlobalToLocal_UnderNegativeScale_KeepsThePositiveRadius()
        {
            var transform = Rect(float2.zero, scale: new float2(-2f, -2f));

            transform.GlobalToLocal(float2.zero, 1f, out _, out var localRadius);

            Assert.AreEqual(0.5f, localRadius, Tolerance);
        }

        // ------------------------------------------------------------------------------------
        // ClampCircleInRect
        // ------------------------------------------------------------------------------------

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ClampCircleInRect_ACircleAlreadyInside_IsNotMoved()
        {
            var rect = Rect(float2.zero, size: new float2(10f, 10f));

            var clamped = CollisionUtils.ClampCircleInRect(new float2(1f, -2f), 0.5f, rect);

            Assert.AreEqual(1f, clamped.x, Tolerance);
            Assert.AreEqual(-2f, clamped.y, Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ClampCircleInRect_ACircleOutside_LandsItsEdgeOnTheBoundary()
        {
            var rect = Rect(float2.zero, size: new float2(10f, 10f));

            var clamped = CollisionUtils.ClampCircleInRect(new float2(50f, 0f), 1f, rect);

            // Half the rect is 5, minus the radius: the CENTRE stops one radius short of the edge.
            Assert.AreEqual(4f, clamped.x, Tolerance);
            Assert.AreEqual(0f, clamped.y, Tolerance);
        }

        // A circle wider than the rect has no legal position at all, and the bound goes negative if
        // nothing stops it - which would clamp the avatar to the WRONG side of the centre, i.e. it
        // would flip across the screen rather than sit still.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ClampCircleInRect_ACircleWiderThanTheRect_CollapsesOntoTheCentre()
        {
            var rect = Rect(new float2(3f, 4f), size: new float2(1f, 1f));

            var clamped = CollisionUtils.ClampCircleInRect(new float2(50f, 50f), 10f, rect);

            Assert.AreEqual(3f, clamped.x, Tolerance);
            Assert.AreEqual(4f, clamped.y, Tolerance);
        }

        /// <summary> A rotated rect clamps along its own axes, not along the world's. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ClampCircleInRect_ARotatedRect_ClampsAlongItsOwnAxes()
        {
            var rect = Rect(float2.zero, math.PI * 0.5f, size: new float2(10f, 2f));

            // The rect is turned a quarter turn, so its long axis now runs along world Y.
            var clamped = CollisionUtils.ClampCircleInRect(new float2(0f, 50f), 0f, rect);

            Assert.AreEqual(0f, clamped.x, Tolerance);
            Assert.AreEqual(5f, clamped.y, Tolerance);
        }
    }
}
