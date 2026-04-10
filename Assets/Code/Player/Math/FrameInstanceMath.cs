using BH.Shared;
using BH.Shared.Collections;
using BHSDK.Models.Enum;
using Core.Math;
using Core.Models;
using Core.Models.Keyframes;
using Core.Models.Values;
using Unity.Burst;
using Unity.Collections;
using Unity.Mathematics;

namespace BH.Player.Math
{
    [BurstCompile]
    public static class FrameInstanceMath
    {
        public static void GetPos(int frame, float time, AlignmentInstance pivot, float2 sca,
            ref NativeList<PosInstance> instances, ref FastNoise noise, out float2 pos, out float2 anchor)
        {
            if (instances.Length == 0)
            {
                pos = PosInstance.Default;
                anchor = float2.zero;
                return;
            }
            
            var slice = new NativeSlice<PosInstance>(instances.AsArray());
            LevelPlayerMath.FindMatchIndexes(ref slice, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = slice[lowestIndex];
                pos = instance.GetPos(ref noise, pivot, sca);
                anchor = instance.Anchor.GetAlignment(ref noise, instance.Frame);
                return;
            }
            
            // 2 elements case
            var startInstance = slice[lowestIndex];
            var endInstance = slice[highestIndex];
            
            var startValue = startInstance.GetPos(ref noise, pivot, sca);
            var endValue = endInstance.GetPos(ref noise, pivot, sca);
            var startAnchor = startInstance.Anchor.GetAlignment(ref noise, startInstance.Frame);
            var endAnchor = endInstance.Anchor.GetAlignment(ref noise, endInstance.Frame);
            
            // rather use time-based lerp than frame-based lerp, it's more matched with client fps
            var t = (time - startInstance.Time) / (endInstance.Time - startInstance.Time);
            t = Easings.Get(t, endInstance.Ease); // take ease from end
            
            pos = math.lerp(startValue, endValue, t);
            anchor = math.lerp(startAnchor, endAnchor, t);
        }
        
        /*public static void GetPos(int index, int frame, float time, AlignmentInstance pivot, float2 sca,
            ref NativeFlatList2<PosInstance> instances, ref FastNoise noise, out float2 pos, out float2 anchor)
        {
            var length = instances.GetSubArrayLength(index);
            if (length == 0)
            {
                pos = PosInstance.Default;
                anchor = float2.zero;
                return;
            }
            
            var slice = instances.GetSlice(index);
            LevelPlayerMath.FindMatchIndexes(ref slice, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = slice[lowestIndex];
                pos = instance.GetPos(ref noise, pivot, sca);
                anchor = instance.Anchor.GetAlignment(ref noise, instance.Frame);
                return;
            }
            
            // 2 elements case
            var startInstance = slice[lowestIndex];
            var endInstance = slice[highestIndex];
            
            var startValue = startInstance.GetPos(ref noise, pivot, sca);
            var endValue = endInstance.GetPos(ref noise, pivot, sca);
            var startAnchor = startInstance.Anchor.GetAlignment(ref noise, startInstance.Frame);
            var endAnchor = endInstance.Anchor.GetAlignment(ref noise, endInstance.Frame);
            
            // rather use time-based lerp than frame-based lerp, it's more matched with client fps
            var t = (time - startInstance.Time) / (endInstance.Time - startInstance.Time);
            t = Easings.Get(t, endInstance.Ease); // take ease from end
            
            pos = math.lerp(startValue, endValue, t);
            anchor = math.lerp(startAnchor, endAnchor, t);
        }
        
        public static float GetRot(int index, int frame, float time,
            ref NativeFlatList2<RotInstance> instances, ref FastNoise noise)
        {
            var length = instances.GetSubArrayLength(index);
            if (length == 0) return RotInstance.Default;
            
            var slice = instances.GetSlice(index);
            LevelPlayerMath.FindMatchIndexes(ref slice, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = slice[lowestIndex];
                return instance.GetRot(ref noise);
            }
            
            // 2 elements case
            var startInstance = slice[lowestIndex];
            var endInstance = slice[highestIndex];
            
            var startValue = startInstance.GetRot(ref noise);
            var endValue = endInstance.GetRot(ref noise);
            
            // rather use time-based lerp than frame-based lerp, it's more matched with client fps
            var t = (time - startInstance.Time) / (endInstance.Time - startInstance.Time);
            t = Easings.Get(t, endInstance.Ease); // take ease from end
            
            return math.lerp(startValue, endValue, t);
        }

        public static float2 GetSca(int index, int frame, float time,
            ref NativeFlatList2<ScaInstance> instances, ref FastNoise noise)
        {
            var length = instances.GetSubArrayLength(index);
            if (length == 0) return ScaInstance.Default;
            
            var slice = instances.GetSlice(index);
            LevelPlayerMath.FindMatchIndexes(ref slice, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = slice[lowestIndex];
                return instance.GetSca(ref noise);
            }
            
            // 2 elements case
            var startInstance = slice[lowestIndex];
            var endInstance = slice[highestIndex];
            
            var startValue = startInstance.GetSca(ref noise);
            var endValue = endInstance.GetSca(ref noise);
            
            // rather use time-based lerp than frame-based lerp, it's more matched with client fps
            var t = (time - startInstance.Time) / (endInstance.Time - startInstance.Time);
            t = Easings.Get(t, endInstance.Ease); // take ease from end
            
            return math.lerp(startValue, endValue, t);
        }

        public static float4 GetClr(int index, int frame, float time,
            ref NativeFlatList2<ClrInstance> instances, ref FastNoise noise, ref ThemeMatrix themeMatrix)
        {
            var length = instances.GetSubArrayLength(index);
            if (length == 0) return ClrInstance.Default;
            
            var slice = instances.GetSlice(index);
            LevelPlayerMath.FindMatchIndexes(ref slice, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = slice[lowestIndex];
                return instance.GetClr(ref noise, ref themeMatrix);
            }
            
            // 2 elements case
            var startInstance = slice[lowestIndex];
            var endInstance = slice[highestIndex];
            
            var startValue = startInstance.GetClr(ref noise, ref themeMatrix);
            var endValue = endInstance.GetClr(ref noise, ref themeMatrix);
            
            // rather use time-based lerp than frame-based lerp, it's more matched with client fps
            var t = (time - startInstance.Time) / (endInstance.Time - startInstance.Time);
            t = Easings.Get(t, endInstance.Ease); // take ease from end
            
            return math.lerp(startValue, endValue, t);
        }*/
    }
}