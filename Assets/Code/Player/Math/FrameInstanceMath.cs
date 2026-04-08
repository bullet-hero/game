using BH.Shared;
using BH.Shared.Collections;
using Core.Math;
using Core.Models;
using Core.Models.Components;
using Unity.Burst;
using Unity.Collections;
using Unity.Mathematics;

namespace BH.Player.Math
{
    [BurstCompile]
    public static class FrameInstanceMath
    {
        public static float2 GetPos(int index, int frame, float time,
            ref FlattenedList<PosInstance> instances, ref FastNoise noise, ref CameraContext cameraContext)
        {
            var length = instances.Lengths[index];
            if (length == 0) return new float2(0f, 0f);
            
            var offset = instances.Offsets[index];
            var slice = new NativeSlice<PosInstance>(instances.Data.AsArray(), offset, length);
            LevelPlayerMath.FindMatchIndexes(ref slice, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = slice[lowestIndex];
                return instance.GetPos(ref noise, ref cameraContext);
            }
            
            // 2 elements case
            var startInstance = slice[lowestIndex];
            var endInstance = slice[highestIndex];
            
            var startValue = startInstance.GetPos(ref noise, ref cameraContext);
            var endValue = endInstance.GetPos(ref noise, ref cameraContext);
            
            // rather use time-based lerp than frame-based lerp, it's more matched with client fps
            var t = (time - startInstance.Time) / (endInstance.Time - startInstance.Time);
            t = Easings.Get(t, endInstance.Ease); // take ease from end
            
            return math.lerp(startValue, endValue, t);
        }
        
        public static float GetRot(int index, int frame, float time,
            ref FlattenedList<RotInstance> instances, ref FastNoise noise, ref CameraContext cameraContext)
        {
            var length = instances.Lengths[index];
            if (length == 0) return 0f;
            
            var offset = instances.Offsets[index];
            var slice = new NativeSlice<RotInstance>(instances.Data.AsArray(), offset, length);
            LevelPlayerMath.FindMatchIndexes(ref slice, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = slice[lowestIndex];
                return instance.GetRot(ref noise, ref cameraContext);
            }
            
            // 2 elements case
            var startInstance = slice[lowestIndex];
            var endInstance = slice[highestIndex];
            
            var startValue = startInstance.GetRot(ref noise, ref cameraContext);
            var endValue = endInstance.GetRot(ref noise, ref cameraContext);
            
            // rather use time-based lerp than frame-based lerp, it's more matched with client fps
            var t = (time - startInstance.Time) / (endInstance.Time - startInstance.Time);
            t = Easings.Get(t, endInstance.Ease); // take ease from end
            
            return math.lerp(startValue, endValue, t);
        }

        public static float2 GetSca(int index, int frame, float time,
            ref FlattenedList<ScaInstance> instances, ref FastNoise noise, ref CameraContext cameraContext)
        {
            var length = instances.Lengths[index];
            if (length == 0) return new float2(1f, 1f);
            
            var offset = instances.Offsets[index];
            var slice = new NativeSlice<ScaInstance>(instances.Data.AsArray(), offset, length);
            LevelPlayerMath.FindMatchIndexes(ref slice, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = slice[lowestIndex];
                return instance.GetSca(ref noise, ref cameraContext);
            }
            
            // 2 elements case
            var startInstance = slice[lowestIndex];
            var endInstance = slice[highestIndex];
            
            var startValue = startInstance.GetSca(ref noise, ref cameraContext);
            var endValue = endInstance.GetSca(ref noise, ref cameraContext);
            
            // rather use time-based lerp than frame-based lerp, it's more matched with client fps
            var t = (time - startInstance.Time) / (endInstance.Time - startInstance.Time);
            t = Easings.Get(t, endInstance.Ease); // take ease from end
            
            return math.lerp(startValue, endValue, t);
        }

        public static float4 GetClr(int index, int frame, float time,
            ref FlattenedList<ClrInstance> instances, ref FastNoise noise, ref ThemeMatrix themeMatrix)
        {
            var length = instances.Lengths[index];
            if (length == 0) return color.white;
            
            var offset = instances.Offsets[index];
            var slice = new NativeSlice<ClrInstance>(instances.Data.AsArray(), offset, length);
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
        }
    }
}