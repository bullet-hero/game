using BH.Core.Models;
using BH.Core.Models.Groups;
using BH.Player.Utils;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;

namespace BH.Player.Jobs
{
#if BH_USE_BURST
    [Unity.Burst.BurstCompile(Unity.Burst.FloatPrecision.Low, Unity.Burst.FloatMode.Fast, OptimizeFor = Unity.Burst.OptimizeFor.Performance)]
#endif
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