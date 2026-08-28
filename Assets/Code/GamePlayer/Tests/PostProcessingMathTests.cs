using BH.Core.Models;
using BH.Core.Models.KeyStates.PostProcessing;
using BH.Core.Models.States;
using BH.GamePlayer.Models.PostProcessing;
using BH.GamePlayer.Utils;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Enums.Values;
using BH.Shared.Collections;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;

namespace BH.GamePlayer.Tests
{
    // FrameMath's counterpart for the twelve post-processing effects: same two-bound-keys-and-lerp
    // shape, specialized for PostProcessingGroup's sorted timelines. What makes it worth its own
    // tests rather than reading as more of the same is the two things every effect here carries
    // that an ordinary track does not.
    //
    // ACTIVE IS NOT BLENDED. Each key can switch its effect off mid-track, and a bool has no
    // midpoint - so a pair holds the LOWER key's flag, the same floor convention FrameMath.GetBool
    // uses. Blending it would make an effect flicker across every segment that turns it off.
    //
    // NEITHER IS AN ENUM. FilmGrain's texture type comes off the lower key too; interpolating an
    // enum would walk through grain textures nobody selected.
    //
    // The empty case is the important one for the whole family: no keys means the effect was never
    // authored, and the fallback is what leaves it alone - resolving it to a zeroed struct instead
    // would push "intensity 0, inactive" into the volume every frame.

    public class PostProcessingMathTests
    {
        private const float Tolerance = 1e-4f;
        private static RandomSource Source => RandomSource.Global(1u);

        private static NativeSortedList<int, ChromaticAberrationKeyState> Chromatics(
            params ChromaticAberrationKeyState[] keys)
        {
            var list = new NativeSortedList<int, ChromaticAberrationKeyState>(math.max(1, keys.Length), Allocator.Temp);
            foreach (var key in keys) list.Add(key.frame, key);
            return list;
        }

