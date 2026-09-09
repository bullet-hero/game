using BH.Core.Extensions;
using BH.Core.Models;
using BH.Core.Models.KeyStates.PostProcessing;
using BH.GamePlayer.Models.PostProcessing;
using BH.Shared;
using BH.Shared.Collections;

namespace BH.GamePlayer.Utils
{
    /// <summary> Find-two-bound-keyframes-and-lerp algorithms for every PostProcessing effect - the
    /// GamePlayer-side counterpart of FrameMath, specialized for PostProcessingGroup's NativeSortedList
    /// timelines. Concrete per-keyframe resolution (tag dispatch through I*State) lives in
    /// Core.Extensions.PostProcessingStateValuesExtensions; the lerp between the two resolved keyframes
    /// lives on each *FrameData struct itself (see Models/PostProcessing/PostProcessingFrameData.cs) -
    /// this class only finds the bounds and calls into both. </summary>
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
    public static class PostProcessingMath
    {
        public static BloomFrameData GetBloom(int frame, float time, ref NativeSortedList<int, BloomKeyState> states,
            in RandomSource src, ref ThemeMatrix themeMatrix, BloomFrameData fallbackValue)
        {
            if (states.Length == 0) return fallbackValue;
            LevelPlayerMath.FindBoundIndexesSorted(ref states, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex)
            {
                var instance = states.GetValueAtIndex(lowestIndex);
                instance.GetBloom(src, instance.frame, ref themeMatrix, out var color, out var intensity, out var scatter);
                return new BloomFrameData { Color = color, Intensity = intensity, Scatter = scatter, Active = instance.active };
            }

            var startInstance = states.GetValueAtIndex(lowestIndex);
            var endInstance = states.GetValueAtIndex(highestIndex);

            startInstance.GetBloom(src, startInstance.frame, ref themeMatrix, out var startColor, out var startIntensity, out var startScatter);
            endInstance.GetBloom(src, endInstance.frame, ref themeMatrix, out var endColor, out var endIntensity, out var endScatter);

            var startData = new BloomFrameData { Color = startColor, Intensity = startIntensity, Scatter = startScatter, Active = startInstance.active };
            var endData = new BloomFrameData { Color = endColor, Intensity = endIntensity, Scatter = endScatter, Active = startInstance.active };

            var t = FrameMath.GetLerpT(time, startInstance.time, endInstance.time, endInstance.ease);
            return BloomFrameData.Lerp(startData, endData, t);
        }

        public static ChromaticAberrationFrameData GetChromaticAberration(int frame, float time,
            ref NativeSortedList<int, ChromaticAberrationKeyState> states, ChromaticAberrationFrameData fallbackValue)
        {
            if (states.Length == 0) return fallbackValue;
            LevelPlayerMath.FindBoundIndexesSorted(ref states, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex)
            {
                var instance = states.GetValueAtIndex(lowestIndex);
                instance.GetChromaticAberration(out var intensity);
                return new ChromaticAberrationFrameData { Intensity = intensity, Active = instance.active };
            }

            var startInstance = states.GetValueAtIndex(lowestIndex);
            var endInstance = states.GetValueAtIndex(highestIndex);

            startInstance.GetChromaticAberration(out var startIntensity);
            endInstance.GetChromaticAberration(out var endIntensity);

            var startData = new ChromaticAberrationFrameData { Intensity = startIntensity, Active = startInstance.active };
            var endData = new ChromaticAberrationFrameData { Intensity = endIntensity, Active = startInstance.active };

            var t = FrameMath.GetLerpT(time, startInstance.time, endInstance.time, endInstance.ease);
            return ChromaticAberrationFrameData.Lerp(startData, endData, t);
        }

