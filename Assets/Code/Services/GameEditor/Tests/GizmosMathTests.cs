using BH.Services.GameEditor.Utils;
using BH.SDK.Transforms;
using NUnit.Framework;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Tests
{
    public class GizmosMathTests
    {
        private static bool ApproximatelyEqual(float2 a, float2 b, float epsilon = 1e-4f)
            => math.abs(a.x - b.x) < epsilon && math.abs(a.y - b.y) < epsilon;

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void WorldDeltaToLocal_NoRotationOrScale_ReturnsSameDelta()
        {
            var parent = RectTransform2D.Default;
            var delta = new float2(2f, -3f);

            var result = GizmosMath.WorldDeltaToLocal(parent, delta);

            Assert.IsTrue(ApproximatelyEqual(delta, result));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void WorldDeltaToLocal_ParentScaled_DividesByScale()
        {
            var parent = RectTransform2D.Default;
            parent.scale = new float2(2f, 4f);
            var delta = new float2(4f, 8f);

            var result = GizmosMath.WorldDeltaToLocal(parent, delta);

            Assert.IsTrue(ApproximatelyEqual(new float2(2f, 2f), result));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void WorldDeltaToLocal_ParentRotated90Degrees_RotatesDeltaBack()
        {
            var parent = RectTransform2D.Default;
            parent.rotation = math.PI / 2f;
            var delta = new float2(1f, 0f);

            var result = GizmosMath.WorldDeltaToLocal(parent, delta);

            // Un-rotating a world delta that moved "right" by the parent's +90deg rotation should
            // land back on the parent's own local +X axis... i.e. rotating (1,0) by -90deg -> (0,-1).
            Assert.IsTrue(ApproximatelyEqual(new float2(0f, -1f), result));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void WorldDeltaToAnchorDelta_DividesByParentFullSize()
        {
            var parent = RectTransform2D.Default;
            parent.size = new float2(10f, 20f);
            parent.scale = new float2(1f, 1f);
            var delta = new float2(5f, 10f);

            var result = GizmosMath.WorldDeltaToAnchorDelta(parent, delta);

            Assert.IsTrue(ApproximatelyEqual(new float2(0.5f, 0.5f), result));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void WorldDeltaToPivotDelta_DividesByOwnFullSize()
        {
            var self = RectTransform2D.Default;
            self.size = new float2(4f, 8f);
            self.scale = new float2(1f, 1f);
            var delta = new float2(2f, 2f);

            var result = GizmosMath.WorldDeltaToPivotDelta(self, delta);

            Assert.IsTrue(ApproximatelyEqual(new float2(0.5f, 0.25f), result));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SnapFloat2_RoundsToNearestStep()
        {
            var result = GizmosMath.SnapFloat2(new float2(0.37f, -0.61f), 0.25f);

            Assert.IsTrue(ApproximatelyEqual(new float2(0.25f, -0.5f), result));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SnapFloat2_ZeroStep_ReturnsValueUnchanged()
        {
            var value = new float2(0.123f, 4.56f);

            var result = GizmosMath.SnapFloat2(value, 0f);

            Assert.IsTrue(ApproximatelyEqual(value, result));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SnapFloat_RoundsToNearestStep()
        {
            Assert.AreEqual(0.1f, GizmosMath.SnapFloat(0.12f, 0.1f), 1e-5f);
            Assert.AreEqual(0.2f, GizmosMath.SnapFloat(0.16f, 0.1f), 1e-5f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SnapAngleRadians_SnapsToDegreeStepConvertedToRadians()
        {
            var step = math.radians(15f);
            var angle = math.radians(20f);

            var result = GizmosMath.SnapAngleRadians(angle, step);

            Assert.AreEqual(math.radians(15f), result, 1e-4f);
        }

        // ==================== Mirrored, rotated and degenerate parents ====================

        private static RectTransform2D Transform(float2 position, float rotation, float2 size, float2 scale,
            float2 pivot)
            => new(position, 0f, rotation, size, scale, new float2(0.5f), new float2(0.5f), pivot);

        // Moving the anchor by the delta must move the parent's anchor point by that world delta.
        [TestCase(1f, 1f)]
        [TestCase(-2f, 1f)]
        [TestCase(1.5f, -0.5f)]
        [TestCase(-1f, -3f)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void WorldDeltaToAnchorDelta_AnyScaleSign_MovesTheAnchorPointByTheDelta(float scaleX, float scaleY)
        {
            var parent = Transform(new float2(3f, -2f), math.radians(30f), new float2(10f, 4f),
                new float2(scaleX, scaleY), new float2(0.3f, 0.6f));
            var anchor = new float2(0.25f, 0.7f);
            var delta = new float2(1.5f, -0.7f);

            var moved = anchor + GizmosMath.WorldDeltaToAnchorDelta(parent, delta);

            var travelled = parent.GetAlignmentPoint(moved) - parent.GetAlignmentPoint(anchor);
            Assert.IsTrue(ApproximatelyEqual(delta, travelled), travelled.ToString());
        }

        // A zero extent (a group node's defaults.size, a scale animated through zero) moves nothing.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void WorldDeltaTo_ZeroExtent_ReturnsZeroInsteadOfInfinity()
        {
            var delta = new float2(2f, -3f);
            var zeroSize = Transform(float2.zero, 0.3f, float2.zero, new float2(1f), new float2(0.5f));
            var zeroScaleX = Transform(float2.zero, 0f, new float2(1f), new float2(0f, 2f), new float2(0.5f));

            Assert.IsTrue(ApproximatelyEqual(float2.zero, GizmosMath.WorldDeltaToAnchorDelta(zeroSize, delta)));
            Assert.IsTrue(ApproximatelyEqual(float2.zero, GizmosMath.WorldDeltaToPivotDelta(zeroSize, delta)));
            Assert.IsTrue(ApproximatelyEqual(new float2(0f, -1.5f), GizmosMath.WorldDeltaToLocal(zeroScaleX, delta)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void InverseScale_KeepsTheSignAndStaysFinite()
        {
            var result = GizmosMath.InverseScale(new float2(-2f, 0f));

            Assert.AreEqual(-0.5f, result.x, 1e-6f);
            Assert.AreEqual(1f / SelectionBorderMath.MinScale, result.y, 1e-2f);
        }

        // The handle, composed back onto the object as its child, must sit on the parent's anchor point.
        [TestCase(1f, 1f)]
        [TestCase(-1f, 1f)]
        [TestCase(-2f, -0.5f)]
        [TestCase(3f, -1f)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AnchorHandleLocal_ComposedOntoTheObject_LandsOnTheParentAnchor(float scaleX, float scaleY)
        {
            var parent = Transform(new float2(-1f, 4f), math.radians(-20f), new float2(8f, 6f),
                new float2(1.5f, -1f), new float2(0.5f));
            var self = Transform(new float2(2f, 1f), math.radians(50f), new float2(3f, 0.5f),
                new float2(scaleX, scaleY), new float2(0.2f, 0.9f));
            var anchor = new float2(0.1f, 0.8f);

            var handle = Transform(GizmosMath.AnchorHandleLocal(self, parent, anchor), 0f, new float2(1f),
                new float2(1f), new float2(0.5f));
            handle.Apply(self);

            var expected = parent.GetAlignmentPoint(anchor);
            Assert.IsTrue(ApproximatelyEqual(expected, handle.position), handle.position + " vs " + expected);
        }
    }
}
