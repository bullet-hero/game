using BH.Core.Models;
using BH.Core.Models.States;
using BH.Core.Utils;
using BH.GamePlayer.Models.Effects;
using BH.GamePlayer.Utils;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using NUnit.Framework;

namespace BH.GamePlayer.Tests
{
    // Render and IsLocal are NOT graph properties, and only the override mask decides if they are pushed
    // (Render false killed an Adreno 618: EFFECTS_HISTORY.md). Nothing but this test stops the two Mask.Set
    // lines from coming back.

    public class EffectCoreOverrideMaskTests
    {
        private static EffectProperties Build(bool render, bool isLocal, bool loop)
        {
            var state = EffectState.Default;
            state.core.render = render;
            state.core.isLocal = isLocal;
            state.core.loop = loop;

            var theme = new ThemeMatrix();
            EffectMath.GetEffect(ref state, RandomSource.Global(0u), ref theme, out var properties);
            return properties;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetEffect_RenderOff_StaysOutOfOverrideMask()
        {
            var properties = Build(false, true, true);

            Assert.IsFalse(properties.Mask.Get(EffectGameStatic.Index_Render),
                "Render must never be pushed into the graph - EffectsProvider disables the slot");
            Assert.IsFalse(properties.Core_Render, "the flag itself still has to reach the provider");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetEffect_IsLocalOff_StaysOutOfOverrideMask()
        {
            var properties = Build(true, false, true);

            Assert.IsFalse(properties.Mask.Get(EffectGameStatic.Index_IsLocal),
                "IsLocal picks the asset, not a property inside it");
            Assert.IsFalse(properties.Core_IsLocal, "the flag itself still has to reach the provider");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetEffect_LoopOff_IsStillPushed()
        {
            var properties = Build(true, true, false);

            Assert.IsTrue(properties.Mask.Get(EffectGameStatic.Index_Loop),
                "a non-looping spawn is graph behaviour and has nowhere else to live");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetEffect_DefaultCoreFlags_PushNothing()
        {
            var properties = Build(true, true, true);

            Assert.IsFalse(properties.Mask.Get(EffectGameStatic.Index_Render));
            Assert.IsFalse(properties.Mask.Get(EffectGameStatic.Index_IsLocal));
            Assert.IsFalse(properties.Mask.Get(EffectGameStatic.Index_Loop));
        }

        // Mesh and texture follow "a default pushes nothing", leaving the burden on the graph's own defaults
        // (white map, quad).

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetEffect_DefaultParticleShape_StaysOutOfOverrideMask()
        {
            var properties = BuildWithShape(EffectRules.Core.ParticleShapeId_Default);

            Assert.IsFalse(properties.Mask.Get(EffectGameStatic.Index_ParticleMesh),
                "the default is the quad, which is what the graph already carries");
            Assert.IsFalse(properties.Mask.Get(EffectGameStatic.Index_ParticleTexture),
                "no texture authored - the graph's own white map is what should draw");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetEffect_AuthoredParticleShape_IsPushedUnchanged()
        {
            var shapeId = ShapeId.Triangle.Fill;
            var properties = BuildWithShape(shapeId);

            Assert.IsTrue(properties.Mask.Get(EffectGameStatic.Index_ParticleMesh),
                "an authored shape is what the graph draws with");
            Assert.AreEqual(shapeId, properties.Core_ParticleShapeId);
            Assert.AreEqual(shapeId, EffectProperties.GetData<ShapeId>(ref properties,
                EffectGameStatic.Index_ParticleMesh),
                "the packed slot must read back what the field holds - SetEffect goes through it");
        }

        // Null is not "unset" on this field - it is the authored "draw no particles", which only
        // reaches the graph if the mask carries it (SetEffect then pushes a null mesh). Reading it as
        // unset is what made the picker's None indistinguishable from the quad.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetEffect_NullParticleShape_IsPushed()
        {
            var properties = BuildWithShape(ShapeId.Null);

            Assert.IsTrue(properties.Mask.Get(EffectGameStatic.Index_ParticleMesh),
                "Null has to be pushed - unpushed leaves the graph drawing its own quad");
            Assert.AreEqual(ShapeId.Null, EffectProperties.GetData<ShapeId>(ref properties,
                EffectGameStatic.Index_ParticleMesh));
        }

        private static EffectProperties BuildWithShape(ShapeId shapeId)
        {
            var state = EffectState.Default;
            state.core.particleShapeId = shapeId;

            var theme = new ThemeMatrix();
            EffectMath.GetEffect(ref state, RandomSource.Global(0u), ref theme, out var properties);
            return properties;
        }
    }
}
