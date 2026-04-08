using Core.Math;
using Core.Models;
using Core.Models.Components;
using Unity.Collections;

namespace BH.Player.Math
{
    public static class FrameMath
    {
        public static ThemeMatrix GetTheme(int frame, float time,
            ref NativeList<ThemeInstance> instances, ref NativeList<ThemeMatrix> themes)
        {
            if (instances.Length == 0) return ThemeMatrix.Default;
            var slice = new NativeSlice<ThemeInstance>(instances.AsArray());
            LevelPlayerMath.FindMatchIndexes(ref slice, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex) // 1 element case
            {
                var instance = slice[lowestIndex];
                return themes[instance.ThemeIndex];
            }
            
            // 2 elements case
            var startInstance = slice[lowestIndex];
            var endInstance = slice[highestIndex];

            var startValue = themes[startInstance.ThemeIndex];
            var endValue = themes[endInstance.ThemeIndex];
            
            // rather use time-based lerp than frame-based lerp, it's more matched with client fps
            var t = (time - startInstance.Time) / (endInstance.Time - startInstance.Time);
            t = Easings.Get(t, endInstance.Ease); // take ease from end
            
            return ThemeMatrix.lerp(startValue, endValue, t);
        }
    }
}