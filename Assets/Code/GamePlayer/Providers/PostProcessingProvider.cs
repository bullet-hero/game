using System;
using BH.Core.Models;
using BH.Core.Models.Groups;
using BH.GamePlayer.Models.PostProcessing;
using BH.SDK.Models.Enums;
using BH.SDK.Rules;
using BH.Shared.Extensions;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using URPGlitch;

namespace BH.GamePlayer.Providers
{
    /// <summary> Main-thread bridge from the resolved LevelFrameState.FramePostProcessing into the actual
    /// scene Volume - mirrors EffectsProvider/AudioProvider's role (turn per-frame data into real Unity
    /// objects), just for UnityEngine.Rendering.Volume instead of VisualEffect/AudioSource. Every managed
    /// VolumeComponent parameter is force-overridden once at construction; only .value is written per frame. </summary>
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
#endif
    public class PostProcessingProvider : IDisposable
    {
        // URP's own NEUTRAL for lift/gamma/gain and shadows/midtones/highlights: white with a fourth
        // component of ZERO, a signed offset URP adds to every channel (not an alpha). The weight is written
        // HERE on both branches, not carried through the level as a colour's alpha.
        private static readonly Vector4 NeutralColorWeight = new(1f, 1f, 1f, 0f);

        /// <summary> TextureCurve bakes a curve into a 128x1 texture, so this is one key per baked
        /// texel plus the endpoint - see WriteColorCurve for why that number and not a smaller one. </summary>
        private const int ColorCurveResolution = 128;

        /// <summary> How many distinct blends one pair of ColorCurves keyframes can produce, however
        /// many frames the transition spans. </summary>
        private const int ColorCurveBlendSteps = 64;

        private static readonly Vector2 ColorCurveBounds = new(PostProcessingRules.ColorCurves.CurveMin,
            PostProcessingRules.ColorCurves.CurveMax);

        private readonly Volume _volume;
        private readonly UniversalAdditionalCameraData _cameraData;

        private readonly Bloom _bloom;
        private readonly ChromaticAberration _chromaticAberration;
        private readonly Vignette _vignette;
        private readonly LensDistortion _lensDistortion;
        private readonly FilmGrain _filmGrain;
        private readonly MotionBlur _motionBlur;
        private readonly ColorCurves _colorCurves;
        private readonly LiftGammaGain _liftGammaGain;
        private readonly ShadowsMidtonesHighlights _shadowsMidtonesHighlights;
        private readonly WhiteBalance _whiteBalance;
        private readonly AnalogGlitchVolume _analogGlitch;
        private readonly DigitalGlitchVolume _digitalGlitch;

        private readonly TextureCurve[] _colorCurveTextures = new TextureCurve[ColorCurveChannels.Count];
        private readonly Keyframe[] _colorCurveKeys = new Keyframe[ColorCurveResolution + 1];
        private int _colorCurvesStartFrame = int.MinValue;
        private int _colorCurvesEndFrame = int.MinValue;
        private int _colorCurvesStep = -1;

        private bool _requireCameraPass;

        // Weight alone silences the effects, not the RENDERING: URP schedules its LUT, UberPost and the
        // URPGlitch passes off UniversalCameraData.postProcessEnabled, so mirroring it removes them at the
        // source. The flag also owns FXAA/SMAA, dithering and Stop NaN.

        /// <summary> Global on/off switch for the whole post-processing stack (e.g. a graphics setting) -
        /// drives Volume.weight directly rather than disabling the GameObject, so it stays cheap to flip
        /// every frame and doesn't fight with ScopeManager/scene lifetime, and mirrors the same state
        /// onto the camera so URP skips the post-processing passes entirely while it is off. </summary>
        public bool Enabled
        {
            get => _volume.weight > 0f;
            set
            {
                _volume.weight = value ? 1f : 0f;
                ApplyCameraPass(value);
            }
        }

        // The other half: FXAA is scheduled by the same flag, so mirroring would take the player's
        // anti-aliasing away. This keeps the pass alive without touching the volume weight, so no EFFECT
        // renders either way.

        /// <summary> Keeps URP's post-processing pass scheduled on the camera even while the stack
        /// itself is off, for whoever else needs that pass - today the FXAA path in
        /// Services.Root's AntiAliasingApplier. </summary>
        public bool RequireCameraPass
        {
            get => _requireCameraPass;
            set
            {
                if (_requireCameraPass == value) return;
                _requireCameraPass = value;
                ApplyCameraPass(Enabled);
            }
        }

