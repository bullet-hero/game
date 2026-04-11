using BH.Shared;
using Core.Math;
using Core.Models;
using Core.Models.Data;
using Core.Models.Keyframes;
using Unity.Collections;
using Unity.Mathematics;

namespace BH.Player.Utils
{
    public static class FrameMath
    {
        public static ThemeMatrix GetTheme(int frame, float time, ref ThemeData themeData)
        {
            if (themeData.Keyframes.Length == 0) return ThemeMatrix.Default;
            var slice = new NativeSlice<ThemeInstance>(themeData.Keyframes.AsArray());
            LevelPlayerMath.FindMatchIndexes(ref slice, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = slice[lowestIndex];
                return themeData.Matrices[instance.ThemeIndex];
            }
            
            // 2 elements case
            var startInstance = slice[lowestIndex];
            var endInstance = slice[highestIndex];

            var startValue = themeData.Matrices[startInstance.ThemeIndex];
            var endValue = themeData.Matrices[endInstance.ThemeIndex];
            
            // rather use time-based lerp than frame-based lerp, it's more matched with client fps
            var t = (time - startInstance.Time) / (endInstance.Time - startInstance.Time);
            t = Easings.Get(t, endInstance.Ease); // take ease from end
            
            return ThemeMatrix.lerp(startValue, endValue, t);
        }
        
        public static float2 GetPos(int frame, float time, ref NativeList<PosInstance> instances, ref FastNoise noise)
        {
            if (instances.Length == 0) return PosInstance.Default;
            
            var slice = new NativeSlice<PosInstance>(instances.AsArray());
            LevelPlayerMath.FindMatchIndexes(ref slice, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = slice[lowestIndex];
                return instance.GetPos(ref noise);
            }
            
            // 2 elements case
            var startInstance = slice[lowestIndex];
            var endInstance = slice[highestIndex];
            
            var startValue = startInstance.GetPos(ref noise);
            var endValue = endInstance.GetPos(ref noise);
            
            // rather use time-based lerp than frame-based lerp, it's more matched with client fps
            var t = (time - startInstance.Time) / (endInstance.Time - startInstance.Time);
            t = Easings.Get(t, endInstance.Ease); // take ease from end
            
            return math.lerp(startValue, endValue, t);
        }
        
        public static float GetRot(int frame, float time, ref NativeList<RotInstance> instances, ref FastNoise noise)
        {
            if (instances.Length == 0) return RotInstance.Default;
            
            var slice = new NativeSlice<RotInstance>(instances.AsArray());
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

        public static float2 GetSca(int frame, float time, ref NativeList<ScaInstance> instances, ref FastNoise noise)
        {
            if (instances.Length == 0) return ScaInstance.Default;
            
            var slice = new NativeSlice<ScaInstance>(instances.AsArray());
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

        public static float4 GetClr(int frame, float time, ref NativeList<ClrInstance> instances, 
            ref FastNoise noise, ref ThemeMatrix themeMatrix)
        {
            if (instances.Length == 0) return ClrInstance.Default;
            
            var slice = new NativeSlice<ClrInstance>(instances.AsArray());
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
        
        public static float2 GetShake(int frame, float time, ref NativeList<ShakeInstance> instances, ref FastNoise noise)
        {
            if (instances.Length == 0) return ShakeInstance.Default;
            
            var slice = new NativeSlice<ShakeInstance>(instances.AsArray());
            LevelPlayerMath.FindMatchIndexes(ref slice, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = slice[lowestIndex];
                return instance.GetShake(ref noise, frame);
            }
            
            // 2 elements case
            var startInstance = slice[lowestIndex];
            var endInstance = slice[highestIndex];
            
            // rather use time-based lerp than frame-based lerp, it's more matched with client fps
            var t = (time - startInstance.Time) / (endInstance.Time - startInstance.Time);
            t = Easings.Get(t, endInstance.Ease); // take ease from end
            
            var instance2 = ShakeInstance.lerp(startInstance, endInstance, t);
            return instance2.GetShake(ref noise, frame);
        }
        
        public static float GetZoom(int frame, float time, ref NativeList<ZoomInstance> instances, ref FastNoise noise)
        {
            if (instances.Length == 0) return ZoomInstance.Default;
            
            var slice = new NativeSlice<ZoomInstance>(instances.AsArray());
            LevelPlayerMath.FindMatchIndexes(ref slice, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = slice[lowestIndex];
                return instance.GetZoom(ref noise);
            }
            
            // 2 elements case
            var startInstance = slice[lowestIndex];
            var endInstance = slice[highestIndex];
            
            var startValue = startInstance.GetZoom(ref noise);
            var endValue = endInstance.GetZoom(ref noise);
            
            // rather use time-based lerp than frame-based lerp, it's more matched with client fps
            var t = (time - startInstance.Time) / (endInstance.Time - startInstance.Time);
            t = Easings.Get(t, endInstance.Ease); // take ease from end
            
            return math.lerp(startValue, endValue, t);
        }
    }
}