using BH.Core.Models;
using BH.Core.Models.States;
using BH.Core.Utils;
using BH.GamePlayer.Models.Effects;
using BH.GamePlayer.Utils;
using BH.SDK.Models.Effects;
using BH.SDK.Models.Interfaces.Effects;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using NUnit.Framework;

namespace BH.GamePlayer.Tests
{
    // The height slot is shared: a Cone's Height and a Circle's Aspect both land on
    // EffectGameStatic.Index_ShapeHeight. Six branches of GetEffectShape write that one field, and
    // five of them write the default - so a Circle forgetting to read it would silently inherit
    // whatever the previous shape left behind, and an Aspect of one has to stay out of the override
    // mask or every ordinary circle pushes a value the graph already holds.

    public class EffectShapeHeightSlotTests
    {
        private static EffectProperties Build(IEffectShape shape)
        {
            var state = EffectState.Default;
            state.shape = new EffectShapeState(shape);

            var theme = new ThemeMatrix();
            EffectMath.GetEffect(ref state, RandomSource.Global(0u), ref theme, out var properties);
            return properties;
        }

        private static EffectShapeCircle Circle(float aspect) => new()
        {
            Radius = new FloatValue(2f),
            Aspect = new FloatValue(aspect),
            Thickness = new FloatValue(1f),
            Arc = new FloatValue(EffectRules.Shape.Arc_Default),
        };

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetEffect_ACircleAspect_ReachesTheSharedHeightSlot()
        {
            var properties = Build(Circle(0.25f));

            Assert.AreEqual(0.25f, properties.Shape_Height, 1e-4f);
            Assert.IsTrue(properties.Mask.Get(EffectGameStatic.Index_ShapeHeight));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetEffect_ARoundCircle_StaysOutOfTheOverrideMask()
        {
            var properties = Build(Circle(EffectRules.Shape.CircleAspect_Default));

            Assert.AreEqual(EffectGameStatic.Shape_Height_Default, properties.Shape_Height, 1e-4f);
            Assert.IsFalse(properties.Mask.Get(EffectGameStatic.Index_ShapeHeight),
                "an unsquashed circle has nothing to say about the slot");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetEffect_AShapeWithoutHeight_WritesTheDefaultRatherThanTheLastValue()
        {
            Assert.AreEqual(EffectGameStatic.Shape_Height_Default,
                Build(new EffectShapeRectangle()).Shape_Height, 1e-4f);
            Assert.AreEqual(EffectGameStatic.Shape_Height_Default,
                Build(new EffectShapePoint()).Shape_Height, 1e-4f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetEffect_AConeHeight_StillReachesTheSameSlot()
        {
            var properties = Build(new EffectShapeCone
            {
                TopRadius = new FloatValue(1f),
                BaseRadius = new FloatValue(2f),
                Height = new FloatValue(7f),
                Arc = new FloatValue(EffectRules.Shape.Arc_Default),
            });

            Assert.AreEqual(7f, properties.Shape_Height, 1e-4f);
            Assert.IsTrue(properties.Mask.Get(EffectGameStatic.Index_ShapeHeight));
        }
    }
}
