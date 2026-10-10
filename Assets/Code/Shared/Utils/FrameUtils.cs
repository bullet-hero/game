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
        // An assert here is a development contract, not a check on authored data: these helpers inline
        // into Burst jobs, where FrameRules.Assert* throwing would kill the whole batch. So every entry
        // point diagnoses and clamps, and messages stay literals. Docs/Issues/FRAME_ORIGIN_HISTORY.md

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

        // Frames and counts take different doors: a frame is a position and subtracts the origin, a
        // count has none. Use ToFrameCount/ToSecondsCount for a duration, never ToFrame.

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

        // A resolved span can begin before the authored one (an anchored start), so a frame below the
        // first local one is LEGAL on the render path and must pass silently, unlike ToLocalFrame.
        // Clamping holds the first keyframe, which is what an anchor means. FRAME_ORIGIN_HISTORY.md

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
        /// Return frame in format MM:SS.FF, MM and FF are flexible, FF depends on framerate; the
        /// inspector's captions read this. Delegates to <see cref="TimeTextFormatter"/>.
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