using BH.Player.Utils;
using Core.Models;
using Core.Models.Groups;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;

namespace BH.Player.Jobs
{
    // [BurstCompile(FloatPrecision.Low, FloatMode.Fast, OptimizeFor = OptimizeFor.Performance)]
    public struct BuildThemeJob : IJob
    {
        [ReadOnly] public LevelPlayer.FrameData Data;
        [ReadOnly] public ThemesGroup Themes;
        
        [NativeDisableContainerSafetyRestriction]
        public NativeReference<ThemeMatrix> OutputFrameTheme;
        
        public void Execute()
        {
            OutputFrameTheme.Value = FrameMath.GetTheme(Data.Frame, Data.Time, ref Themes);
        }
    }
}