        private void ApplyCameraPass(bool stackEnabled)
        {
            if (_cameraData == null) return;

            var enabled = stackEnabled || _requireCameraPass;
            if (_cameraData.renderPostProcessing != enabled)
                _cameraData.renderPostProcessing = enabled;
        }

        /// <summary> Forces the whole stack off regardless of the level's own FramePostProcessing.Active
        /// keyframe - mirrors AudioProvider.Muted (LevelPlayer.AudioMuted's backing field). Apply()
        /// re-evaluates Enabled every frame from level data, so this override must be re-applied there
        /// too rather than just set once via Enabled. </summary>
        public bool ForceDisabled { get; set; }

        public PostProcessingProvider(Volume volume, Camera camera)
        {
            _volume = volume;
            // Optional on purpose: a scene without the game camera (ad-hoc test scenes) still gets a
            // working provider, it just leaves URP's own post-processing flag as authored.
            _cameraData = camera == null ? null : camera.GetUniversalAdditionalCameraData();
            var profile = volume.profile;

            _bloom = GetOrAdd<Bloom>(profile);
            _chromaticAberration = GetOrAdd<ChromaticAberration>(profile);
            _vignette = GetOrAdd<Vignette>(profile);
            _lensDistortion = GetOrAdd<LensDistortion>(profile);
            _filmGrain = GetOrAdd<FilmGrain>(profile);
            _motionBlur = GetOrAdd<MotionBlur>(profile);
            _colorCurves = GetOrAdd<ColorCurves>(profile);
            _liftGammaGain = GetOrAdd<LiftGammaGain>(profile);
            _shadowsMidtonesHighlights = GetOrAdd<ShadowsMidtonesHighlights>(profile);
            _whiteBalance = GetOrAdd<WhiteBalance>(profile);
            _analogGlitch = GetOrAdd<AnalogGlitchVolume>(profile);
            _digitalGlitch = GetOrAdd<DigitalGlitchVolume>(profile);

            OverrideAll();
        }
        public void Dispose()
        {
            foreach (var curve in _colorCurveTextures) curve?.Dispose();
        }

        public void Apply(ref LevelFrameState state, ColorCurvesGroup colorCurves)
        {
            var data = state.FramePostProcessing.Value;

            Enabled = !ForceDisabled && data.Active;

            ApplyBloom(data.Bloom);
            ApplyChromaticAberration(data.ChromaticAberration);
            ApplyVignette(data.Vignette);
            ApplyLensDistortion(data.LensDistortion);
            ApplyFilmGrain(data.FilmGrain);
            ApplyMotionBlur(data.MotionBlur);
            ApplyColorCurves(data.ColorCurves, colorCurves);
            ApplyLiftGammaGain(data.LiftGammaGain);
            ApplyShadowsMidtonesHighlights(data.ShadowsMidtonesHighlights);
            ApplyWhiteBalance(data.WhiteBalance);
            ApplyAnalogGlitch(data.AnalogGlitch);
            ApplyDigitalGlitch(data.DigitalGlitch);
        }

        // Steps