        public static VignetteFrameData GetVignette(int frame, float time, ref NativeSortedList<int, VignetteKeyState> states,
            in RandomSource src, ref ThemeMatrix themeMatrix, VignetteFrameData fallbackValue)
        {
            if (states.Length == 0) return fallbackValue;
            LevelPlayerMath.FindBoundIndexesSorted(ref states, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex)
            {
                var instance = states.GetValueAtIndex(lowestIndex);
                instance.GetVignette(src, instance.frame, ref themeMatrix,
                    out var color, out var center, out var intensity, out var smoothness, out var rounded);
                return new VignetteFrameData { Color = color, Center = center, Intensity = intensity, Smoothness = smoothness, Rounded = rounded, Active = instance.active };
            }

            var startInstance = states.GetValueAtIndex(lowestIndex);
            var endInstance = states.GetValueAtIndex(highestIndex);

            startInstance.GetVignette(src, startInstance.frame, ref themeMatrix,
                out var startColor, out var startCenter, out var startIntensity, out var startSmoothness, out var startRounded);
            endInstance.GetVignette(src, endInstance.frame, ref themeMatrix,
                out var endColor, out var endCenter, out var endIntensity, out var endSmoothness, out var endRounded);

            var startData = new VignetteFrameData { Color = startColor, Center = startCenter, Intensity = startIntensity, Smoothness = startSmoothness, Rounded = startRounded, Active = startInstance.active };
            var endData = new VignetteFrameData { Color = endColor, Center = endCenter, Intensity = endIntensity, Smoothness = endSmoothness, Rounded = endRounded, Active = startInstance.active };

            var t = FrameMath.GetLerpT(time, startInstance.time, endInstance.time, endInstance.ease);
            return VignetteFrameData.Lerp(startData, endData, t);
        }

        public static LensDistortionFrameData GetLensDistortion(int frame, float time, ref NativeSortedList<int, LensDistortionKeyState> states,
            in RandomSource src, LensDistortionFrameData fallbackValue)
        {
            if (states.Length == 0) return fallbackValue;
            LevelPlayerMath.FindBoundIndexesSorted(ref states, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex)
            {
                var instance = states.GetValueAtIndex(lowestIndex);
                instance.GetLensDistortion(src, instance.frame, out var multiplier, out var center, out var intensity, out var scale);
                return new LensDistortionFrameData { Multiplier = multiplier, Center = center, Intensity = intensity, Scale = scale, Active = instance.active };
            }

            var startInstance = states.GetValueAtIndex(lowestIndex);
            var endInstance = states.GetValueAtIndex(highestIndex);

            startInstance.GetLensDistortion(src, startInstance.frame, out var startMultiplier, out var startCenter, out var startIntensity, out var startScale);
            endInstance.GetLensDistortion(src, endInstance.frame, out var endMultiplier, out var endCenter, out var endIntensity, out var endScale);

            var startData = new LensDistortionFrameData { Multiplier = startMultiplier, Center = startCenter, Intensity = startIntensity, Scale = startScale, Active = startInstance.active };
            var endData = new LensDistortionFrameData { Multiplier = endMultiplier, Center = endCenter, Intensity = endIntensity, Scale = endScale, Active = startInstance.active };

            var t = FrameMath.GetLerpT(time, startInstance.time, endInstance.time, endInstance.ease);
            return LensDistortionFrameData.Lerp(startData, endData, t);
        }

        public static FilmGrainFrameData GetFilmGrain(int frame, float time, ref NativeSortedList<int, FilmGrainKeyState> states,
            FilmGrainFrameData fallbackValue)
        {
            if (states.Length == 0) return fallbackValue;
            LevelPlayerMath.FindBoundIndexesSorted(ref states, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex)
            {
                var instance = states.GetValueAtIndex(lowestIndex);
                instance.GetFilmGrain(out var type, out var intensity);
                return new FilmGrainFrameData { Type = type, Intensity = intensity, Active = instance.active };
            }

            var startInstance = states.GetValueAtIndex(lowestIndex);
            var endInstance = states.GetValueAtIndex(highestIndex);

            startInstance.GetFilmGrain(out var startType, out var startIntensity);
            endInstance.GetFilmGrain(out _, out var endIntensity);

            var startData = new FilmGrainFrameData { Type = startType, Intensity = startIntensity, Active = startInstance.active };
            var endData = new FilmGrainFrameData { Type = startType, Intensity = endIntensity, Active = startInstance.active };

            var t = FrameMath.GetLerpT(time, startInstance.time, endInstance.time, endInstance.ease);
            return FilmGrainFrameData.Lerp(startData, endData, t);
        }

