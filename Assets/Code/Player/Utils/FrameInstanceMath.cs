using System;
using BH.Player.Models;
using BH.Shared;
using BH.Shared.Collections;
using BH.Shared.Extensions;
using BHSDK.Models;
using BHSDK.Models.Enum.Effects;
using Core.Extensions;
using Core.Models;
using Core.Models.Keyframes;
using Core.Models.Objects;
using Core.Models.Values;
using Core.Utils;
using Unity.Burst;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Player.Utils
{
    [BurstCompile]
    public static class FrameInstanceMath
    {
        public static void GetPos(int frame, float time, AlignmentState pivot, float2 sca,
            ref NativeSlice<PosState> slice, ref FastNoise noise, out float2 pos, out float2 anchor)
        {
            if (slice.Length == 0)
            {
                pos = PosState.Default;
                anchor = float2.zero;
                return;
            }
            
            LevelPlayerMath.FindMatchIndexes(ref slice, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = slice[lowestIndex];
                pos = instance.GetPos(ref noise, pivot, sca);
                anchor = instance.Anchor.GetFloat2(ref noise, instance.Frame);
                return;
            }
            
            // 2 elements case
            var startInstance = slice[lowestIndex];
            var endInstance = slice[highestIndex];
            
            var startValue = startInstance.GetPos(ref noise, pivot, sca);
            var endValue = endInstance.GetPos(ref noise, pivot, sca);
            var startAnchor = startInstance.Anchor.GetFloat2(ref noise, startInstance.Frame);
            var endAnchor = endInstance.Anchor.GetFloat2(ref noise, endInstance.Frame);
            
            // rather use time-based lerp than frame-based lerp, it's more matched with client fps
            var t = (time - startInstance.Time) / (endInstance.Time - startInstance.Time);
            t = Easings.Get(t, endInstance.Ease); // take ease from end
            
            pos = math.lerp(startValue, endValue, t);
            anchor = math.lerp(startAnchor, endAnchor, t);
        }
        
        public static float GetRot(int frame, float time, ref NativeSlice<RotState> slice, ref FastNoise noise)
        {
            if (slice.Length == 0) return RotState.Default;
            LevelPlayerMath.FindMatchIndexes(ref slice, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = slice[lowestIndex];
                return instance.GetFloat(ref noise, instance.Frame);
            }
            
            // 2 elements case
            var startInstance = slice[lowestIndex];
            var endInstance = slice[highestIndex];
            
            var startValue = startInstance.GetFloat(ref noise, startInstance.Frame);
            var endValue = endInstance.GetFloat(ref noise, endInstance.Frame);
            
            // rather use time-based lerp than frame-based lerp, it's more matched with client fps
            var t = (time - startInstance.Time) / (endInstance.Time - startInstance.Time);
            t = Easings.Get(t, endInstance.Ease); // take ease from end
            
            return math.lerp(startValue, endValue, t);
        }

        public static float2 GetSca(int frame, float time, ref NativeSlice<ScaState> slice, ref FastNoise noise)
        {
            if (slice.Length == 0) return ScaState.Default;
            LevelPlayerMath.FindMatchIndexes(ref slice, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = slice[lowestIndex];
                return instance.GetFloat2(ref noise, instance.Frame);
            }
            
            // 2 elements case
            var startInstance = slice[lowestIndex];
            var endInstance = slice[highestIndex];
            
            var startValue = startInstance.GetFloat2(ref noise, startInstance.Frame);
            var endValue = endInstance.GetFloat2(ref noise, endInstance.Frame);
            
            // rather use time-based lerp than frame-based lerp, it's more matched with client fps
            var t = (time - startInstance.Time) / (endInstance.Time - startInstance.Time);
            t = Easings.Get(t, endInstance.Ease); // take ease from end
            
            return math.lerp(startValue, endValue, t);
        }

        public static float4 GetClr(int frame, float time, ref NativeSlice<ClrState> slice, 
            ref FastNoise noise, ref ThemeMatrix themeMatrix)
        {
            if (slice.Length == 0) return ClrState.Default;
            LevelPlayerMath.FindMatchIndexes(ref slice, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = slice[lowestIndex];
                return instance.GetColor(ref noise, ref themeMatrix, instance.Frame);
            }
            
            // 2 elements case
            var startInstance = slice[lowestIndex];
            var endInstance = slice[highestIndex];
            
            var startValue = startInstance.GetColor(ref noise, ref themeMatrix, startInstance.Frame);
            var endValue = endInstance.GetColor(ref noise, ref themeMatrix, endInstance.Frame);
            
            // rather use time-based lerp than frame-based lerp, it's more matched with client fps
            var t = (time - startInstance.Time) / (endInstance.Time - startInstance.Time);
            t = Easings.Get(t, endInstance.Ease); // take ease from end
            
            return math.lerp(startValue, endValue, t);
        }
    }
}