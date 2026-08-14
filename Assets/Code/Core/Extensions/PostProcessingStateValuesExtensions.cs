using BH.Core.Models;
using BH.Core.Models.Interfaces.PostProcessing;
using BH.Core.Utils;
using BH.SDK.Models.Enums;
using Unity.Mathematics;

namespace BH.Core.Extensions
{
    /// <summary> Concrete per-frame resolve of every PostProcessing *State/*KeyState (both implement
    /// the matching I*State), dispatched generically through the interface - mirrors StateValuesExtensions'
    /// GetColor4/GetFloat2 dispatch, one method per PostProcessing effect. Tagged sub-fields (Color4State/
    /// Vector2State) are resolved via the already-existing GetColor4/GetFloat2; plain fields are copied as-is. </summary>
    public static class PostProcessingStateValuesExtensions
    {
        public static void GetBloom<T>(this T state, in RandomSource src, int frame, ref ThemeMatrix themeMatrix,
            out float4 color, out float intensity, out float scatter)
            where T : unmanaged, IBloomState
        {
            color = state.GetColor().GetColor4(src.Key(RandomTracks.PostProcessing_BloomColor, frame), ref themeMatrix);
            intensity = state.GetIntensity();
            scatter = state.GetScatter();
        }

        public static void GetChromaticAberration<T>(this T state, out float intensity)
            where T : unmanaged, IChromaticAberrationState
        {
            intensity = state.GetIntensity();
        }

        public static void GetVignette<T>(this T state, in RandomSource src, int frame, ref ThemeMatrix themeMatrix,
            out float4 color, out float2 center, out float intensity, out float smoothness, out bool rounded)
            where T : unmanaged, IVignetteState
        {
            color = state.GetColor().GetColor4(src.Key(RandomTracks.PostProcessing_VignetteColor, frame), ref themeMatrix);
            center = state.GetCenter().GetFloat2(src.Key(RandomTracks.PostProcessing_VignetteCenter, frame));
            intensity = state.GetIntensity();
            smoothness = state.GetSmoothness();
            rounded = state.GetRounded();
        }

        public static void GetLensDistortion<T>(this T state, in RandomSource src, int frame,
            out float2 multiplier, out float2 center, out float intensity, out float scale)
            where T : unmanaged, ILensDistortionState
        {
            multiplier = state.GetMultiplier().GetFloat2(src.Key(RandomTracks.PostProcessing_LensDistortionMultiplier, frame));
            center = state.GetCenter().GetFloat2(src.Key(RandomTracks.PostProcessing_LensDistortionCenter, frame));
            intensity = state.GetIntensity();
            scale = state.GetScale();
        }

        public static void GetFilmGrain<T>(this T state, out FilmGrainType type, out float intensity)
            where T : unmanaged, IFilmGrainState
        {
            type = state.GetGrainType();
            intensity = state.GetIntensity();
        }

        public static void GetMotionBlur<T>(this T state, out float intensity)
            where T : unmanaged, IMotionBlurState
        {
            intensity = state.GetIntensity();
        }

        public static void GetColorCurves<T>(this T state, out float hueVsHue, out float satVsSat)
            where T : unmanaged, IColorCurvesState
        {
            hueVsHue = state.GetHueVsHue();
            satVsSat = state.GetSatVsSat();
        }

        public static void GetLiftGammaGain<T>(this T state, in RandomSource src, int frame, ref ThemeMatrix themeMatrix,
            out bool lift, out float4 liftColor, out bool gamma, out float4 gammaColor, out bool gain, out float4 gainColor)
            where T : unmanaged, ILiftGammaGainState
        {
            lift = state.GetLift();
            liftColor = state.GetLiftColor().GetColor4(src.Key(RandomTracks.PostProcessing_LiftColor, frame), ref themeMatrix);
            gamma = state.GetGamma();
            gammaColor = state.GetGammaColor().GetColor4(src.Key(RandomTracks.PostProcessing_GammaColor, frame), ref themeMatrix);
            gain = state.GetGain();
            gainColor = state.GetGainColor().GetColor4(src.Key(RandomTracks.PostProcessing_GainColor, frame), ref themeMatrix);
        }

        public static void GetShadowsMidtonesHighlights<T>(this T state, in RandomSource src, int frame, ref ThemeMatrix themeMatrix,
            out bool shadows, out float4 shadowsColor, out bool midtones, out float4 midtonesColor,
            out bool highlights, out float4 highlightsColor, out float2 shadowLimits, out float2 highlightLimits)
            where T : unmanaged, IShadowsMidtonesHighlightsState
        {
            shadows = state.GetShadows();
            shadowsColor = state.GetShadowsColor().GetColor4(src.Key(RandomTracks.PostProcessing_ShadowsColor, frame), ref themeMatrix);
            midtones = state.GetMidtones();
            midtonesColor = state.GetMidtonesColor().GetColor4(src.Key(RandomTracks.PostProcessing_MidtonesColor, frame), ref themeMatrix);
            highlights = state.GetHighlights();
            highlightsColor = state.GetHighlightsColor().GetColor4(src.Key(RandomTracks.PostProcessing_HighlightsColor, frame), ref themeMatrix);
            shadowLimits = state.GetShadowLimits().GetFloat2(src.Key(RandomTracks.PostProcessing_ShadowLimits, frame));
            highlightLimits = state.GetHighlightLimits().GetFloat2(src.Key(RandomTracks.PostProcessing_HighlightLimits, frame));
        }

        public static void GetWhiteBalance<T>(this T state, out float temperature, out float tint)
            where T : unmanaged, IWhiteBalanceState
        {
            temperature = state.GetTemperature();
            tint = state.GetTint();
        }

        public static void GetAnalogGlitch<T>(this T state,
            out float scanLineJitter, out float verticalJump, out float horizontalShake, out float colorDrift)
            where T : unmanaged, IAnalogGlitchState
        {
            scanLineJitter = state.GetScanLineJitter();
            verticalJump = state.GetVerticalJump();
            horizontalShake = state.GetHorizontalShake();
            colorDrift = state.GetColorDrift();
        }

        public static void GetDigitalGlitch<T>(this T state, out float intensity)
            where T : unmanaged, IDigitalGlitchState
        {
            intensity = state.GetIntensity();
        }
    }
}