        public static MotionBlurFrameData GetMotionBlur(int frame, float time, ref NativeSortedList<int, MotionBlurKeyState> states,
            MotionBlurFrameData fallbackValue)
        {
            if (states.Length == 0) return fallbackValue;
            LevelPlayerMath.FindBoundIndexesSorted(ref states, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex)
            {
                var instance = states.GetValueAtIndex(lowestIndex);
                instance.GetMotionBlur(out var intensity);
                return new MotionBlurFrameData { Intensity = intensity, Active = instance.active };
            }

            var startInstance = states.GetValueAtIndex(lowestIndex);
            var endInstance = states.GetValueAtIndex(highestIndex);

            startInstance.GetMotionBlur(out var startIntensity);
            endInstance.GetMotionBlur(out var endIntensity);

            var startData = new MotionBlurFrameData { Intensity = startIntensity, Active = startInstance.active };
            var endData = new MotionBlurFrameData { Intensity = endIntensity, Active = startInstance.active };

            var t = FrameMath.GetLerpT(time, startInstance.time, endInstance.time, endInstance.ease);
            return MotionBlurFrameData.Lerp(startData, endData, t);
        }

        public static ColorCurvesFrameData GetColorCurves(int frame, float time, ref NativeSortedList<int, ColorCurvesKeyState> states,
            ColorCurvesFrameData fallbackValue)
        {
            if (states.Length == 0) return fallbackValue;
            LevelPlayerMath.FindBoundIndexesSorted(ref states, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex)
            {
                var instance = states.GetValueAtIndex(lowestIndex);
                return new ColorCurvesFrameData
                {
                    StartFrame = instance.frame, EndFrame = instance.frame, Active = instance.active,
                };
            }

            var startInstance = states.GetValueAtIndex(lowestIndex);
            var endInstance = states.GetValueAtIndex(highestIndex);

            // Active follows the START key, exactly as every other effect here does - a key switching
            // the effect off does so from its own frame on, not gradually on the way to it.
            return new ColorCurvesFrameData
            {
                StartFrame = startInstance.frame,
                EndFrame = endInstance.frame,
                T = FrameMath.GetLerpT(time, startInstance.time, endInstance.time, endInstance.ease),
                Active = startInstance.active,
            };
        }

        public static LiftGammaGainFrameData GetLiftGammaGain(int frame, float time, ref NativeSortedList<int, LiftGammaGainKeyState> states,
            in RandomSource src, ref ThemeMatrix themeMatrix, LiftGammaGainFrameData fallbackValue)
        {
            if (states.Length == 0) return fallbackValue;
            LevelPlayerMath.FindBoundIndexesSorted(ref states, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex)
            {
                var instance = states.GetValueAtIndex(lowestIndex);
                instance.GetLiftGammaGain(src, instance.frame, ref themeMatrix,
                    out var lift, out var liftColor, out var gamma, out var gammaColor, out var gain, out var gainColor);
                return new LiftGammaGainFrameData
                {
                    Lift = lift, LiftColor = liftColor, Gamma = gamma, GammaColor = gammaColor, Gain = gain, GainColor = gainColor,
                    Active = instance.active,
                };
            }

            var startInstance = states.GetValueAtIndex(lowestIndex);
            var endInstance = states.GetValueAtIndex(highestIndex);

            startInstance.GetLiftGammaGain(src, startInstance.frame, ref themeMatrix,
                out var startLift, out var startLiftColor, out var startGamma, out var startGammaColor, out var startGain, out var startGainColor);
            endInstance.GetLiftGammaGain(src, endInstance.frame, ref themeMatrix,
                out _, out var endLiftColor, out _, out var endGammaColor, out _, out var endGainColor);

            var startData = new LiftGammaGainFrameData
            {
                Lift = startLift, LiftColor = startLiftColor, Gamma = startGamma, GammaColor = startGammaColor, Gain = startGain, GainColor = startGainColor,
                Active = startInstance.active,
            };
            var endData = new LiftGammaGainFrameData
            {
                Lift = startLift, LiftColor = endLiftColor, Gamma = startGamma, GammaColor = endGammaColor, Gain = startGain, GainColor = endGainColor,
                Active = startInstance.active,
            };

            var t = FrameMath.GetLerpT(time, startInstance.time, endInstance.time, endInstance.ease);
            return LiftGammaGainFrameData.Lerp(startData, endData, t);
        }

