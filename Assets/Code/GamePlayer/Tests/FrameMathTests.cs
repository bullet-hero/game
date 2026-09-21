using BH.Core.Models;
using BH.Core.Models.Groups;
using BH.Core.Models.Instances;
using BH.Core.Models.KeyStates;
using BH.Core.Utils;
using BH.GamePlayer.Utils;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Enums.Values;
using BH.SDK.Models.Events;
using BH.SDK.Models.Primitives;
using BH.Shared.Collections;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;
using BH.SDK.Rules;

namespace BH.GamePlayer.Tests
{
    // THE INTERPOLATOR. Every position, rotation, scale, size, anchor, pivot, colour, UV, camera
    // track, audio track and post-processing value in a running level comes out of this file, and
    // until now nothing asserted a line of it. There is no failure mode here that reports itself:
    // a wrong bracket, a wrong t or a fallback that never fires all produce a perfectly valid
    // number, and the level simply plays differently.
    //
    // Four rules are worth naming, because each of them is a decision rather than an implementation
    // detail, and each is asserted below:
    //
    // - AN EMPTY TRACK IS VALID DATA. It means "use BH.Shared.defaults for this field", not
    //   "missing" - most objects in a real level carry two or three of the seven transform tracks.
    // - BLENDING IS BY TIME, NEVER BY FRAME. Time is what matches the client's own fps; the frame
    //   only picks which two keys bracket the playhead.
    // - THE EASE COMES OFF THE LATER KEY. A curve describes the segment ARRIVING at its key, so a
    //   track can start Linear and finish InOutCubic.
    // - THE TWO LOOKUPS MUST AGREE. FindBoundIndexes scans a NativeSlice linearly, its Sorted twin
    //   binary-searches a NativeSortedList; the same data through either has to answer the same,
    //   which is what the parity tests below are for.
    //
    // The Global* family adds one more: its keys are LOCAL to the object's own span, so the same
    // authored animation plays identically wherever the object is moved on the timeline.

    public class FrameMathTests
    {
        private const int Framerate = 60;
        private const float Tolerance = 1e-4f;

        // An arbitrary 16:9, standing in for what BuildCameraJob is handed at schedule time - the
        // point of every test below is that the number comes from the caller and not from Screen.
        private const float RealAspect = 16f / 9f;

        private static RandomSource Source => RandomSource.Global(1u);
        private const int Track = 0x0101;

        private static float Time(int frame) => frame / (float)Framerate;

        // Frames are given as OFFSETS from the timeline's (or the span's) first frame - F puts
        // one on the timeline - so these tests pin what the math DOES rather than where the
        // timeline starts. See BH.SDK.Tests.FrameOriginTests for the origin itself.
        private static int F(int offset) => FrameRules.MinFrame + offset;

        private static FloatKeyState Key(float value, int frame, EaseType ease = EaseType.Linear)
            => new(value, F(frame), Time(frame), ease);

        private static NativeList<FloatKeyState> List(params FloatKeyState[] keys)
        {
            var list = new NativeList<FloatKeyState>(math.max(1, keys.Length), Allocator.Temp);
            foreach (var key in keys) list.Add(key);
            return list;
        }

        private static NativeSortedList<int, FloatKeyState> Sorted(params FloatKeyState[] keys)
        {
            var list = new NativeSortedList<int, FloatKeyState>(math.max(1, keys.Length), Allocator.Temp);
            foreach (var key in keys) list.Add(key.frame, key);
            return list;
        }

