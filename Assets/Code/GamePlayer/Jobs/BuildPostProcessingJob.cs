using BH.Core.Models;
using BH.Core.Models.Groups;
using BH.GamePlayer.Models.PostProcessing;
using BH.GamePlayer.Utils;
using BH.Shared;
using BH.Shared.Extensions;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;

namespace BH.GamePlayer.Jobs
{
#if BH_USE_BURST
    [Unity.Burst.BurstCompile(Unity.Burst.FloatPrecision.Low, Unity.Burst.FloatMode.Fast, OptimizeFor = Unity.Burst.OptimizeFor.Performance)]
#endif
    public struct BuildPostProcessingJob : IJob
    {
        [ReadOnly] public FrameData Data;
        [ReadOnly] public PostProcessingGroup PostProcessing;
        [ReadOnly] public uint Seed;
        [ReadOnly] public NativeReference<ThemeMatrix> FrameTheme;

        [NativeDisableContainerSafetyRestriction]
        public NativeReference<PostProcessingFrameState> OutputFramePostProcessing;

        public void Execute()
        {
            ref var themeMatrix = ref FrameTheme.GetUnsafeReadOnlyRef();
            var frame = Data.Frame;
            var time = Data.Time;
            var src = RandomSource.Global(Seed);

            OutputFramePostProcessing.Value = new PostProcessingFrameState
            {
                Active = PostProcessing.Active,
                Bloom = PostProcessingMath.GetBloom(frame, time, ref PostProcessing.Blooms,
                    src, ref themeMatrix, default),
                ChromaticAberration = PostProcessingMath.GetChromaticAberration(frame, time,
                    ref PostProcessing.Chromatics, default),
                Vignette = PostProcessingMath.GetVignette(frame, time, ref PostProcessing.Vignettes,
                    src, ref themeMatrix, default),
                LensDistortion = PostProcessingMath.GetLensDistortion(frame, time, ref PostProcessing.Lenses,
                    src, default),
                FilmGrain = PostProcessingMath.GetFilmGrain(frame, time, ref PostProcessing.Grains, default),
                MotionBlur = PostProcessingMath.GetMotionBlur(frame, time, ref PostProcessing.MotionBlurs, default),
                ColorCurves = PostProcessingMath.GetColorCurves(frame, time, ref PostProcessing.ColorCurveses, default),
                LiftGammaGain = PostProcessingMath.GetLiftGammaGain(frame, time, ref PostProcessing.LiftGammaGains,
                    src, ref themeMatrix, default),
                ShadowsMidtonesHighlights = PostProcessingMath.GetShadowsMidtonesHighlights(frame, time,
                    ref PostProcessing.ShadowsMidtonesHighlightses, src, ref themeMatrix, default),
                WhiteBalance = PostProcessingMath.GetWhiteBalance(frame, time, ref PostProcessing.WhiteBalances, default),
                AnalogGlitch = PostProcessingMath.GetAnalogGlitch(frame, time, ref PostProcessing.AnalogGlitches, default),
                DigitalGlitch = PostProcessingMath.GetDigitalGlitch(frame, time, ref PostProcessing.DigitalGlitches, default),
            };
        }
    }
}
