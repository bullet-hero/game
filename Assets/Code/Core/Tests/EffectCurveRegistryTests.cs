using System.Collections.Generic;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models.Effects;
using BH.SDK.Models.Enums.Values;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using NUnit.Framework;

namespace BH.Core.Tests
{
    /// <summary> Pins EffectCurveRegistry: an effect's curves and gradient live here rather than in
    /// EffectState, so what a consumer reads back and what the content hash answers are both part of
    /// the contract. </summary>
    public class EffectCurveRegistryTests
    {
        // Utils

        private static CurveValue Curve(float from, float to) => new(new List<CurveKeyframeValue>
        {
            new(0f, from),
            new(1f, to),
        }, CurveWrapMode.Default, CurveWrapMode.Default);

        private static GradientValue Gradient(float alpha) => new(
            new List<GradientColorKeyValue> { new(new Color4Value(1f, 1f, 1f, 1f), 0f) },
            new List<GradientAlphaKeyValue> { new(alpha, 0f), new(0f, 1f) },
            GradientInterpolationMode.Blend, GradientColorSpace.Linear);

        // Reads

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryGet_Unregistered_IsFalse()
        {
            var registry = new EffectCurveRegistry();

            Assert.IsFalse(registry.TryGet(EffectId.NewGuid(), out _));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Set_ThenTryGetCurve_ReturnsEngineCurve()
        {
            var registry = new EffectCurveRegistry();
            var effectId = EffectId.NewGuid();

            registry.Set(effectId, Curve(3f, 1f), Curve(2f, 1f), null, null);

            Assert.IsTrue(registry.TryGetCurve(effectId, EffectGameStatic.Index_ScaleCurveX, out var curveX));
            Assert.AreEqual(2, curveX.length);
            Assert.AreEqual(3f, curveX.keys[0].value);

            Assert.IsTrue(registry.TryGetCurve(effectId, EffectGameStatic.Index_ScaleCurveY, out var curveY));
            Assert.AreEqual(2f, curveY.keys[0].value);
        }

        // A curve-less effect is ordinary, not an error - a scale of a plain value carries none.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryGetCurve_PropertyWithoutContent_IsFalse()
        {
            var registry = new EffectCurveRegistry();
            var effectId = EffectId.NewGuid();

            registry.Set(effectId, Curve(3f, 1f), Curve(3f, 1f), null, null);

            Assert.IsFalse(registry.TryGetCurve(effectId, EffectGameStatic.Index_AngleCurve, out _));
            Assert.IsFalse(registry.TryGetGradient(effectId, out _));
        }

        // The engine object is built once, on write - a consumer pushing it into a VFX graph every
        // identity change must not be handed a fresh instance each time.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryGetCurve_RepeatedReads_ReturnSameInstance()
        {
            var registry = new EffectCurveRegistry();
            var effectId = EffectId.NewGuid();
            registry.Set(effectId, Curve(3f, 1f), Curve(3f, 1f), null, null);

            registry.TryGetCurve(effectId, EffectGameStatic.Index_ScaleCurveX, out var first);
            registry.TryGetCurve(effectId, EffectGameStatic.Index_ScaleCurveX, out var second);

            Assert.AreSame(first, second);
        }

        // Writes

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void SetScaleCurves_KeepsAngleAndGradient()
        {
            var registry = new EffectCurveRegistry();
            var effectId = EffectId.NewGuid();
            registry.Set(effectId, Curve(3f, 1f), Curve(3f, 1f), Curve(0f, 90f), Gradient(1f));

            registry.SetScaleCurves(effectId, Curve(5f, 1f), Curve(5f, 1f));

            Assert.IsTrue(registry.TryGet(effectId, out var entry));
            Assert.AreEqual(5f, entry.ScaleXValue.KeyFrames[0].Value);
            Assert.IsNotNull(entry.AngleValue);
            Assert.IsNotNull(entry.ColorValue);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void SetColorGradient_OnUnregisteredEffect_CreatesEntry()
        {
            var registry = new EffectCurveRegistry();
            var effectId = EffectId.NewGuid();

            registry.SetColorGradient(effectId, Gradient(1f));

            Assert.IsTrue(registry.TryGetGradient(effectId, out var gradient));
            Assert.AreEqual(2, gradient.alphaKeys.Length);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Remove_And_Clear_DropEntries()
        {
            var registry = new EffectCurveRegistry();
            var first = EffectId.NewGuid();
            var second = EffectId.NewGuid();
            registry.Set(first, Curve(1f, 1f), null, null, null);
            registry.Set(second, Curve(1f, 1f), null, null, null);

            registry.Remove(first);
            Assert.IsFalse(registry.Contains(first));
            Assert.IsTrue(registry.Contains(second));

            registry.Clear();
            Assert.AreEqual(0, registry.Count);
        }

        // Content hash - what EffectState.curvesHash carries, and what makes an edit visible

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetContentHash_SameContent_IsStableAcrossInstances()
        {
            var registry = new EffectCurveRegistry();
            var effectId = EffectId.NewGuid();

            registry.Set(effectId, Curve(3f, 1f), null, null, null);
            var first = registry.GetContentHash(effectId);

            registry.Set(effectId, Curve(3f, 1f), null, null, null);

            Assert.AreEqual(first, registry.GetContentHash(effectId));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetContentHash_ChangedContent_Moves()
        {
            var registry = new EffectCurveRegistry();
            var effectId = EffectId.NewGuid();

            registry.Set(effectId, Curve(3f, 1f), null, null, null);
            var first = registry.GetContentHash(effectId);

            registry.SetScaleCurves(effectId, Curve(5f, 1f), null);

            Assert.AreNotEqual(first, registry.GetContentHash(effectId));
        }

        // Extraction - the switch every editor operation would otherwise repeat

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ExtractScale_CurveVariants_ReturnTheirCurves()
        {
            EffectCurveRegistry.ExtractScale(
                new EffectScaleCurvesOverLife(Curve(3f, 1f), Curve(2f, 1f)), out var x, out var y);

            Assert.AreEqual(3f, x.KeyFrames[0].Value);
            Assert.AreEqual(2f, y.KeyFrames[0].Value);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ExtractScale_NonCurveVariant_ReturnsNull()
        {
            EffectCurveRegistry.ExtractScale(new EffectScaleValue(new Vector2Value(1f, 1f)),
                out var x, out var y);

            Assert.IsNull(x);
            Assert.IsNull(y);
        }
    }
}