        // ------------------------------------------------------------------------------------
        // Empty tracks
        // ------------------------------------------------------------------------------------

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetFloat_EmptyTrack_ReturnsTheFallback()
        {
            var list = List();
            try
            {
                Assert.AreEqual(7.5f, FrameMath.GetFloat(F(0), 0f, ref list, Source, Track, 7.5f), Tolerance);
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
        public void GetFloat_EmptySortedTrack_ReturnsTheFallback()
        {
            var list = Sorted();
            try
            {
                Assert.AreEqual(7.5f, FrameMath.GetFloat(F(0), 0f, ref list, Source, Track, 7.5f), Tolerance);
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
        public void GetFloat2_EmptyTrack_ReturnsTheFallback()
        {
            var list = new NativeList<Float2KeyState>(1, Allocator.Temp);
            try
            {
                var fallback = new float2(3f, 4f);
                Assert.AreEqual(fallback, FrameMath.GetFloat2(F(0), 0f, ref list, Source, Track, fallback));
            }
            finally
            {
                list.Dispose();
            }
        }

        // ------------------------------------------------------------------------------------
        // One key, and the two clamps
        // ------------------------------------------------------------------------------------

        // A single key is a constant track, not a ramp from zero - and the clamps either side are
        // what makes a track that starts at frame 100 hold its first value from frame 0 rather than
        // resolving to a fallback the author never wrote.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetFloat_SingleKey_HoldsThatValueOnEveryFrame()
        {
            var list = List(Key(4f, 50));
            try
            {
                Assert.AreEqual(4f, FrameMath.GetFloat(F(0), 0f, ref list, Source, Track, -1f), Tolerance);
                Assert.AreEqual(4f, FrameMath.GetFloat(F(50), Time(50), ref list, Source, Track, -1f), Tolerance);
                Assert.AreEqual(4f, FrameMath.GetFloat(F(500), Time(500), ref list, Source, Track, -1f), Tolerance);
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
        public void GetFloat_OutsideTheAuthoredRange_ClampsToTheNearestKey()
        {
            var list = List(Key(10f, 30), Key(20f, 90));
            try
            {
                Assert.AreEqual(10f, FrameMath.GetFloat(F(0), 0f, ref list, Source, Track, -1f), Tolerance);
                Assert.AreEqual(20f, FrameMath.GetFloat(F(600), Time(600), ref list, Source, Track, -1f), Tolerance);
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
        public void GetFloat_OnAKeysOwnFrame_ReturnsThatKeyExactly()
        {
            var list = List(Key(10f, 0), Key(20f, 60), Key(30f, 120));
            try
            {
                Assert.AreEqual(20f, FrameMath.GetFloat(F(60), Time(60), ref list, Source, Track, -1f), Tolerance);
            }
            finally
            {
                list.Dispose();
            }
        }

        // ------------------------------------------------------------------------------------
        // Blending
        // ------------------------------------------------------------------------------------

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetFloat_BetweenTwoKeys_LerpsByTime()
        {
            var list = List(Key(0f, 0), Key(10f, 60));
            try
            {
                Assert.AreEqual(5f, FrameMath.GetFloat(F(30), 0.5f, ref list, Source, Track, -1f), Tolerance);
                Assert.AreEqual(2.5f, FrameMath.GetFloat(F(15), 0.25f, ref list, Source, Track, -1f), Tolerance);
            }
            finally
            {
                list.Dispose();
            }
        }

        // The blend runs on TIME, so a playhead sitting between two frames resolves between two
        // frames' worth of value - this is the difference between 60fps content played on a 144Hz
        // screen looking smooth and looking stepped.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetFloat_BetweenTwoFrames_ResolvesBetweenThem()
        {
            var list = List(Key(0f, 0), Key(10f, 60));
            try
            {
                var onFrame = FrameMath.GetFloat(F(30), Time(30), ref list, Source, Track, -1f);
                var halfPast = FrameMath.GetFloat(F(30), Time(30) + Time(1) * 0.5f, ref list, Source, Track, -1f);

                Assert.Greater(halfPast, onFrame);
            }
            finally
            {
                list.Dispose();
            }
        }

        /// <summary> The ease describes the segment ARRIVING at a key, so it is the later one's. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetFloat_TakesTheEaseFromTheLaterKey()
        {
            // Constant floors t, so the pair holds the START value for the whole segment. The first
            // key's own ease is Linear - if the lower key's ease were used, this would blend.
            var list = List(Key(0f, 0), Key(10f, 60, EaseType.Constant));
            try
            {
                Assert.AreEqual(0f, FrameMath.GetFloat(F(30), 0.5f, ref list, Source, Track, -1f), Tolerance);
                Assert.AreEqual(10f, FrameMath.GetFloat(F(60), 1f, ref list, Source, Track, -1f), Tolerance);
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
        public void GetFloat_WithAnEasedEndKey_FollowsThatCurve()
        {
            var list = List(Key(0f, 0), Key(10f, 60, EaseType.InQuad));
            try
            {
                // InQuad(0.5) = 0.25
                Assert.AreEqual(2.5f, FrameMath.GetFloat(F(30), 0.5f, ref list, Source, Track, -1f), Tolerance);
            }
            finally
            {
                list.Dispose();
            }
        }

        // Bool never blends - there is no half-true - so a pair always reads its LOWER key, which is
        // the same "floor" convention EaseType.Constant spells for numbers.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetBool_BetweenTwoKeys_HoldsTheLowerOne()
        {
            var list = new NativeList<BoolKeyState>(2, Allocator.Temp);
            try
            {
                list.Add(new BoolKeyState(false, 0, 0f));
                list.Add(new BoolKeyState(true, 60, 1f));

                Assert.IsFalse(FrameMath.GetBool(F(30), ref list, true));
                Assert.IsTrue(FrameMath.GetBool(F(60), ref list, false));
                Assert.IsTrue(FrameMath.GetBool(F(90), ref list, false));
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
        public void GetBool_EmptyTrack_ReturnsTheFallback()
        {
            var list = new NativeList<BoolKeyState>(1, Allocator.Temp);
            try
            {
                Assert.IsTrue(FrameMath.GetBool(F(0), ref list, true));
                Assert.IsFalse(FrameMath.GetBool(F(0), ref list, false));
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
        public void GetInt_BetweenTwoKeys_LerpsAndTruncates()
        {
            var list = new NativeList<IntKeyState>(2, Allocator.Temp);
            try
            {
                list.Add(new IntKeyState(0, 0, 0f, EaseType.Linear));
                list.Add(new IntKeyState(10, 60, 1f, EaseType.Linear));

                // (int)lerp(0, 10, 0.55) = (int)5.5 = 5 - truncation, not rounding.
                Assert.AreEqual(5, FrameMath.GetInt(F(33), 0.55f, ref list, Source, Track, -1));
            }
            finally
            {
                list.Dispose();
            }
        }

        // ------------------------------------------------------------------------------------
        // The two lookups must agree
        // ------------------------------------------------------------------------------------

        // FindBoundIndexes walks a slice; FindBoundIndexesSorted binary-searches. Both bracket the
        // same playhead, and every camera/post-processing track goes through the second while every
        // per-object track goes through the first - a divergence would show up as the camera and
        // its content easing differently through the same pair of frames.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void GetFloat_ListAndSortedOverloads_AgreeOnEveryFrame()
        {
            var keys = new[] { Key(0f, 0), Key(10f, 30, EaseType.InOutCubic), Key(-5f, 90), Key(2f, 120) };
            var list = List(keys);
            var sorted = Sorted(keys);
            try
            {
                for (var frame = 0; frame <= 150; frame++)
                {
                    var time = Time(frame);
                    var fromList = FrameMath.GetFloat(F(frame), time, ref list, Source, Track, -1f);
                    var fromSorted = FrameMath.GetFloat(F(frame), time, ref sorted, Source, Track, -1f);

                    Assert.AreEqual(fromList, fromSorted, Tolerance, "frame " + frame);
                }
            }
            finally
            {
                list.Dispose();
                sorted.Dispose();
            }
        }

        // ------------------------------------------------------------------------------------
        // The Global family - keys local to the object's own span
        // ------------------------------------------------------------------------------------

        private static RectInstance Instance(int startFrame, int endFrame)
            => new(F(startFrame), F(endFrame), Time(startFrame), Time(endFrame));

        private static NativeList<Float2KeyState> Float2List(params Float2KeyState[] keys)
        {
            var list = new NativeList<Float2KeyState>(math.max(1, keys.Length), Allocator.Temp);
            foreach (var key in keys) list.Add(key);
            return list;
        }

        private static Float2KeyState Float2Key(float2 value, int localFrame, EaseType ease = EaseType.Linear)
            => new(value, F(localFrame), Time(localFrame), ease);

        // An object's keyframes are stored LOCAL to its span start, so moving the object on the
        // timeline replays the same animation rather than resampling it against the level clock.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void GetGlobalFloat2_ResolvesKeysAgainstTheObjectsOwnStart()
        {
            var instance = Instance(30, 90);
            var list = Float2List(Float2Key(new float2(0f, 0f), 0), Float2Key(new float2(10f, 20f), 30));
            var slice = new NativeSlice<Float2KeyState>(list.AsArray());
            try
            {
                // Global frame 45 is local frame 15 - halfway between the two keys.
                var value = FrameMath.GetGlobalFloat2(F(45), Time(45), ref instance, ref slice,
                    Source, Track, float2.zero);

                Assert.AreEqual(5f, value.x, Tolerance);
                Assert.AreEqual(10f, value.y, Tolerance);
            }
            finally
            {
                list.Dispose();
            }
        }

        /// <summary> The same authored track played from a later start resolves identically. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void GetGlobalFloat2_IsInvariantToWhereTheObjectSitsOnTheTimeline()
        {
            var list = Float2List(Float2Key(new float2(0f, 0f), 0), Float2Key(new float2(10f, 20f), 30));
            var slice = new NativeSlice<Float2KeyState>(list.AsArray());
            try
            {
                var early = Instance(0, 60);
                var late = Instance(600, 660);

                var atEarly = FrameMath.GetGlobalFloat2(F(15), Time(15), ref early, ref slice,
                    Source, Track, float2.zero);
                var atLate = FrameMath.GetGlobalFloat2(F(615), Time(615), ref late, ref slice,
                    Source, Track, float2.zero);

                Assert.AreEqual(atEarly.x, atLate.x, Tolerance);
                Assert.AreEqual(atEarly.y, atLate.y, Tolerance);
            }
            finally
            {
                list.Dispose();
            }
        }

        // A FRAME BEFORE THE OBJECT'S OWN START IS LEGAL ON THIS PATH, and the two cases below are
        // the whole of what the render path owes it. An ANCHORED START sits on the parent's start
        // while the instance keeps the AUTHORED one, so Frame2Id hands these methods frames the
        // object has no local timeline for - which used to throw "Frame must be at least 1" out of
        // a Burst job and take the whole batch with it. The answer is the first keyframe held: the
        // clamped frame, and a local time clamped with it so the first segment is not extrapolated
        // backwards. See FrameUtils.ToLocalFrameClamped.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void GetGlobalFloat2_FrameBeforeTheObjectsStart_HoldsTheFirstKey()
        {
            // The shape of the level that found this: a child anchored onto a parent starting 18
            // frames before its own authored start.
            var instance = Instance(18, 300);
            var list = Float2List(Float2Key(new float2(3f, 4f), 0), Float2Key(new float2(10f, 20f), 30));
            var slice = new NativeSlice<Float2KeyState>(list.AsArray());
            try
            {
                var value = FrameMath.GetGlobalFloat2(F(0), Time(0), ref instance, ref slice,
                    Source, Track, float2.zero);

                Assert.AreEqual(3f, value.x, Tolerance, "the lead-in holds the first key, never extrapolates");
                Assert.AreEqual(4f, value.y, Tolerance);
            }
            finally
            {
                list.Dispose();
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void GetGlobalFloat2_FrameBeforeTheFirstKey_HoldsTheFirstKey()
        {
            // Same lead-in, but the track's own first key sits later than the clamped frame - the
            // single-key branch, where no interpolation happens at all.
            var instance = Instance(18, 300);
            var list = Float2List(Float2Key(new float2(3f, 4f), 10), Float2Key(new float2(10f, 20f), 30));
            var slice = new NativeSlice<Float2KeyState>(list.AsArray());
            try
            {
                var value = FrameMath.GetGlobalFloat2(F(5), Time(5), ref instance, ref slice,
                    Source, Track, float2.zero);

                Assert.AreEqual(3f, value.x, Tolerance);
                Assert.AreEqual(4f, value.y, Tolerance);
            }
            finally
            {
                list.Dispose();
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void GetGlobalFloat2_EmptySlice_ReturnsTheFallback()
        {
            var instance = Instance(0, 60);
            var list = Float2List();
            var slice = new NativeSlice<Float2KeyState>(list.AsArray());
            try
            {
                var fallback = new float2(1f, 2f);
                Assert.AreEqual(fallback, FrameMath.GetGlobalFloat2(F(10), Time(10), ref instance,
                    ref slice, Source, Track, fallback));
            }
            finally
            {
                list.Dispose();
            }
        }

        // TWO KEYS ON ONE FRAME, which per-object tracks reject upstream (RuleCollectionUnique)
        // but a generator or an inframe object can still produce. What matters is that the pair
        // resolves to a value somebody authored rather than to a NaN - a NaN reaching a transform
        // takes the object off screen entirely and reports nothing.
        //
        // Which of the two wins is the bracket search's doing, not a rule: FindBoundIndexes keeps
        // the LAST key below the playhead, so both duplicates land on the same side and the later
        // one is returned through the single-key branch. FrameMath's own equal-frame guard is
        // therefore unreachable from here - it exists for a caller that brackets differently.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void GetGlobalFloat2_TwoKeysOnOneFrame_ResolvesToAnAuthoredValueRatherThanNaN()
        {
            var instance = Instance(0, 60);
            var list = Float2List(Float2Key(new float2(1f, 1f), 10), Float2Key(new float2(9f, 9f), 10));
            var slice = new NativeSlice<Float2KeyState>(list.AsArray());
            try
            {
                var value = FrameMath.GetGlobalFloat2(F(20), Time(20), ref instance, ref slice,
                    Source, Track, float2.zero);

                Assert.IsFalse(float.IsNaN(value.x));
                Assert.AreEqual(9f, value.x, Tolerance, "the later duplicate is what the search keeps");
            }
            finally
            {
                list.Dispose();
            }
        }

        // A text effect resolves a MODE alongside its number, and the mode comes off the later key
        // for the same reason the ease does - a track can start writing forward and finish from the
        // centre. Taking the earlier one would make the last key's setting unreachable.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void GetGlobalTextEffect_TakesTheModeFromTheLaterKey()
        {
            var instance = Instance(0, 60);
            var list = new NativeList<TextEffectKeyState>(2, Allocator.Temp);
            try
            {
                list.Add(new TextEffectKeyState(0f, 1, 0, 0f, EaseType.Linear));
                list.Add(new TextEffectKeyState(1f, 7, 60, 1f, EaseType.Linear));
                var slice = new NativeSlice<TextEffectKeyState>(list.AsArray());

                var value = FrameMath.GetGlobalTextEffect(F(30), 0.5f, ref instance, ref slice,
                    -1f, 0, out var mode);

                Assert.AreEqual(0.5f, value, Tolerance);
                Assert.AreEqual(7, mode);
            }
            finally
            {
                list.Dispose();
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void GetGlobalTextEffect_EmptySlice_ReturnsBothFallbacks()
        {
            var instance = Instance(0, 60);
            var list = new NativeList<TextEffectKeyState>(1, Allocator.Temp);
            try
            {
                var slice = new NativeSlice<TextEffectKeyState>(list.AsArray());

                var value = FrameMath.GetGlobalTextEffect(F(30), 0.5f, ref instance, ref slice,
                    0.25f, 3, out var mode);

                Assert.AreEqual(0.25f, value, Tolerance);
                Assert.AreEqual(3, mode);
            }
            finally
            {
                list.Dispose();
            }
        }

        // ------------------------------------------------------------------------------------
        // Themes
        // ------------------------------------------------------------------------------------

        private static ThemesGroup Themes(int capacity = 4) => new(capacity, capacity);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetTheme_WithNoKeyframes_IsTheDefaultMatrix()
        {
            var themes = Themes();
            try
            {
                var matrix = FrameMath.GetTheme(F(0), 0f, ref themes);

                Assert.AreEqual(ThemeMatrix.Default[0], matrix[0]);
            }
            finally
            {
                themes.Dispose();
            }
        }

        // A keyframe can outlive the theme it points at - removing a theme resource deliberately
        // does not cascade into the keyframes referencing it. Inside a job there is nothing to
        // catch a missing-key exception, so the fallback is the default matrix.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void GetTheme_KeyframePointingAtANoLongerRegisteredTheme_FallsBackToDefault()
        {
            var themes = Themes();
            try
            {
                themes.Keyframes.Add(F(0), new ThemeKeyState(new ThemeKeyframe(ThemeId.NewId(), F(0)), Framerate));

                var matrix = FrameMath.GetTheme(F(0), 0f, ref themes);

                Assert.AreEqual(ThemeMatrix.Default[0], matrix[0]);
            }
            finally
            {
                themes.Dispose();
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void GetTheme_BetweenTwoThemes_LerpsTheWholeMatrix()
        {
            var themes = Themes();
            try
            {
                var black = ThemeId.NewId();
                var white = ThemeId.NewId();
                themes.Matrices.Add(black, new ThemeMatrix(new float4(0f, 0f, 0f, 1f)));
                themes.Matrices.Add(white, new ThemeMatrix(new float4(1f, 1f, 1f, 1f)));

                themes.Keyframes.Add(F(0), new ThemeKeyState(new ThemeKeyframe(black, F(0)), Framerate));
                themes.Keyframes.Add(F(60), new ThemeKeyState(new ThemeKeyframe(white, F(60)), Framerate));

                var matrix = FrameMath.GetTheme(F(30), 0.5f, ref themes);

                Assert.AreEqual(0.5f, matrix[0].x, Tolerance);
                Assert.AreEqual(0.5f, matrix[63].z, Tolerance);
            }
            finally
            {
                themes.Dispose();
            }
        }

        // ------------------------------------------------------------------------------------
        // Screen limit
        // ------------------------------------------------------------------------------------

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetScreenLimit_BetweenTwoFixedAspects_LerpsBetweenThem()
        {
            var list = new NativeSortedList<int, ScreenLimitKeyState>(2, Allocator.Temp);
            try
            {
                list.Add(0, new ScreenLimitKeyState
                {
                    value1 = 1f, frame = 0, time = 0f, ease = EaseType.Linear, type = ScreenLimitType.Fixed,
                });
                list.Add(60, new ScreenLimitKeyState
                {
                    value1 = 2f, frame = 60, time = 1f, ease = EaseType.Linear, type = ScreenLimitType.Fixed,
                });

                Assert.AreEqual(1.5f, FrameMath.GetScreenLimit(F(30), 0.5f, ref list, RealAspect), Tolerance);
            }
            finally
            {
                list.Dispose();
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetScreenLimit_NoKeyframes_ReturnsTheSuppliedRealAspect()
        {
            var list = new NativeSortedList<int, ScreenLimitKeyState>(1, Allocator.Temp);
            try
            {
                Assert.AreEqual(RealAspect, FrameMath.GetScreenLimit(F(0), 0f, ref list, RealAspect), Tolerance);
            }
            finally
            {
                list.Dispose();
            }
        }

        // The whole point of passing the aspect in rather than reading Screen: a None state must
        // answer with EXACTLY the number the caller measured, or GameCameraService divides one
        // reading of the screen by another and letterboxes a level that asked for no bars.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetScreenLimit_NoneState_ReturnsTheSuppliedRealAspectExactly()
        {
            var list = new NativeSortedList<int, ScreenLimitKeyState>(1, Allocator.Temp);
            try
            {
                list.Add(0, new ScreenLimitKeyState
                {
                    value1 = 3f, value2 = 4f, frame = 0, time = 0f,
                    ease = EaseType.Linear, type = ScreenLimitType.None,
                });

                Assert.AreEqual(RealAspect, FrameMath.GetScreenLimit(F(0), 0f, ref list, RealAspect));
            }
            finally
            {
                list.Dispose();
            }
        }

        [TestCase(1f, 2f, 1.5f)]
        [TestCase(3f, 2f, 2f)]
        [TestCase(1.7f, 1.7f, 1.7f)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetScreenLimit_BoundsState_ClampsTheSuppliedRealAspect(
            float realAspect, float max, float expected)
        {
            var list = new NativeSortedList<int, ScreenLimitKeyState>(1, Allocator.Temp);
            try
            {
                list.Add(0, new ScreenLimitKeyState
                {
                    value1 = 1.5f, value2 = max, frame = 0, time = 0f,
                    ease = EaseType.Linear, type = ScreenLimitType.Bounds,
                });

                Assert.AreEqual(expected, FrameMath.GetScreenLimit(F(0), 0f, ref list, realAspect), Tolerance);
            }
            finally
            {
                list.Dispose();
            }
        }

        // ------------------------------------------------------------------------------------
        // Shake - per-frame, not per-keyframe
        // ------------------------------------------------------------------------------------

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetShake_EmptyTrack_ReturnsTheFallback()
        {
            var list = new NativeList<ShakeState>(1, Allocator.Temp);
            try
            {
                Assert.AreEqual(float2.zero, FrameMath.GetShake(F(0), 0f, ref list, Source, float2.zero));
            }
            finally
            {
                list.Dispose();
            }
        }

        /// <summary> A shake is a vibration: it redraws every frame while the value keys stand still. </summary>
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetShake_WithOneKey_StillMovesFromFrameToFrame()
        {
            var list = new NativeList<ShakeState>(1, Allocator.Temp);
            try
            {
                list.Add(new ShakeState
                {
                    intensity = new float2(1f, 1f), speed = 1f, frame = 0, time = 0f, ease = EaseType.Linear,
                });

                var first = FrameMath.GetShake(F(10), Time(10), ref list, Source, float2.zero);
                var second = FrameMath.GetShake(F(11), Time(11), ref list, Source, float2.zero);

                Assert.AreNotEqual(first, second);
                // ...and it is still an ADDRESS, so asking twice gives the same answer.
                Assert.AreEqual(first, FrameMath.GetShake(F(10), Time(10), ref list, Source, float2.zero));
            }
            finally
            {
                list.Dispose();
            }
        }
    }
}