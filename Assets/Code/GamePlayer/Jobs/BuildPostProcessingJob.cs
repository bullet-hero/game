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
        [ReadOnly] public FastNoise Noise;
        [ReadOnly] public NativeReference<ThemeMatrix> FrameTheme;

        [NativeDisableContainerSafetyRestriction]
        public NativeReference<PostProcessingFrameState> OutputFramePostProcessing;

        public void Execute()
        {
            ref var themeMatrix = ref FrameTheme.GetUnsafeReadOnlyRef();
            var frame = Data.Frame;
            var time = Data.Time;

            OutputFramePostProcessing.Value = new PostProcessingFrameState
            {
                Active = PostProcessing.Active,
                Bloom = PostProcessingMath.GetBloom(frame, time, ref PostProcessing.Blooms,
                    ref Noise, ref themeMatrix, default),
                ChromaticAberration = PostProcessingMath.GetChromaticAberration(frame, time,
                    ref PostProcessing.Chromatics, default),
                Vignette = PostProcessingMath.GetVignette(frame, time, ref PostProcessing.Vignettes,
                    ref Noise, ref themeMatrix, default),
                LensDistortion = PostProcessingMath.GetLensDistortion(frame, time, ref PostProcessing.Lenses,
                    ref Noise, default),
                FilmGrain = PostProcessingMath.GetFilmGrain(frame, time, ref PostProcessing.Grains, default),
                MotionBlur = PostProcessingMath.GetMotionBlur(frame, time, ref PostProcessing.MotionBlurs, default),
                ColorCurves = PostProcessingMath.GetColorCurves(frame, time, ref PostProcessing.ColorCurveses, default),
                LiftGammaGain = PostProcessingMath.GetLiftGammaGain(frame, time, ref PostProcessing.LiftGammaGains,
                    ref Noise, ref themeMatrix, default),
                ShadowsMidtonesHighlights = PostProcessingMath.GetShadowsMidtonesHighlights(frame, time,
                    ref PostProcessing.ShadowsMidtonesHighlightses, ref Noise, ref themeMatrix, default),
                WhiteBalance = PostProcessingMath.GetWhiteBalance(frame, time, ref PostProcessing.WhiteBalances, default),
                AnalogGlitch = PostProcessingMath.GetAnalogGlitch(frame, time, ref PostProcessing.AnalogGlitches, default),
                DigitalGlitch = PostProcessingMath.GetDigitalGlitch(frame, time, ref PostProcessing.DigitalGlitches, default),
            };
        }
    }
}