        public static ShadowsMidtonesHighlightsFrameData GetShadowsMidtonesHighlights(int frame, float time,
            ref NativeSortedList<int, ShadowsMidtonesHighlightsKeyState> states,
            in RandomSource src, ref ThemeMatrix themeMatrix, ShadowsMidtonesHighlightsFrameData fallbackValue)
        {
            if (states.Length == 0) return fallbackValue;
            LevelPlayerMath.FindBoundIndexesSorted(ref states, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex)
            {
                var instance = states.GetValueAtIndex(lowestIndex);
                instance.GetShadowsMidtonesHighlights(src, instance.frame, ref themeMatrix,
                    out var shadows, out var shadowsColor, out var midtones, out var midtonesColor,
                    out var highlights, out var highlightsColor, out var shadowLimits, out var highlightLimits);
                return new ShadowsMidtonesHighlightsFrameData
                {
                    Shadows = shadows, ShadowsColor = shadowsColor, Midtones = midtones, MidtonesColor = midtonesColor,
                    Highlights = highlights, HighlightsColor = highlightsColor, ShadowLimits = shadowLimits, HighlightLimits = highlightLimits,
                    Active = instance.active,
                };
            }

            var startInstance = states.GetValueAtIndex(lowestIndex);
            var endInstance = states.GetValueAtIndex(highestIndex);

            startInstance.GetShadowsMidtonesHighlights(src, startInstance.frame, ref themeMatrix,
                out var startShadows, out var startShadowsColor, out var startMidtones, out var startMidtonesColor,
                out var startHighlights, out var startHighlightsColor, out var startShadowLimits, out var startHighlightLimits);
            endInstance.GetShadowsMidtonesHighlights(src, endInstance.frame, ref themeMatrix,
                out _, out var endShadowsColor, out _, out var endMidtonesColor,
                out _, out var endHighlightsColor, out var endShadowLimits, out var endHighlightLimits);

            var startData = new ShadowsMidtonesHighlightsFrameData
            {
                Shadows = startShadows, ShadowsColor = startShadowsColor, Midtones = startMidtones, MidtonesColor = startMidtonesColor,
                Highlights = startHighlights, HighlightsColor = startHighlightsColor, ShadowLimits = startShadowLimits, HighlightLimits = startHighlightLimits,
                Active = startInstance.active,
            };
            var endData = new ShadowsMidtonesHighlightsFrameData
            {
                Shadows = startShadows, ShadowsColor = endShadowsColor, Midtones = startMidtones, MidtonesColor = endMidtonesColor,
                Highlights = startHighlights, HighlightsColor = endHighlightsColor, ShadowLimits = endShadowLimits, HighlightLimits = endHighlightLimits,
                Active = startInstance.active,
            };

            var t = FrameMath.GetLerpT(time, startInstance.time, endInstance.time, endInstance.ease);
            return ShadowsMidtonesHighlightsFrameData.Lerp(startData, endData, t);
        }

