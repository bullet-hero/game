using System;
using System.Runtime.CompilerServices;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Shared.Utils
{
    public static class FrameUtils
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float ToTime(int frame, int framerate)
        {
            AssertFramerate(framerate);
            AssertFrame(frame);
            
            return (float)frame / framerate;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int ToFrame(float time, int framerate)
        {
            AssertFramerate(framerate);
            AssertTime(time);
            
            // use floor, not round. It will be easier to use indexing for arrays and etc
            return (int)Math.Floor(time * framerate); // optimized version of math.floor
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float ToLocalTime(float time, float startTime)
        {
            AssertTime(time);
            AssertTime(startTime);
            
            return time - startTime;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int ToLocalFrame(int frame, int startFrame)
        {
            AssertFrame(frame);
            AssertFrame(startFrame);
            
            return frame - startFrame;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int ToGlobalFrame(int localFrame, int startFrame)
        {
            AssertFrame(localFrame);
            AssertFrame(startFrame);
            
            return startFrame + localFrame;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int LerpFrame(int startFrame, int endFrame, float t)
        {
            AssertFramerate(startFrame);
            AssertFramerate(endFrame);
            
            return (int)Math.Floor(math.lerp(startFrame, endFrame, t)); // optimized version of math.floor
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float LerpTime(float startTime, float endTime, float t)
        {
            AssertTime(startTime);
            AssertTime(endTime);
            
            return math.floor(math.lerp(startTime, endTime, t)); // optimized version of math.floor
        }
        
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void AssertFramerate(int framerate)
            => Debug.Assert(ValidFramerate(framerate), "Framerate must be greater than 0");
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void AssertFrame(int frame)
            => Debug.Assert(ValidFrame(frame), "Frame can't be negative");
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void AssertTime(float time)
            => Debug.Assert(ValidTime(time), "Time can't be negative");
        
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool ValidFramerate(int framerate) => framerate > 0;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool ValidTime(float time) => time >= 0f;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool ValidFrame(int frame) => frame >= 0;
    }
}