        private void ApplyBloom(BloomFrameData data)
        {
            _bloom.active = data.Active;
            _bloom.intensity.value = data.Intensity;
            _bloom.scatter.value = data.Scatter;
            _bloom.tint.value = data.Color.ToColor();
        }
        private void ApplyChromaticAberration(ChromaticAberrationFrameData data)
        {
            _chromaticAberration.active = data.Active;
            _chromaticAberration.intensity.value = data.Intensity;
        }
        private void ApplyVignette(VignetteFrameData data)
        {
            _vignette.active = data.Active;
            _vignette.color.value = data.Color.ToColor();
            _vignette.center.value = data.Center.ToVector2();
            _vignette.intensity.value = data.Intensity;
            _vignette.smoothness.value = data.Smoothness;
            _vignette.rounded.value = data.Rounded;
        }
        private void ApplyLensDistortion(LensDistortionFrameData data)
        {
            _lensDistortion.active = data.Active;
            _lensDistortion.intensity.value = data.Intensity;
            _lensDistortion.xMultiplier.value = data.Multiplier.x;
            _lensDistortion.yMultiplier.value = data.Multiplier.y;
            _lensDistortion.center.value = data.Center.ToVector2();
            _lensDistortion.scale.value = data.Scale;
        }
        private void ApplyFilmGrain(FilmGrainFrameData data)
        {
            _filmGrain.active = data.Active;
            _filmGrain.type.value = ToFilmGrainLookup(data.Type);
            _filmGrain.intensity.value = data.Intensity;
        }
        private void ApplyMotionBlur(MotionBlurFrameData data)
        {
            _motionBlur.active = data.Active;
            _motionBlur.intensity.value = data.Intensity;
        }
        private void ApplyColorCurves(ColorCurvesFrameData data, ColorCurvesGroup group)
        {
            _colorCurves.active = data.Active;
            if (!data.Active) return;

            // Quantizing t bounds a long transition: a rebuild is eight texture uploads, at most
            // ColorCurveBlendSteps between two keyframes. A stretch held by one keyframe never rebuilds
            // (frames and step stay put).
            var step = data.EndFrame == data.StartFrame
                ? 0
                : Mathf.Clamp(Mathf.RoundToInt(data.T * ColorCurveBlendSteps), 0, ColorCurveBlendSteps);
            if (data.StartFrame == _colorCurvesStartFrame
                && data.EndFrame == _colorCurvesEndFrame
                && step == _colorCurvesStep) return;

            _colorCurvesStartFrame = data.StartFrame;
            _colorCurvesEndFrame = data.EndFrame;
            _colorCurvesStep = step;

            var start = group.Get(data.StartFrame);
            var end = data.EndFrame == data.StartFrame ? start : group.Get(data.EndFrame);
            var t = (float)step / ColorCurveBlendSteps;

            for (var channel = 0; channel < ColorCurveChannels.Count; channel++)
            {
                var kind = (ColorCurveChannel)channel;
                var from = start != null ? start[channel] : ColorCurvesGroup.Neutral(kind);
                var to = end != null ? end[channel] : ColorCurvesGroup.Neutral(kind);
                WriteColorCurve(channel, from, to, t);
            }

            _colorCurves.master.value = _colorCurveTextures[(int)ColorCurveChannel.Master];
            _colorCurves.red.value = _colorCurveTextures[(int)ColorCurveChannel.Red];
            _colorCurves.green.value = _colorCurveTextures[(int)ColorCurveChannel.Green];
            _colorCurves.blue.value = _colorCurveTextures[(int)ColorCurveChannel.Blue];
            _colorCurves.hueVsHue.value = _colorCurveTextures[(int)ColorCurveChannel.HueVsHue];
            _colorCurves.hueVsSat.value = _colorCurveTextures[(int)ColorCurveChannel.HueVsSat];
            _colorCurves.satVsSat.value = _colorCurveTextures[(int)ColorCurveChannel.SatVsSat];
            _colorCurves.lumVsSat.value = _colorCurveTextures[(int)ColorCurveChannel.LumVsSat];
        }
        // The resolved colour with the weight URP is neutral at. The float4 it arrives in carries a
        // w of 1 (or whatever a theme slot's alpha happens to be) because the resolver builds one
        // for every colour; nothing authored it and nothing may read it as a grading offset.
        private static Vector4 Graded(float4 color) => new(color.x, color.y, color.z, 0f);

        private void ApplyLiftGammaGain(LiftGammaGainFrameData data)
        {
            _liftGammaGain.active = data.Active;
            _liftGammaGain.lift.value = data.Lift ? Graded(data.LiftColor) : NeutralColorWeight;
            _liftGammaGain.gamma.value = data.Gamma ? Graded(data.GammaColor) : NeutralColorWeight;
            _liftGammaGain.gain.value = data.Gain ? Graded(data.GainColor) : NeutralColorWeight;
        }
        private void ApplyShadowsMidtonesHighlights(ShadowsMidtonesHighlightsFrameData data)
        {
            _shadowsMidtonesHighlights.active = data.Active;
            _shadowsMidtonesHighlights.shadows.value = data.Shadows ? Graded(data.ShadowsColor) : NeutralColorWeight;
            _shadowsMidtonesHighlights.midtones.value = data.Midtones ? Graded(data.MidtonesColor) : NeutralColorWeight;
            _shadowsMidtonesHighlights.highlights.value = data.Highlights ? Graded(data.HighlightsColor) : NeutralColorWeight;

            _shadowsMidtonesHighlights.shadowsStart.value = data.ShadowLimits.x;
            _shadowsMidtonesHighlights.shadowsEnd.value = data.ShadowLimits.y;
            _shadowsMidtonesHighlights.highlightsStart.value = data.HighlightLimits.x;
            _shadowsMidtonesHighlights.highlightsEnd.value = data.HighlightLimits.y;
        }
        private void ApplyWhiteBalance(WhiteBalanceFrameData data)
        {
            _whiteBalance.active = data.Active;
            _whiteBalance.temperature.value = data.Temperature;
            _whiteBalance.tint.value = data.Tint;
        }
        private void ApplyAnalogGlitch(AnalogGlitchFrameData data)
        {
            _analogGlitch.active = data.Active;
            _analogGlitch.scanLineJitter.value = data.ScanLineJitter;
            _analogGlitch.verticalJump.value = data.VerticalJump;
            _analogGlitch.horizontalShake.value = data.HorizontalShake;
            _analogGlitch.colorDrift.value = data.ColorDrift;
        }
        private void ApplyDigitalGlitch(DigitalGlitchFrameData data)
        {
            _digitalGlitch.active = data.Active;
            _digitalGlitch.intensity.value = data.Intensity;
        }

