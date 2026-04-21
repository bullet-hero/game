using BH.Shared;
using Core.Extensions;
using Core.Models;
using Core.Models.Groups;
using Core.Models.Keyframes;
using Core.Utils;
using Unity.Collections;
using Unity.Mathematics;

namespace BH.Player.Utils
{
    public static class FrameMath
    {
        public static ThemeMatrix GetTheme(int frame, float time, ref ThemesGroup themesGroup)
        {
            if (themesGroup.Keyframes.Length == 0) return ThemeMatrix.Default;
            var slice = new NativeSlice<ThemeState>(themesGroup.Keyframes.AsArray());
            LevelPlayerMath.FindMatchIndexes(ref slice, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = slice[lowestIndex];
                return themesGroup.Matrices[instance.ThemeIndex];
            }
            
            // 2 elements case
            var startInstance = slice[lowestIndex];
            var endInstance = slice[highestIndex];

            var startValue = themesGroup.Matrices[startInstance.ThemeIndex];
            var endValue = themesGroup.Matrices[endInstance.ThemeIndex];
            
            // rather use time-based lerp than frame-based lerp, it's more matched with client fps
            var t = (time - startInstance.Time) / (endInstance.Time - startInstance.Time);
            t = Easings.Get(t, endInstance.Ease); // take ease from end
            
            return ThemeMatrix.lerp(startValue, endValue, t);
        }
        
        public static float2 GetPos(int frame, float time, ref NativeList<PosState> instances, ref FastNoise noise)
        {
            if (instances.Length == 0) return PosState.Default;
            
            var slice = new NativeSlice<PosState>(instances.AsArray());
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
        
        public static float GetRot(int frame, float time, ref NativeList<RotState> instances, ref FastNoise noise)
        {
            if (instances.Length == 0) return RotState.Default;
            
            var slice = new NativeSlice<RotState>(instances.AsArray());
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

        public static float2 GetSca(int frame, float time, ref NativeList<ScaState> instances, ref FastNoise noise)
        {
            if (instances.Length == 0) return ScaState.Default;
            
            var slice = new NativeSlice<ScaState>(instances.AsArray());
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

        public static float4 GetClr(int frame, float time, ref NativeList<ClrState> instances, 
            ref FastNoise noise, ref ThemeMatrix themeMatrix)
        {
            if (instances.Length == 0) return ClrState.Default;
            
            var slice = new NativeSlice<ClrState>(instances.AsArray());
            LevelPlayerMath.FindMatchIndexes(ref slice, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = slice[lowestIndex];
                return instance.GetColor(ref noise, ref themeMatrix, frame);
            }
            
            // 2 elements case
            var startInstance = slice[lowestIndex];
            var endInstance = slice[highestIndex];
            
            var startValue = startInstance.GetColor(ref noise, ref themeMatrix, frame);
            var endValue = endInstance.GetColor(ref noise, ref themeMatrix, frame);
            
            // rather use time-based lerp than frame-based lerp, it's more matched with client fps
            var t = (time - startInstance.Time) / (endInstance.Time - startInstance.Time);
            t = Easings.Get(t, endInstance.Ease); // take ease from end
            
            return math.lerp(startValue, endValue, t);
        }
        
        public static float2 GetShake(int frame, float time, ref NativeList<ShakeState> instances, ref FastNoise noise)
        {
            if (instances.Length == 0) return ShakeState.Default;
            
            var slice = new NativeSlice<ShakeState>(instances.AsArray());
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
            
            var instance2 = ShakeState.lerp(startInstance, endInstance, t);
            return instance2.GetShake(ref noise, frame);
        }
        
        public static float GetZoom(int frame, float time, ref NativeList<ZoomState> instances, ref FastNoise noise)
        {
            if (instances.Length == 0) return ZoomState.Default;
            
            var slice = new NativeSlice<ZoomState>(instances.AsArray());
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
        
        public static float GetFloat(int frame, float time,
            ref NativeSlice<FloatKeyState> slice, ref FastNoise noise, float fallbackValue)
        {
            if (slice.Length == 0) return fallbackValue;
            
            LevelPlayerMath.FindMatchIndexes(ref slice, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = slice[lowestIndex];
                return instance.Value.GetFloat(ref noise, frame);
            }
            
            // 2 elements case
            var startInstance = slice[lowestIndex];
            var endInstance = slice[highestIndex];
            
            var startValue = startInstance.Value.GetFloat(ref noise, frame);
            var endValue = endInstance.Value.GetFloat(ref noise, frame);
            
            // rather use time-based lerp than frame-based lerp, it's more matched with client fps
            var t = (time - startInstance.Time) / (endInstance.Time - startInstance.Time);
            t = Easings.Get(t, endInstance.Ease); // take ease from end
            
            return math.lerp(startValue, endValue, t);
        }
    }
}