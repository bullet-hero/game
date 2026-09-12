using BH.Core.Models;
using BH.Core.Models.Groups;
using BH.Core.Utils;
using BH.GamePlayer.Utils;
using BH.SDK;
using BH.Shared;
using BH.Shared.Extensions;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace BH.GamePlayer.Jobs
{
#if BH_USE_BURST
    [Unity.Burst.BurstCompile(Unity.Burst.FloatPrecision.Low, Unity.Burst.FloatMode.Fast, OptimizeFor = Unity.Burst.OptimizeFor.Performance)]
#endif
    public struct BuildCameraColorJob : IJob
    {
        [ReadOnly] public FrameData Data;
        [ReadOnly] public CameraGroup Camera;
        [ReadOnly] public uint Seed;
        [ReadOnly] public NativeReference<ThemeMatrix> FrameTheme;

        public NativeReference<float4> FrameBackground;

        public void Execute()
        {
            ref var themeThemeRef = ref FrameTheme.GetUnsafeReadOnlyRef();

            FrameBackground.Value = FrameMath.GetColor3(Data.Frame, Data.Time,
                ref Camera.Backgrounds, RandomSource.Global(Seed), RandomTracks.Camera_Background,
                ref themeThemeRef, color.black);
        }
    }
}