        private static ChromaticAberrationKeyState Chromatic(float intensity, int frame, bool active = true,
            EaseType ease = EaseType.Linear) => new()
        {
            intensity = intensity, frame = frame, time = frame / 60f, ease = ease, active = active,
        };

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetChromaticAberration_WithNoKeys_ReturnsTheFallbackUntouched()
        {
            var list = Chromatics();
            try
            {
                var fallback = new ChromaticAberrationFrameData { Intensity = 0.75f, Active = true };

                var result = PostProcessingMath.GetChromaticAberration(0, 0f, ref list, fallback);

                Assert.AreEqual(0.75f, result.Intensity, Tolerance);
                Assert.IsTrue(result.Active);
            }
            finally
            {
                list.Dispose();
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetChromaticAberration_WithOneKey_HoldsItOnEveryFrame()
        {
            var list = Chromatics(Chromatic(0.4f, 30, true));
            try
            {
                var fallback = default(ChromaticAberrationFrameData);

                Assert.AreEqual(0.4f, PostProcessingMath.GetChromaticAberration(0, 0f, ref list, fallback).Intensity, Tolerance);
                Assert.AreEqual(0.4f, PostProcessingMath.GetChromaticAberration(300, 5f, ref list, fallback).Intensity, Tolerance);
            }
            finally
            {
                list.Dispose();
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetChromaticAberration_BetweenTwoKeys_LerpsTheIntensityByTime()
        {
            var list = Chromatics(Chromatic(0f, 0, true), Chromatic(1f, 60, true));
            try
            {
                var result = PostProcessingMath.GetChromaticAberration(30, 0.5f, ref list,
                    default(ChromaticAberrationFrameData));

                Assert.AreEqual(0.5f, result.Intensity, Tolerance);
            }
            finally
            {
                list.Dispose();
            }
        }

        /// <summary> Active follows the lower key - there is no half-on effect. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void GetChromaticAberration_AcrossAnOffKey_StaysOnUntilThatKeyIsReached()
        {
            var list = Chromatics(Chromatic(1f, 0, true), Chromatic(1f, 60, false));
            try
            {
                var fallback = default(ChromaticAberrationFrameData);

                Assert.IsTrue(PostProcessingMath.GetChromaticAberration(30, 0.5f, ref list, fallback).Active,
                    "the segment before an off key still belongs to the on key");
                Assert.IsFalse(PostProcessingMath.GetChromaticAberration(60, 1f, ref list, fallback).Active);
                Assert.IsFalse(PostProcessingMath.GetChromaticAberration(90, 1.5f, ref list, fallback).Active);
            }
            finally
            {
                list.Dispose();
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetChromaticAberration_TakesTheEaseFromTheLaterKey()
        {
            var list = Chromatics(Chromatic(0f, 0), Chromatic(1f, 60, true, EaseType.InQuad));
            try
            {
                // InQuad(0.5) = 0.25
                var result = PostProcessingMath.GetChromaticAberration(30, 0.5f, ref list,
                    default(ChromaticAberrationFrameData));

                Assert.AreEqual(0.25f, result.Intensity, Tolerance);
            }
            finally
            {
                list.Dispose();
            }
        }

        // Grain type is an enum - a texture, not a number - so it holds the lower key while the
        // intensity blends. Interpolating it would walk through textures nobody selected.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void GetFilmGrain_BetweenTwoKeys_BlendsIntensityButHoldsTheGrainType()
        {
            var list = new NativeSortedList<int, FilmGrainKeyState>(2, Allocator.Temp);
            try
            {
                list.Add(0, new FilmGrainKeyState
                {
                    type = FilmGrainType.Thin1, intensity = 0f, frame = 0, time = 0f,
                    ease = EaseType.Linear, active = true,
                });
                list.Add(60, new FilmGrainKeyState
                {
                    type = FilmGrainType.Large01, intensity = 1f, frame = 60, time = 1f,
                    ease = EaseType.Linear, active = true,
                });

                var result = PostProcessingMath.GetFilmGrain(30, 0.5f, ref list, default);

                Assert.AreEqual(0.5f, result.Intensity, Tolerance);
                Assert.AreEqual(FilmGrainType.Thin1, result.Type);
            }
            finally
            {
                list.Dispose();
            }
        }

        // Bloom is the effect that reads the THEME, so it is the one that proves the theme reaches
        // the post-processing pass at all: a ThemeRef colour resolves against the matrix
        // BuildThemeJob wrote for this frame, not against anything stored on the key.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void GetBloom_WithAThemeReferencedColour_ResolvesAgainstTheFramesTheme()
        {
            var theme = ThemeMatrix.Default;
            const int slot = 9;
            theme[slot] = new float4(0.25f, 0.5f, 0.75f, 1f);

            var list = new NativeSortedList<int, BloomKeyState>(1, Allocator.Temp);
            try
            {
                list.Add(0, new BloomKeyState
                {
                    color = new Color4State(float4.zero, float4.zero, slot, ColorType.ThemeRef),
                    intensity = 1f, scatter = 0.5f, frame = 0, time = 0f,
                    ease = EaseType.Linear, active = true,
                });

                var result = PostProcessingMath.GetBloom(0, 0f, ref list, Source, ref theme, default);

                Assert.AreEqual(new float4(0.25f, 0.5f, 0.75f, 1f), result.Color);
                Assert.AreEqual(1f, result.Intensity, Tolerance);
                Assert.AreEqual(0.5f, result.Scatter, Tolerance);
            }
            finally
            {
                list.Dispose();
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetBloom_WithNoKeys_ReturnsTheFallbackUntouched()
        {
            var theme = ThemeMatrix.Default;
            var list = new NativeSortedList<int, BloomKeyState>(1, Allocator.Temp);
            try
            {
                var fallback = new BloomFrameData { Intensity = 3f, Scatter = 0.7f, Active = true };

                var result = PostProcessingMath.GetBloom(0, 0f, ref list, Source, ref theme, fallback);

                Assert.AreEqual(3f, result.Intensity, Tolerance);
                Assert.AreEqual(0.7f, result.Scatter, Tolerance);
                Assert.IsTrue(result.Active);
            }
            finally
            {
                list.Dispose();
            }
        }
    }
}
