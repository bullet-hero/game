using System;
using BH.Core.Models;
using BH.Core.Utils;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;
using BH.SDK.Rules;

namespace BH.Core.Tests
{
    // The contract under test is one sentence: Auto never changes how a level looks. Every case
    // here is either "this is provably opaque everywhere" or "this cannot be proven, so it stays
    // transparent" - there is deliberately no third answer, and no tolerance band on alpha.

    public class ShapeShaderResolverTests
    {
        private const int OpaqueThemeSlot = 0;
        private const int TranslucentThemeSlot = 1;

        private static ShapeObject MakeShape(ShaderType shaderType = ShaderType.Auto)
            => new() { ObjectId = new ObjectId(1), ShaderType = shaderType };

        // The frame is an OFFSET from the object's own first frame, so these read as "the first key,
        // then one ten frames later" rather than as raw frame numbers.
        private static int F(int offset) => FrameRules.MinFrame + offset;

        private static Color4Key LiteralColor(float alpha, int frame = 0)
            => new(new Color4Value(1f, 1f, 1f, alpha), F(frame));

        private static Color4Key RandomColor(float minAlpha, float maxAlpha, int frame = 0)
            => new(new Color4MinMax(1f, 1f, 1f, minAlpha, 1f, 1f, 1f, maxAlpha), F(frame));

        private static Color4Key ThemeColor(int slot, int frame = 0)
            => new(new Color4ThemeRef(slot), F(frame));

        // Slot 0 is opaque in both themes, slot 1 is opaque in one and translucent in the other -
        // which is what makes "every reachable theme" a testable claim rather than a phrasing.
        private static NativeHashMap<ThemeId, ThemeMatrix> MakeThemes(bool secondThemeTranslucent)
        {
            var themes = new NativeHashMap<ThemeId, ThemeMatrix>(2, Allocator.Temp);

            var first = new ThemeMatrix(new float4(1f, 1f, 1f, 1f));
            var second = new ThemeMatrix(new float4(1f, 1f, 1f, 1f));
            if (secondThemeTranslucent) second.Set(TranslucentThemeSlot, new float4(1f, 1f, 1f, 0.5f));

            themes.Add(new ThemeId(Guid.NewGuid()), first);
            themes.Add(new ThemeId(Guid.NewGuid()), second);
            return themes;
        }

