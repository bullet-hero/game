using BH.Core.Extensions;
using BH.Core.Models;
using BH.Core.Models.KeyStates;
using BH.Core.Models.States;
using BH.SDK.Models.Enums.Values;
using BH.SDK.Rules;
using NUnit.Framework;
using Unity.Mathematics;

namespace BH.Core.Tests
{
    // HOW ONE KEYFRAME BECOMES ONE VALUE. Everything FrameMath resolves goes through these
    // extensions - a keyframe carries a tagged union (a literal, a range, a circle, a theme
    // reference) and this is the only place that tag is read. Nothing above it can tell a wrong
    // answer from a right one: a random value that lands outside its authored range is still a
    // number, and the frame renders.
    //
    // Randomness is ADDRESSED, not drawn (see root CLAUDE.md, "Determinism"), so every test here
    // asks for the same key twice and gets the same answer - that is the property the whole
    // reproducibility promise rests on, and it is asserted rather than assumed.

    public class StateValuesExtensionsTests
    {
        private const float Tolerance = 1e-4f;
        private const uint Seed = 12345u;

        private const int TrackA = 0x0101;
        private const int TrackB = 0x0102;

        private static RandomSource Source(int layer = 3, int startFrame = 7) => new(Seed, layer, startFrame);
        private static RandomKey Key(int frame = 0, int track = TrackA) => Source().Key(track, frame);