        public static WhiteBalanceFrameData GetWhiteBalance(int frame, float time, ref NativeSortedList<int, WhiteBalanceKeyState> states,
            WhiteBalanceFrameData fallbackValue)
        {
            if (states.Length == 0) return fallbackValue;
            LevelPlayerMath.FindBoundIndexesSorted(ref states, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex)
            {
                var instance = states.GetValueAtIndex(lowestIndex);
                instance.GetWhiteBalance(out var temperature, out var tint);
                return new WhiteBalanceFrameData { Temperature = temperature, Tint = tint, Active = instance.active };
            }

            var startInstance = states.GetValueAtIndex(lowestIndex);
            var endInstance = states.GetValueAtIndex(highestIndex);

            startInstance.GetWhiteBalance(out var startTemperature, out var startTint);
            endInstance.GetWhiteBalance(out var endTemperature, out var endTint);

            var startData = new WhiteBalanceFrameData { Temperature = startTemperature, Tint = startTint, Active = startInstance.active };
            var endData = new WhiteBalanceFrameData { Temperature = endTemperature, Tint = endTint, Active = startInstance.active };

            var t = FrameMath.GetLerpT(time, startInstance.time, endInstance.time, endInstance.ease);
            return WhiteBalanceFrameData.Lerp(startData, endData, t);
        }

        public static AnalogGlitchFrameData GetAnalogGlitch(int frame, float time, ref NativeSortedList<int, AnalogGlitchKeyState> states,
            AnalogGlitchFrameData fallbackValue)
        {
            if (states.Length == 0) return fallbackValue;
            LevelPlayerMath.FindBoundIndexesSorted(ref states, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex)
            {
                var instance = states.GetValueAtIndex(lowestIndex);
                instance.GetAnalogGlitch(out var scanLineJitter, out var verticalJump, out var horizontalShake, out var colorDrift);
                return new AnalogGlitchFrameData { ScanLineJitter = scanLineJitter, VerticalJump = verticalJump, HorizontalShake = horizontalShake, ColorDrift = colorDrift, Active = instance.active };
            }

            var startInstance = states.GetValueAtIndex(lowestIndex);
            var endInstance = states.GetValueAtIndex(highestIndex);

            startInstance.GetAnalogGlitch(out var startJitter, out var startJump, out var startShake, out var startDrift);
            endInstance.GetAnalogGlitch(out var endJitter, out var endJump, out var endShake, out var endDrift);

            var startData = new AnalogGlitchFrameData { ScanLineJitter = startJitter, VerticalJump = startJump, HorizontalShake = startShake, ColorDrift = startDrift, Active = startInstance.active };
            var endData = new AnalogGlitchFrameData { ScanLineJitter = endJitter, VerticalJump = endJump, HorizontalShake = endShake, ColorDrift = endDrift, Active = startInstance.active };

            var t = FrameMath.GetLerpT(time, startInstance.time, endInstance.time, endInstance.ease);
            return AnalogGlitchFrameData.Lerp(startData, endData, t);
        }

        public static DigitalGlitchFrameData GetDigitalGlitch(int frame, float time, ref NativeSortedList<int, DigitalGlitchKeyState> states,
            DigitalGlitchFrameData fallbackValue)
        {
            if (states.Length == 0) return fallbackValue;
            LevelPlayerMath.FindBoundIndexesSorted(ref states, frame, out var lowestIndex, out var highestIndex);

            if (lowestIndex == highestIndex)
            {
                var instance = states.GetValueAtIndex(lowestIndex);
                instance.GetDigitalGlitch(out var intensity);
                return new DigitalGlitchFrameData { Intensity = intensity, Active = instance.active };
            }

            var startInstance = states.GetValueAtIndex(lowestIndex);
            var endInstance = states.GetValueAtIndex(highestIndex);

            startInstance.GetDigitalGlitch(out var startIntensity);
            endInstance.GetDigitalGlitch(out var endIntensity);

            var startData = new DigitalGlitchFrameData { Intensity = startIntensity, Active = startInstance.active };
            var endData = new DigitalGlitchFrameData { Intensity = endIntensity, Active = startInstance.active };

            var t = FrameMath.GetLerpT(time, startInstance.time, endInstance.time, endInstance.ease);
            return DigitalGlitchFrameData.Lerp(startData, endData, t);
        }
    }
}