        // ==================== explicit ShaderType overrides everything ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ResolveOpaque_ExplicitOpaque_WinsOverTranslucentData()
        {
            var shape = MakeShape(ShaderType.Opaque);
            shape.Colors.Add(LiteralColor(0f));
            shape.UVs.Add(new UVKey(new Vector2Value(1f, 1f), new Vector2Value(0f, 0f), F(0)));

            using var themes = MakeThemes(secondThemeTranslucent: true);
            Assert.IsTrue(ShapeShaderResolver.ResolveOpaque(shape, textureOpaque: false, themes));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ResolveOpaque_ExplicitTransparent_WinsOverOpaqueData()
        {
            var shape = MakeShape(ShaderType.Transparent);
            shape.Colors.Add(LiteralColor(1f));

            using var themes = MakeThemes(secondThemeTranslucent: false);
            Assert.IsFalse(ShapeShaderResolver.ResolveOpaque(shape, textureOpaque: true, themes));
        }

        // ==================== Auto ====================

        // An empty keyframe collection is valid data project-wide and means "use defaults", and the
        // default colour's alpha is 1 - so this is opaque, not unknown.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ResolveOpaque_Auto_EmptyColorTrack_IsOpaque()
        {
            var shape = MakeShape();

            using var themes = MakeThemes(secondThemeTranslucent: false);
            Assert.IsTrue(ShapeShaderResolver.ResolveOpaque(shape, textureOpaque: true, themes));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ResolveOpaque_Auto_LiteralAlphaOne_IsOpaque()
        {
            var shape = MakeShape();
            shape.Colors.Add(LiteralColor(1f));

            using var themes = MakeThemes(secondThemeTranslucent: false);
            Assert.IsTrue(ShapeShaderResolver.ResolveOpaque(shape, textureOpaque: true, themes));
        }

        // 0.99 is a number the author typed. Rounding it up to opaque is exactly the silent
        // appearance change Auto must not make, which is why there is no tolerance band.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ResolveOpaque_Auto_AlmostOpaqueLiteral_IsTransparent()
        {
            var shape = MakeShape();
            shape.Colors.Add(LiteralColor(0.99f));

            using var themes = MakeThemes(secondThemeTranslucent: false);
            Assert.IsFalse(ShapeShaderResolver.ResolveOpaque(shape, textureOpaque: true, themes));
        }

        // One translucent keyframe anywhere in the track decides it: the pool an object lives in is
        // fixed for its whole lifetime, so "opaque on most frames" is not a usable answer.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ResolveOpaque_Auto_OneTranslucentKeyframe_IsTransparent()
        {
            var shape = MakeShape();
            shape.Colors.Add(LiteralColor(1f));
            shape.Colors.Add(LiteralColor(0.5f, frame: 10));
            shape.Colors.Add(LiteralColor(1f, frame: 20));

            using var themes = MakeThemes(secondThemeTranslucent: false);
            Assert.IsFalse(ShapeShaderResolver.ResolveOpaque(shape, textureOpaque: true, themes));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ResolveOpaque_Auto_RandomRangeOpaqueAtBothEnds_IsOpaque()
        {
            var shape = MakeShape();
            shape.Colors.Add(RandomColor(1f, 1f));

            using var themes = MakeThemes(secondThemeTranslucent: false);
            Assert.IsTrue(ShapeShaderResolver.ResolveOpaque(shape, textureOpaque: true, themes));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ResolveOpaque_Auto_RandomRangeTranslucentAtOneEnd_IsTransparent()
        {
            var shape = MakeShape();
            shape.Colors.Add(RandomColor(0.5f, 1f));

            using var themes = MakeThemes(secondThemeTranslucent: false);
            Assert.IsFalse(ShapeShaderResolver.ResolveOpaque(shape, textureOpaque: true, themes));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ResolveOpaque_Auto_ThemeRefOpaqueInEveryTheme_IsOpaque()
        {
            var shape = MakeShape();
            shape.Colors.Add(ThemeColor(OpaqueThemeSlot));

            using var themes = MakeThemes(secondThemeTranslucent: true);
            Assert.IsTrue(ShapeShaderResolver.ResolveOpaque(shape, textureOpaque: true, themes));
        }

        // The object is opaque under the active theme and translucent under one it can switch to
        // mid-level. Answering from the active theme alone is the bug this pins.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ResolveOpaque_Auto_ThemeRefTranslucentInOneTheme_IsTransparent()
        {
            var shape = MakeShape();
            shape.Colors.Add(ThemeColor(TranslucentThemeSlot));

            using var themes = MakeThemes(secondThemeTranslucent: true);
            Assert.IsFalse(ShapeShaderResolver.ResolveOpaque(shape, textureOpaque: true, themes));
        }

        // Nothing is decidable without themes to decide against.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ResolveOpaque_Auto_ThemeRefWithNoThemes_IsTransparent()
        {
            var shape = MakeShape();
            shape.Colors.Add(ThemeColor(OpaqueThemeSlot));

            using var themes = new NativeHashMap<ThemeId, ThemeMatrix>(1, Allocator.Temp);
            Assert.IsFalse(ShapeShaderResolver.ResolveOpaque(shape, textureOpaque: true, themes));
        }

        // _BaseMap_ST is fully overridden per instance by FrameMath.GetGlobalUV, so any UV keyframe
        // lets the shape sample a neighbouring atlas cell - including its transparent padding.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ResolveOpaque_Auto_AnyUVKeyframe_ForcesTransparent()
        {
            var shape = MakeShape();
            shape.Colors.Add(LiteralColor(1f));
            shape.UVs.Add(new UVKey(new Vector2Value(1f, 1f), new Vector2Value(0f, 0f), F(0)));

            using var themes = MakeThemes(secondThemeTranslucent: false);
            Assert.IsFalse(ShapeShaderResolver.ResolveOpaque(shape, textureOpaque: true, themes));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ResolveOpaque_Auto_TranslucentTexture_IsTransparent()
        {
            var shape = MakeShape();
            shape.Colors.Add(LiteralColor(1f));

            using var themes = MakeThemes(secondThemeTranslucent: false);
            Assert.IsFalse(ShapeShaderResolver.ResolveOpaque(shape, textureOpaque: false, themes));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveOpaque_NullObject_IsTransparent()
        {
            using var themes = MakeThemes(secondThemeTranslucent: false);
            Assert.IsFalse(ShapeShaderResolver.ResolveOpaque(null, textureOpaque: true, themes));
        }
    }
}