        // ------------------------------------------------------------------------------------
        // Literals - the branch that must never consult the key at all
        // ------------------------------------------------------------------------------------

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetFloat_Value_ReturnsTheAuthoredNumber()
        {
            var state = new FloatKeyState(4.25f);

            Assert.AreEqual(4.25f, state.GetFloat(Key()), Tolerance);
            // A literal is the same on every frame of every track - it never touches the key.
            Assert.AreEqual(4.25f, state.GetFloat(Key(900, TrackB)), Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetFloat2_Value_ReturnsTheAuthoredVector()
        {
            var state = new Float2KeyState(new float2(-3f, 8f));
            var value = state.GetFloat2(Key());

            Assert.AreEqual(-3f, value.x, Tolerance);
            Assert.AreEqual(8f, value.y, Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetInt_Value_ReturnsTheAuthoredNumber()
        {
            var state = new IntKeyState(17);

            Assert.AreEqual(17, state.GetInt(Key()));
        }

        // ------------------------------------------------------------------------------------
        // Ranges
        // ------------------------------------------------------------------------------------

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetFloat_RandomMinMax_StaysInsideTheAuthoredRange()
        {
            var state = new FloatKeyState(-2f, 5f);

            for (var frame = 0; frame < 256; frame++)
            {
                var value = state.GetFloat(Key(frame));
                Assert.GreaterOrEqual(value, -2f, "frame " + frame);
                Assert.LessOrEqual(value, 5f, "frame " + frame);
            }
        }

        /// <summary> The reproducibility promise: one address, one number, however often asked. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetFloat_RandomMinMax_IsStableForOneKey()
        {
            var state = new FloatKeyState(-2f, 5f);

            var first = state.GetFloat(Key(42));
            var second = state.GetFloat(Key(42));

            Assert.AreEqual(first, second, 0f);
        }

        // Two values on the same object that happen to share a range must not move in lockstep -
        // that is what the track id is for, and it is invisible when it fails: the level plays,
        // just with two fields that always agree.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetFloat_RandomMinMax_DiffersBetweenTracks()
        {
            var state = new FloatKeyState(0f, 1f);
            var differing = 0;

            for (var frame = 0; frame < 64; frame++)
            {
                if (!BH.Shared.BHMath.Approximately(state.GetFloat(Key(frame, TrackA)),
                        state.GetFloat(Key(frame, TrackB))))
                    differing++;
            }

            Assert.Greater(differing, 60, "two tracks drew the same number on nearly every frame");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetFloat_RandomMinMaxStep_LandsOnTheStepGrid()
        {
            const float step = 0.25f;
            var state = new FloatKeyState(0f, 1f, step);

            for (var frame = 0; frame < 128; frame++)
            {
                var value = state.GetFloat(Key(frame));
                var rungs = value / step;

                Assert.AreEqual(math.round(rungs), rungs, Tolerance, "frame " + frame + " -> " + value);
                Assert.GreaterOrEqual(value, 0f);
                Assert.LessOrEqual(value, 1f);
            }
        }

        // X and Y draw on their own channels; sharing one would make every random rect a diagonal.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetFloat2_RandomRect_DrawsXAndYIndependently()
        {
            var state = new Float2KeyState(new float2(0f, 0f), new float2(1f, 1f));
            var differing = 0;

            for (var frame = 0; frame < 64; frame++)
            {
                var value = state.GetFloat2(Key(frame));
                if (!BH.Shared.BHMath.Approximately(value.x, value.y)) differing++;

                Assert.GreaterOrEqual(math.cmin(value), 0f);
                Assert.LessOrEqual(math.cmax(value), 1f);
            }

            Assert.Greater(differing, 60, "x and y drew the same number on nearly every frame");
        }

        // ------------------------------------------------------------------------------------
        // Circles
        // ------------------------------------------------------------------------------------

        // A REGRESSION THESE TWO TESTS FOUND, and the reason they are written as two rather than
        // as one. GetFloat2's RandomCircle branch called BHMath.PointInCircle(x, y, ANGLE,
        // DISTANCE) while that method's signature is (x, y, DISTANCE, ANGLE) - the two arguments
        // were swapped at the only call site in the project. The offset it produced was therefore
        // (angle * cos(distance), angle * sin(distance)): bounded by PI rather than by the
        // authored radius, aimed by the distance, and non-zero even at radius 0.
        //
        // Nothing could have reported it: a wrong point in a circle is still a point, the level
        // plays, and BHMath.PointInCircle itself was correct all along (Shared.Tests pins it with
        // the arguments in the documented order). So both halves are stated separately - the
        // degenerate case, which is exact, and the bound, which is what the feature means.

        /// <summary> A circle of radius zero is a point - the centre the author placed. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetFloat2_RandomCircleWithZeroRadius_ReturnsTheCentre()
        {
            var centre = new float2(2f, -1f);
            var state = new Float2KeyState(centre, 0f);

            for (var frame = 0; frame < 16; frame++)
            {
                var value = state.GetFloat2(Key(frame));
                Assert.AreEqual(centre.x, value.x, Tolerance, "frame " + frame);
                Assert.AreEqual(centre.y, value.y, Tolerance, "frame " + frame);
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetFloat2_RandomCircle_StaysWithinTheAuthoredRadius()
        {
            var centre = new float2(2f, -1f);
            const float radius = 0.5f;
            var state = new Float2KeyState(centre, radius);

            for (var frame = 0; frame < 128; frame++)
            {
                var value = state.GetFloat2(Key(frame));
                Assert.LessOrEqual(math.distance(value, centre), radius + Tolerance, "frame " + frame);
            }
        }

        // The 3D branch had exactly one half of this wrong once - it dropped the centre and drew
        // every sphere around the origin - so both halves are pinned here.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetFloat3_RandomCircle_StaysWithinTheAuthoredRadiusOfTheCentre()
        {
            var centre = new float3(2f, -1f, 4f);
            const float radius = 0.5f;
            var state = new Float3KeyState(centre, radius);

            for (var frame = 0; frame < 128; frame++)
            {
                var value = state.GetFloat3(Key(frame));
                Assert.LessOrEqual(math.distance(value, centre), radius + Tolerance, "frame " + frame);
            }
        }

        // ------------------------------------------------------------------------------------
        // Colours
        // ------------------------------------------------------------------------------------

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetColor4_Value_ReturnsTheAuthoredColour()
        {
            var theme = ThemeMatrix.Default;
            var state = new Color4KeyState(new float4(0.1f, 0.2f, 0.3f, 0.4f), float4.zero, 0,
                0, 0f, FrameRules.DefaultEase, ColorType.Value);

            var value = state.GetColor4(Key(), ref theme);

            Assert.AreEqual(new float4(0.1f, 0.2f, 0.3f, 0.4f), value);
        }

        /// <summary> A ThemeRef reads the live matrix, so retheming a level moves every reference. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetColor4_ThemeRef_ReadsTheSlotOutOfTheThemeMatrix()
        {
            var theme = ThemeMatrix.Default;
            var slot = 5;
            theme[slot] = new float4(0.25f, 0.5f, 0.75f, 1f);

            var state = new Color4KeyState(float4.zero, float4.zero, slot,
                0, 0f, FrameRules.DefaultEase, ColorType.ThemeRef);

            Assert.AreEqual(new float4(0.25f, 0.5f, 0.75f, 1f), state.GetColor4(Key(), ref theme));
        }

        // A gradient rect authored with ONE range on all four corners came out flat once, every
        // corner landing on the same colour, because the corners shared their channels. They are a
        // full component set apart now (CornerStride); this is what says so.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void GetColor4X4_OneRangeOnEveryCorner_DrawsFourDifferentColours()
        {
            var theme = ThemeMatrix.Default;
            var range = new Color4State(float4.zero, new float4(1f, 1f, 1f, 1f));
            var state = new Color4X4KeyState(range, range, range, range, 0, 0f, FrameRules.DefaultEase);

            var colors = state.GetColor4X4(Key(), ref theme);

            Assert.AreNotEqual(colors.c0, colors.c1);
            Assert.AreNotEqual(colors.c0, colors.c2);
            Assert.AreNotEqual(colors.c0, colors.c3);
            Assert.AreNotEqual(colors.c1, colors.c2);
            Assert.AreNotEqual(colors.c1, colors.c3);
            Assert.AreNotEqual(colors.c2, colors.c3);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetColor4X4_LiteralCorners_KeepEachCornersOwnColour()
        {
            var theme = ThemeMatrix.Default;
            var bl = new Color4State(new float4(1f, 0f, 0f, 1f));
            var br = new Color4State(new float4(0f, 1f, 0f, 1f));
            var tl = new Color4State(new float4(0f, 0f, 1f, 1f));
            var tr = new Color4State(new float4(1f, 1f, 0f, 1f));
            var state = new Color4X4KeyState(bl, br, tl, tr, 0, 0f, FrameRules.DefaultEase);

            var colors = state.GetColor4X4(Key(), ref theme);

            Assert.AreEqual(new float4(1f, 0f, 0f, 1f), colors.c0);
            Assert.AreEqual(new float4(0f, 1f, 0f, 1f), colors.c1);
            Assert.AreEqual(new float4(0f, 0f, 1f, 1f), colors.c2);
            Assert.AreEqual(new float4(1f, 1f, 0f, 1f), colors.c3);
        }

        // ------------------------------------------------------------------------------------
        // Shake - the one value drawn per FRAME rather than per keyframe
        // ------------------------------------------------------------------------------------

        /// <summary> Speed zero pins the draw to one frame, so the camera holds still. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetShake_AtZeroSpeed_IsTheSameOffsetOnEveryFrame()
        {
            var state = new ShakeState { intensity = new float2(1f, 1f), speed = 0f };
            var source = Source();

            var first = state.GetShake(source, 0);
            for (var frame = 1; frame < 32; frame++)
                Assert.AreEqual(first, state.GetShake(source, frame), "frame " + frame);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetShake_AtFullSpeed_MovesFromFrameToFrame()
        {
            var state = new ShakeState { intensity = new float2(1f, 1f), speed = 1f };
            var source = Source();

            var first = state.GetShake(source, 10);
            var second = state.GetShake(source, 11);

            Assert.AreNotEqual(first, second);
        }

        /// <summary> Intensity is a plain multiplier on the drawn direction, per axis. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetShake_ScalesLinearlyWithIntensity()
        {
            var source = Source();
            var single = new ShakeState { intensity = new float2(1f, 1f), speed = 1f };
            var doubled = new ShakeState { intensity = new float2(2f, 2f), speed = 1f };
            var silent = new ShakeState { intensity = float2.zero, speed = 1f };

            var singleValue = single.GetShake(source, 5);
            var doubledValue = doubled.GetShake(source, 5);

            Assert.AreEqual(singleValue.x * 2f, doubledValue.x, Tolerance);
            Assert.AreEqual(singleValue.y * 2f, doubledValue.y, Tolerance);
            Assert.AreEqual(float2.zero, silent.GetShake(source, 5));
        }

        // The random address is (seed, frame, LAYER, START FRAME, track, channel) - two objects
        // differing only in their effective layer must draw different numbers, or a whole column of
        // a level rerolls together.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetFloat_RandomMinMax_DiffersBetweenLayersAndStartFrames()
        {
            var state = new FloatKeyState(0f, 1f);

            var atLayer3 = state.GetFloat(new RandomSource(Seed, 3, 7).Key(TrackA, 0));
            var atLayer4 = state.GetFloat(new RandomSource(Seed, 4, 7).Key(TrackA, 0));
            var atStart8 = state.GetFloat(new RandomSource(Seed, 3, 8).Key(TrackA, 0));

            Assert.AreNotEqual(atLayer3, atLayer4);
            Assert.AreNotEqual(atLayer3, atStart8);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetFloat_RandomMinMax_DiffersBetweenSeeds()
        {
            var state = new FloatKeyState(0f, 1f);

            var first = state.GetFloat(new RandomSource(1u, 3, 7).Key(TrackA, 0));
            var second = state.GetFloat(new RandomSource(2u, 3, 7).Key(TrackA, 0));

            Assert.AreNotEqual(first, second);
        }
    }
}
