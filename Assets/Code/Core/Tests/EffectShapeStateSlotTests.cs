using BH.Core.Extensions;
using BH.Core.Models.States;
using BH.Core.Utils;
using BH.SDK.Models.Effects;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using NUnit.Framework;

namespace BH.Core.Tests
{
    // ONE SLOT, TWO SHAPES. EffectShapeState is a bag of generic slots reused per shape variant, and
    // "height" carries a Cone's Height and a Circle's Aspect alike - they push the same VFX property
    // (EffectGameStatic.Index_ShapeHeight), which is why the two SDK defaults behind it have to
    // agree: the override mask compares that one float against a single default, so a shape leaving
    // it alone has to read as untouched.
    public class EffectShapeStateSlotTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheSharedHeightSlot_HasOneDefaultForBothShapes()
        {
            Assert.AreEqual(EffectRules.Shape.ConeHeight_Default,
                EffectRules.Shape.CircleAspect_Default, 1e-6f);
            Assert.AreEqual(EffectGameStatic.Shape_Height_Default,
                EffectRules.Shape.CircleAspect_Default, 1e-6f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ACircleAspect_SurvivesTheRoundTripThroughTheState()
        {
            var source = new EffectShapeCircle
            {
                Radius = new FloatValue(14f),
                Aspect = new FloatValue(0.25f),
                Thickness = new FloatValue(0.9f),
                Arc = new FloatValue(3.1415927f),
            };

            var result = (EffectShapeCircle)new EffectShapeState(source).ToIEffectShape();

            Assert.AreEqual(14f, ((FloatValue)result.Radius).Value, 1e-4f);
            Assert.AreEqual(0.25f, ((FloatValue)result.Aspect).Value, 1e-4f);
            Assert.AreEqual(0.9f, ((FloatValue)result.Thickness).Value, 1e-4f);
            Assert.AreEqual(3.1415927f, ((FloatValue)result.Arc).Value, 1e-4f);
        }

        // The Cone reads the same slot, so a Circle writing into it must not have taken the Cone's
        // meaning with it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void AConeHeight_StillSurvivesTheSameSlot()
        {
            var source = new EffectShapeCone
            {
                TopRadius = new FloatValue(1f),
                BaseRadius = new FloatValue(2f),
                Height = new FloatValue(7f),
            };

            var result = (EffectShapeCone)new EffectShapeState(source).ToIEffectShape();

            Assert.AreEqual(7f, ((FloatValue)result.Height).Value, 1e-4f);
        }
    }
}
