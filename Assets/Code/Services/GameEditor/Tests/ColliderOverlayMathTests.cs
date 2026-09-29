using BH.SDK;
using BH.SDK.Models.Values;
using BH.Services.GameEditor.Utils;
using BH.Shared;
using BH.SDK.Transforms;
using NUnit.Framework;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Tests
{
    /// <summary>
    /// ColliderOverlayMath - the collider overlays' arithmetic. Two properties are worth pinning: the
    /// transform handed to an overlay is the target's own with ONLY the layer moved (anything else
    /// changed there would put the fill somewhere the collider is not), and culling is generous in
    /// the one direction that matters - a collider reaching past its own rect must survive it, since
    /// an overlay wrongly culled reads as "there is no collider here".
    /// </summary>
    [TestFixture]
    public class ColliderOverlayMathTests
    {
        private const float Epsilon = 1e-4f;

        private static RectTransform2D MakeTransform(float2 position, float2 size)
            => new(position, 7f, math.radians(30f), size, new float2(2f, 3f),
                defaults.anchor_min, defaults.anchor_max, defaults.pivot);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void BuildTransform_ChangesTheLayerAndNothingElse()
        {
            var source = MakeTransform(new float2(3f, -4f), new float2(2f, 5f));
            var result = ColliderOverlayMath.BuildTransform(source, 1400f);

            Assert.AreEqual(1400f, result.layer, Epsilon);
            Assert.AreEqual(source.position, result.position);
            Assert.AreEqual(source.rotation, result.rotation, Epsilon);
            Assert.AreEqual(source.size, result.size);
            Assert.AreEqual(source.scale, result.scale);
            Assert.AreEqual(source.pivot, result.pivot);
            Assert.AreEqual(source.anchorMin, result.anchorMin);
            Assert.AreEqual(source.anchorMax, result.anchorMax);

            // the source is taken by value - an overlay must not retime the object it is drawing
            Assert.AreEqual(7f, source.layer, Epsilon);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveColor_KeepsOneHueAndClampsTheAlpha()
        {
            // The setting's own alpha (0.9) must not leak in: only its RGB is shared with the editor.
            var setting = new Color4Value(0.1f, 0.6f, 0.3f, 0.9f);
            var quiet = ColliderOverlayMath.ResolveColor(setting, 0.25f);
            var loud = ColliderOverlayMath.ResolveColor(setting, 0.5f);

            Assert.AreEqual(0.1f, quiet.x, Epsilon);
            Assert.AreEqual(0.6f, quiet.y, Epsilon);
            Assert.AreEqual(0.3f, quiet.z, Epsilon);
            Assert.AreEqual(quiet.x, loud.x, Epsilon);
            Assert.AreEqual(quiet.y, loud.y, Epsilon);
            Assert.AreEqual(quiet.z, loud.z, Epsilon);
            Assert.AreEqual(0.25f, quiet.w, Epsilon);
            Assert.AreEqual(0.5f, loud.w, Epsilon);

            Assert.AreEqual(1f, ColliderOverlayMath.ResolveColor(setting, 4f).w, Epsilon);
            Assert.AreEqual(0f, ColliderOverlayMath.ResolveColor(setting, -1f).w, Epsilon);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void BuildPlayerTransform_PutsTheDiameterIntoScale()
        {
            var result = ColliderOverlayMath.BuildPlayerTransform(new float2(2f, 1f), 0.5f, 1400f);

            Assert.AreEqual(new float2(2f, 1f), result.position);
            Assert.AreEqual(1400f, result.layer, Epsilon);
            Assert.AreEqual(1f, result.FullSize.x, Epsilon);
            Assert.AreEqual(1f, result.FullSize.y, Epsilon);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void IsInViewport_KeepsWhatOverlapsAndDropsWhatDoesNot()
        {
            var center = float2.zero;
            var halfSize = new float2(10f, 6f);

            var inside = MakeTransform(float2.zero, new float2(1f, 1f));
            var straddling = MakeTransform(new float2(10f, 0f), new float2(1f, 1f));
            var far = MakeTransform(new float2(100f, 0f), new float2(1f, 1f));

            Assert.IsTrue(ColliderOverlayMath.IsInViewport(inside, center, halfSize));
            Assert.IsTrue(ColliderOverlayMath.IsInViewport(straddling, center, halfSize));
            Assert.IsFalse(ColliderOverlayMath.IsInViewport(far, center, halfSize));
        }

        // THE RECT IS THE BOUND, and it did not used to be - this asserted the opposite. 31 of the
        // 78 shipped presets reached past their own rect, out to 0.577, so the cull carried a 1.25
        // margin and a rect ending just outside the camera kept its overlay anyway. Every built-in
        // shape is AABB-centred and provably inside [-0.5, 0.5] now, and a level's own geometry is
        // clamped into the same box, so padding the cull only draws overlays nobody can see.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void IsInViewport_CullsARectThatEndsOutsideTheCamera()
        {
            var center = float2.zero;
            var halfSize = new float2(10f, 10f);

            // unrotated, unscaled: the rect spans [10.05, 11.05] on x, entirely outside the camera
            var justOutside = new RectTransform2D(new float2(10.55f, 0f), 0f, 0f, new float2(1f, 1f),
                new float2(1f, 1f), defaults.anchor_min, defaults.anchor_max, defaults.pivot);

            Assert.IsFalse(ColliderOverlayMath.IsInViewport(justOutside, center, halfSize));

            // and one whose left edge does reach the camera keeps its overlay
            var touching = new RectTransform2D(new float2(10.4f, 0f), 0f, 0f, new float2(1f, 1f),
                new float2(1f, 1f), defaults.anchor_min, defaults.anchor_max, defaults.pivot);

            Assert.IsTrue(ColliderOverlayMath.IsInViewport(touching, center, halfSize));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetWorldBounds_FollowsRotationAndScale()
        {
            // a 2x1 rect scaled by (2,3) is 4x3 unrotated; rotated 90 degrees it is 3x4
            var transform = new RectTransform2D(float2.zero, 0f, math.radians(90f), new float2(2f, 1f),
                new float2(2f, 3f), defaults.anchor_min, defaults.anchor_max, defaults.pivot);

            ColliderOverlayMath.GetWorldBounds(transform, out var min, out var max);

            var size = max - min;
            Assert.Greater(size.y, size.x);
        }
    }
}
