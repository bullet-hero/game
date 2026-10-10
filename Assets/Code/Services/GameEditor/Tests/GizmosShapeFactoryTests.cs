using BH.SDK.Transforms;
using BH.Services.GameEditor.Utils;
using NUnit.Framework;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Tests
{
    public class GizmosShapeFactoryTests
    {
        private const float SizeMultiplier = 1f;
        private static readonly float2 AxisX = new(1f, 0f);
        private static readonly float2 AxisY = new(0f, 1f);

        private static RectTransform2D Object(float scaleX, float scaleY)
            => new(new float2(2f, -1f), 0f, math.radians(35f), new float2(3f, 2f), new float2(scaleX, scaleY),
                new float2(0.5f), new float2(0.5f), new float2(0.3f, 0.7f));

        private static RectTransform2D Compose(RectTransform2D handle, RectTransform2D parent)
        {
            handle.Apply(parent);
            return handle;
        }

        // A mirrored object must not mirror its handles: an arrow points along the object's rotated +axis.
        [TestCase(1f, 1f)]
        [TestCase(-1f, 1f)]
        [TestCase(1f, -2f)]
        [TestCase(-0.5f, -3f)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ArrowHead_AnyScaleSign_PointsAlongTheRotatedAxisAtAConstantSize(float scaleX, float scaleY)
        {
            var self = Object(scaleX, scaleY);
            var unscale = GizmosMath.InverseScale(self.scale);
            var origin = new float2(0.4f, -0.2f);

            var center = Compose(GizmosShapeFactory.BuildCenterHandle(origin, unscale, 0f, SizeMultiplier), self);
            var headX = Compose(GizmosShapeFactory.BuildAxisArrowHead(origin, AxisX, unscale, 0f, SizeMultiplier),
                self);
            var headY = Compose(GizmosShapeFactory.BuildAxisArrowHead(origin, AxisY, unscale, 0f, SizeMultiplier),
                self);
            var reference = Compose(GizmosShapeFactory.BuildAxisArrowHead(origin, AxisX, new float2(1f), 0f,
                SizeMultiplier), RectTransform2D.Default);

            var worldX = math.normalize(headX.position - center.position);
            var worldY = math.normalize(headY.position - center.position);
            math.sincos(self.rotation, out var sin, out var cos);
            Assert.AreEqual(1f, math.dot(worldX, new float2(cos, sin)), 1e-4f, "X arrow direction");
            Assert.AreEqual(1f, math.dot(worldY, new float2(-sin, cos)), 1e-4f, "Y arrow direction");

            // Positive composed scale is what keeps the triangle's apex facing outward.
            Assert.Greater(headX.scale.x, 0f);
            Assert.Greater(headX.scale.y, 0f);
            Assert.AreEqual(reference.scale.x, headX.scale.x, 1e-4f, "on-screen size");
        }

        // A shaft is hit-tested by its composed scale, so it must stay positive under a mirrored object.
        [TestCase(-1f, 1f)]
        [TestCase(2f, -0.5f)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Shaft_MirroredObject_ComposesToAPositiveScale(float scaleX, float scaleY)
        {
            var self = Object(scaleX, scaleY);
            var unscale = GizmosMath.InverseScale(self.scale);

            var shaftX = Compose(GizmosShapeFactory.BuildAxisShaft(float2.zero, AxisX, unscale, 0f, SizeMultiplier),
                self);
            var shaftY = Compose(GizmosShapeFactory.BuildScaleShaft(float2.zero, AxisY, unscale, 0f, SizeMultiplier),
                self);

            Assert.Greater(math.cmin(shaftX.scale), 0f);
            Assert.Greater(math.cmin(shaftY.scale), 0f);
            Assert.Greater(shaftX.scale.x, shaftX.scale.y, "X shaft is long along X");
            Assert.Greater(shaftY.scale.y, shaftY.scale.x, "Y shaft is long along Y");
        }

        // Anchor arrows must follow the PARENT's axes, the ones an anchor drag is constrained along.
        [TestCase(1f, 1f)]
        [TestCase(-1f, 2f)]
        [TestCase(0.5f, -1.5f)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FrameRotation_ObjectRotatedAgainstParent_PointsAlongTheParentAxes(float scaleX, float scaleY)
        {
            var self = Object(scaleX, scaleY);
            var parentRotation = math.radians(-20f);
            var frame = parentRotation - self.rotation;
            var unscale = GizmosMath.InverseScale(self.scale);
            var origin = new float2(-0.3f, 0.6f);

            var center = Compose(GizmosShapeFactory.BuildCenterHandle(origin, unscale, 0f, SizeMultiplier, frame),
                self);
            var headX = Compose(
                GizmosShapeFactory.BuildAxisArrowHead(origin, AxisX, unscale, 0f, SizeMultiplier, frame),
                self);
            var headY = Compose(
                GizmosShapeFactory.BuildAxisArrowHead(origin, AxisY, unscale, 0f, SizeMultiplier, frame),
                self);
            var shaftX = Compose(GizmosShapeFactory.BuildAxisShaft(origin, AxisX, unscale, 0f, SizeMultiplier, frame),
                self);

            math.sincos(parentRotation, out var sin, out var cos);
            var parentX = new float2(cos, sin);
            var parentY = new float2(-sin, cos);
            Assert.AreEqual(1f, math.dot(math.normalize(headX.position - center.position), parentX), 1e-4f, "X arrow");
            Assert.AreEqual(1f, math.dot(math.normalize(headY.position - center.position), parentY), 1e-4f, "Y arrow");
            Assert.AreEqual(1f, math.dot(math.normalize(shaftX.position - center.position), parentX), 1e-4f, "X shaft");

            // The composed pieces are drawn and hit-tested in the parent's frame, at a positive scale.
            Assert.AreEqual(parentRotation, shaftX.rotation, 1e-4f);
            Assert.AreEqual(parentRotation, center.rotation, 1e-4f);
            Assert.Greater(math.cmin(shaftX.scale), 0f);
            Assert.Greater(shaftX.scale.x, shaftX.scale.y, "X shaft is long along the parent's X");
        }
    }
}