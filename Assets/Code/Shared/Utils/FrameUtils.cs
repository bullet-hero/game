using System;
using System.Runtime.CompilerServices;
using System.Text;
using BH.SDK.Models.Enums.Settings;
using BH.SDK.Rules;
using Unity.Mathematics;
using UnityEngine.Assertions;

namespace BH.Shared.Utils
{
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
    public static class FrameUtils
    {
        // AN ASSERT HERE IS A DEVELOPMENT CONTRACT, NOT A CHECK ON AUTHORED DATA, and on this path
        // that difference decides whether the editor survives its own bug. FrameRules.Assert* THROWS,
        // which is right for a managed operation - the exception reaches ErrorReportService and the
        // author gets a report screen with something to send. These helpers inline into Burst jobs
        // instead, where the same throw takes down the whole batch mid-frame rather than one object,
        // and in a Burst player build takes the process with it - so the one level that trips an
        // assert is also the one that can report nothing at all. Every entry point below therefore
        // DIAGNOSES AND CLAMPS: wrong-at-worst and bounded, the same trade
        // BuildInstancesParentingJob makes for an over-deep parent chain.
        //
        // Both halves are load-bearing. UnityEngine.Assertions.Assert is [Conditional("UNITY_ASSERTIONS")],
        // so in a Release player the check and its arguments are gone and the clamp is all that
        // survives - one math.max, cheaper than the compare-and-throw it replaces. And the messages
        // MUST stay literals, for the reason that job spells out: an interpolated one is rebuilt on
        // every call, per object, per frame, and keeps the caller from Burst-compiling at all.
        //
        // The throwing originals are not gone and are not deprecated - FrameRules.Assert* stays the
        // right call in a managed operation, a converter or a validator, where an exception is a
        // report rather than a dead frame.

        private const string FramerateMessage = "Framerate must be greater than 0";
        private const string TimeMessage = "Time can't be negative";
        private const string FrameMessage = "Frame must be at least FrameRules.MinFrame";

        /// <summary> Reports a framerate nothing can be divided by, then returns one that can. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int CheckedFramerate(int framerate)
        {
            Assert.IsTrue(FrameRules.IsValidFramerate(framerate), FramerateMessage);

            return ClampFramerate(framerate);
        }

        /// <summary> Reports a time before the start of the level, then returns one on it. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float CheckedTime(float time)
        {
            Assert.IsTrue(FrameRules.IsValidTime(time), TimeMessage);

            return ClampTime(time);
        }

        /// <summary> Reports a frame off the timeline, <see cref="FrameRules.NoFrame"/> included, then
        /// returns one on it. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int CheckedFrame(int frame)
        {
            Assert.IsTrue(FrameRules.IsValidFrame(frame), FrameMessage);

            return ClampFrame(frame);
        }

        // FRAMES AND COUNTS TAKE DIFFERENT DOORS, and the pair below is why. A frame is a POSITION on
        // a timeline that counts from FrameRules.MinFrame, so converting it to time subtracts the
        // origin; a count is HOW MANY frames something lasts and has no origin to subtract. Before
        // the timeline counted from one the two were numerically identical and several call sites
        // used ToFrame to compute a duration - each of which would now silently gain a frame. Use
        // ToFrameCount/ToSecondsCount there instead; nothing about them is interchangeable.

        /// <summary> The instant a frame begins. Frame <see cref="FrameRules.MinFrame"/> begins at zero,
        /// which is what keeps audio in sync with the timeline's first frame. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float ToTime(int frame, int framerate)
        {
            framerate = CheckedFramerate(framerate);
            frame = CheckedFrame(frame);

            return (float)(frame - FrameRules.MinFrame) / framerate;
        }

