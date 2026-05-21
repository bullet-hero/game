using System;
using System.Runtime.CompilerServices;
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
            return (int)Math.Floor(time * framerate); // optimized version of math.floor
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
            FrameRules.AssertFramerate(startFrame);
            FrameRules.AssertFramerate(endFrame);
            
            return (int)Math.Floor(math.lerp(startFrame, endFrame, t)); // optimized version of math.floor
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float LerpTime(float startTime, float endTime, float t)
        {
            FrameRules.AssertTime(startTime);
            FrameRules.AssertTime(endTime);
            
            return math.floor(math.lerp(startTime, endTime, t)); // optimized version of math.floor
        }
    }
}