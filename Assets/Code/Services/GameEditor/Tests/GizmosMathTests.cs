using BH.Services.GameEditor.Utils;
using BH.Shared.Transforms;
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
    }
}