        /// <summary> The frame an instant falls on - the cell containing it, never the boundary after. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int ToFrame(float time, int framerate)
        {
            framerate = CheckedFramerate(framerate);
            time = CheckedTime(time);

            // use floor, not round - a time inside a cell belongs to that cell, not to the nearer edge
            return (int)Math.Floor(time * framerate + FrameRules.DeltaFramerate) + FrameRules.MinFrame;
        }

        /// <summary> How many frames a span of seconds lasts. A COUNT, not a frame - no origin is
        /// involved, so this is NOT <see cref="ToFrame"/> and the two are not interchangeable. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int ToFrameCount(float seconds, int framerate)
        {
            framerate = CheckedFramerate(framerate);
            seconds = CheckedTime(seconds);

            return (int)Math.Floor(seconds * framerate + FrameRules.DeltaFramerate);
        }

        /// <summary> How many seconds a count of frames lasts - the inverse of <see cref="ToFrameCount"/>,
        /// and the counterpart <see cref="ToTime"/> must not be used for. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float ToSecondsCount(int frameCount, int framerate)
        {
            framerate = CheckedFramerate(framerate);

            return (float)frameCount / framerate;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int ClampFrame(int frame)
        {
            return math.max(frame, FrameRules.MinFrame);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float ClampTime(float time)
        {
            return math.max(time, FrameRules.MinTime);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int ClampFramerate(int framerate)
        {
            return math.max(framerate, FrameRules.MinFramerate);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float ClampSpeed(float speed)
        {
            return math.clamp(speed, FrameRules.MinSpeed, FrameRules.MaxSpeed);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float FormatSpeed(float speed)
        {
            speed = (float)(Math.Round(speed / FrameRules.SpeedStep) * FrameRules.SpeedStep);
            return math.clamp(speed, FrameRules.MinSpeed, FrameRules.MaxSpeed);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float ToLocalTime(float time, float startTime)
        {
            time = CheckedTime(time);
            startTime = CheckedTime(startTime);

            return time - startTime;
        }

        /// <summary> The loose-int twin of <see cref="BH.SDK.Models.Primitives.FrameSpan.ToLocalFrame"/> -
        /// a local frame is a frame, so the span's own first frame is local
        /// <see cref="FrameRules.MinFrame"/>, not zero. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int ToLocalFrame(int frame, int startFrame)
        {
            frame = CheckedFrame(frame);
            startFrame = CheckedFrame(startFrame);

            return CheckedFrame(frame - startFrame + FrameRules.MinFrame);
        }

        // A RESOLVED SPAN CAN BEGIN BEFORE THE AUTHORED ONE, and exactly one thing makes that
        // representable: an ANCHORED START. FrameSpanFitMath.Fit puts an anchored edge on the
        // parent's edge, LevelState's Ids.Frame2Id takes that resolved span, while the instance's
        // own startFrame stays AUTHORED because every keyframe is stored local to it. So an object
        // whose parent starts earlier than its own authored start is legitimately DRAWN on frames
        // before that start, and ToLocalFrame's assert - correct for every other caller - used to
        // abort the whole Burst batch mid-frame instead of one object (see the level that first
        // showed this: two BG tiles anchored on both edges, authored start 19 under a parent
        // starting at 1, so frames 1..18 threw "Frame must be at least 1" on load).
        //
        // Clamping answers those frames with the first keyframe held, which IS what an anchor means
        // - "this edge follows the parent's", i.e. the object stretches with it. The render path
        // therefore takes this twin and nothing else.
        //
        // WHAT SEPARATES THE TWO IS NOW THE DIAGNOSTIC, not the failure: since neither throws, the
        // twin exists because here a local frame below the first one is LEGAL and must pass in
        // silence, where the same value through ToLocalFrame is a defect and gets reported. Losing
        // that split makes every anchored object log an assertion on every frame it is drawn early.

        /// <summary> <see cref="ToLocalFrame"/> for the render path: a frame before
        /// <paramref name="startFrame"/> resolves to <see cref="FrameRules.MinFrame"/> without a
        /// word, since a resolved span may legitimately begin before the authored one. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int ToLocalFrameClamped(int frame, int startFrame)
        {
            frame = CheckedFrame(frame);
            startFrame = CheckedFrame(startFrame);

            return ClampFrame(frame - startFrame + FrameRules.MinFrame);
        }

        /// <summary> The inverse of <see cref="ToLocalFrame"/>. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int ToGlobalFrame(int localFrame, int startFrame)
        {
            localFrame = CheckedFrame(localFrame);
            startFrame = CheckedFrame(startFrame);

            return startFrame + localFrame - FrameRules.MinFrame;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int LerpFrame(int startFrame, int endFrame, float t)
        {
            startFrame = CheckedFrame(startFrame);
            endFrame = CheckedFrame(endFrame);

            return (int)Math.Floor(math.lerp(startFrame, endFrame, t)); // optimized version of math.floor
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float LerpTime(float startTime, float endTime, float t)
        {
            startTime = CheckedTime(startTime);
            endTime = CheckedTime(endTime);

            // NOTE: this used to floor the result, truncating away all fractional-second
            // precision from a continuous time value (flooring only makes sense for discrete
            // frame indices, see LerpFrame above).
            return math.lerp(startTime, endTime, t);
        }

        private static readonly StringBuilder TextBuilder = new(16);

        /// <summary>
        /// Return frame in format MM:SS.FF, MM and FF are flexible, FF depends on framerate.
        /// The inspector's frame captions read this shape, which is why it keeps its own frame
        /// separator - what a timeline ruler and the playhead readout print is the author's
        /// setting instead (see <see cref="TimeTextFormatter"/>, which this now delegates to so
        /// there is one timecode implementation rather than two).
        /// </summary>
        public static string ToTimeText(int frame, int framerate)
        {
            return TimeTextFormatter.Format(frame, framerate, TimelineTimeFormat.TimecodeFrames,
                1, fixedWidth: true, frameSeparator: '.');
        }

        /// <summary>
        /// Return speed in format " 0.0" or "-0.0" (always minus or space), one decimal digit
        /// matching <see cref="BH.SDK.Rules.FrameRules.SpeedStep"/>
        /// </summary>
        public static string ToSpeedText(float speed)
        {
            TextBuilder.Clear();

            // Sign: always ' ' or '-'
            if (speed < 0f)
            {
                TextBuilder.Append('-');
                speed = -speed;
            }
            else
            {
                TextBuilder.Append(' ');
            }

            var totalHundredths = (int)Math.Round(speed * 10f);

            var intPart = totalHundredths / 10;
            AppendIntPadded(TextBuilder, intPart, 1);

            TextBuilder.Append('.');

            var fracPart = totalHundredths % 10;
            AppendIntPadded(TextBuilder, fracPart, 1);

            return TextBuilder.ToString();
        }

        private static readonly int[] Pow10 =
            { 1, 10, 100, 1000, 10000, 100000, 1000000, 10000000, 100000000, 1000000000 };

        private static void AppendIntPadded(StringBuilder sb, int value, int minDigits)
        {
            var actualDigits = value switch
            {
                < 10 => 1,
                < 100 => 2,
                < 1_000 => 3,
                < 10_000 => 4,
                < 100_000 => 5,
                < 1_000_000 => 6,
                < 10_000_000 => 7,
                < 100_000_000 => 8,
                < 1_000_000_000 => 9,
                _ => 10
            };

            var totalWidth = actualDigits > minDigits ? actualDigits : minDigits;
            var leadingZeros = totalWidth - actualDigits;

            for (var i = 0; i < leadingZeros; i++)
                sb.Append('0');

            var remaining = value;
            var divisor = Pow10[actualDigits - 1];
            for (var i = 0; i < actualDigits; i++)
            {
                var digit = remaining / divisor;
                sb.Append((char)('0' + digit));
                remaining -= digit * divisor;
                divisor /= 10;
            }
        }
    }
}