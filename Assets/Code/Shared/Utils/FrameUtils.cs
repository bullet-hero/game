using System;
using System.Runtime.CompilerServices;
using System.Text;
using BH.SDK.Rules;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Shared.Utils
{
    public static class FrameUtils
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float ToTime(int frame, int framerate)
        {
            FrameRules.AssertFramerate(framerate);
            FrameRules.AssertFrame(frame);
            
            return (float)frame / framerate;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int ToFrame(float time, int framerate)
        {
            FrameRules.AssertFramerate(framerate);
            FrameRules.AssertTime(time);

            // use floor, not round. It will be easier to use indexing for arrays and etc
            return (int)Math.Floor(time * framerate + FrameRules.DeltaFramerate); // optimized version of math.floor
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
            FrameRules.AssertTime(time);
            FrameRules.AssertTime(startTime);
            
            return time - startTime;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int ToLocalFrame(int frame, int startFrame)
        {
            FrameRules.AssertFrame(frame);
            FrameRules.AssertFrame(startFrame);
            FrameRules.AssertFrame(frame - startFrame);
            
            return frame - startFrame;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int ToGlobalFrame(int localFrame, int startFrame)
        {
            FrameRules.AssertFrame(localFrame);
            FrameRules.AssertFrame(startFrame);
            
            return startFrame + localFrame;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int LerpFrame(int startFrame, int endFrame, float t)
        {
            // NOTE: this used to call AssertFramerate (requires > 0), which threw for a
            // perfectly valid startFrame/endFrame of 0 (the first frame). Frames only need
            // to be non-negative, so this asserts frame validity instead.
            FrameRules.AssertFrame(startFrame);
            FrameRules.AssertFrame(endFrame);

            return (int)Math.Floor(math.lerp(startFrame, endFrame, t)); // optimized version of math.floor
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float LerpTime(float startTime, float endTime, float t)
        {
            FrameRules.AssertTime(startTime);
            FrameRules.AssertTime(endTime);

            // NOTE: this used to floor the result, truncating away all fractional-second
            // precision from a continuous time value (flooring only makes sense for discrete
            // frame indices, see LerpFrame above).
            return math.lerp(startTime, endTime, t);
        }
        
        private static readonly StringBuilder TextBuilder = new(16);
        
        /// <summary>
        /// Return frame in format MM:SS.FF, MM and FF are flexible, FF depends on framerate
        /// </summary>
        public static string ToTimeText(int frame, int framerate)
        {
            FrameRules.AssertFramerate(framerate);
            FrameRules.AssertFrame(frame);
            
            TextBuilder.Clear();
            
            var totalSeconds = frame / framerate;
            var frames       = frame % framerate;
            var minutes      = totalSeconds / 60;
            var seconds      = totalSeconds % 60;
            
            AppendIntPadded(TextBuilder, minutes, 2);
            TextBuilder.Append(':');
            
            AppendIntPadded(TextBuilder, seconds, 2);
            TextBuilder.Append('.');
            
            var frameDigits = (framerate - 1) switch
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
            AppendIntPadded(TextBuilder, frames, frameDigits);
            
            return TextBuilder.ToString();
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
        
        private static readonly int[] Pow10 = { 1, 10, 100, 1000, 10000, 100000, 1000000, 10000000, 100000000, 1000000000 };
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