        // Utils

        private static T GetOrAdd<T>(VolumeProfile profile) where T : VolumeComponent
        {
            return profile.TryGet(out T component) ? component : profile.Add<T>(true);
        }
        private void OverrideAll()
        {
            _bloom.intensity.overrideState = true;
            _bloom.scatter.overrideState = true;
            _bloom.tint.overrideState = true;

            _chromaticAberration.intensity.overrideState = true;

            _vignette.color.overrideState = true;
            _vignette.center.overrideState = true;
            _vignette.intensity.overrideState = true;
            _vignette.smoothness.overrideState = true;
            _vignette.rounded.overrideState = true;

            _lensDistortion.intensity.overrideState = true;
            _lensDistortion.xMultiplier.overrideState = true;
            _lensDistortion.yMultiplier.overrideState = true;
            _lensDistortion.center.overrideState = true;
            _lensDistortion.scale.overrideState = true;

            _filmGrain.type.overrideState = true;
            _filmGrain.intensity.overrideState = true;

            _motionBlur.intensity.overrideState = true;

            _colorCurves.hueVsHue.overrideState = true;
            _colorCurves.satVsSat.overrideState = true;

            _liftGammaGain.lift.overrideState = true;
            _liftGammaGain.gamma.overrideState = true;
            _liftGammaGain.gain.overrideState = true;

            _shadowsMidtonesHighlights.shadows.overrideState = true;
            _shadowsMidtonesHighlights.midtones.overrideState = true;
            _shadowsMidtonesHighlights.highlights.overrideState = true;
            _shadowsMidtonesHighlights.shadowsStart.overrideState = true;
            _shadowsMidtonesHighlights.shadowsEnd.overrideState = true;
            _shadowsMidtonesHighlights.highlightsStart.overrideState = true;
            _shadowsMidtonesHighlights.highlightsEnd.overrideState = true;

            _whiteBalance.temperature.overrideState = true;
            _whiteBalance.tint.overrideState = true;

            _analogGlitch.scanLineJitter.overrideState = true;
            _analogGlitch.verticalJump.overrideState = true;
            _analogGlitch.horizontalShake.overrideState = true;
            _analogGlitch.colorDrift.overrideState = true;

            _digitalGlitch.intensity.overrideState = true;
        }

        /// <summary> URP's own FilmGrainLookup has no "None" entry - our SDK's FilmGrainType prepends one
        /// (see its doc comment) so every other value is shifted by 1; None just falls back to Thin1,
        /// since a None grain always carries Intensity 0 from PostProcessingMath anyway. </summary>
        private static FilmGrainLookup ToFilmGrainLookup(FilmGrainType type)
        {
            return type == FilmGrainType.None
                ? FilmGrainLookup.Thin1
                : (FilmGrainLookup)((byte)type - 1);
        }

        // RESAMPLING IS EXACT: TextureCurve bakes at i/128, so keys at those times are only sampled AT a key
        // and a single keyframe reaches the LUT bit-for-bit. Curves are built once and mutated in place
        // (MoveKey cannot change a key count). Y is clamped here: the bounds pair is no range.
        private void WriteColorCurve(int channel, AnimationCurve from, AnimationCurve to, float t)
        {
            var blend = !ReferenceEquals(from, to) && t > 0f;
            for (var i = 0; i <= ColorCurveResolution; i++)
            {
                var x = (float)i / ColorCurveResolution;
                var value = from.Evaluate(x);
                if (blend) value = Mathf.Lerp(value, to.Evaluate(x), t);

                _colorCurveKeys[i] = new Keyframe(x,
                    Mathf.Clamp(value, PostProcessingRules.ColorCurves.CurveMin,
                        PostProcessingRules.ColorCurves.CurveMax));
            }

            var curve = _colorCurveTextures[channel];
            if (curve == null)
            {
                _colorCurveTextures[channel] = new TextureCurve(_colorCurveKeys,
                    PostProcessingRules.ColorCurves.CurveNeutral, false, ColorCurveBounds);
                return;
            }

            for (var i = 0; i <= ColorCurveResolution; i++) curve.MoveKey(i, _colorCurveKeys[i]);
        }
    }
}
