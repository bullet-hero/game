using System;
using BH.GamePlayer.Models.PostProcessing;
using BH.SDK.Models.Enums;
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
    public class PostProcessingProvider : IDisposable
    {
        private static readonly Vector4 NeutralColorWeight = new(1f, 1f, 1f, 0f);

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

        private TextureCurve _hueVsHueCurve;
        private TextureCurve _satVsSatCurve;
        private float _hueVsHue = float.NaN;
        private float _satVsSat = float.NaN;

        private bool _requireCameraPass;

        // Weight alone only silences the EFFECTS, not the RENDERING: URP schedules its color-grading
        // LUT pass and the UberPost full-screen pass purely off UniversalCameraData.postProcessEnabled,
        // and every custom ScriptableRendererFeature gated on the same flag (the two URPGlitch ones)
        // does the same. A weight-0 volume therefore still cost several full-screen passes per frame -
        // measured on an Adreno 618 as visible AnalogGlitchRenderPass/DigitalGlitchRenderPass entries
        // in the Frame Debugger while sitting in the main menu with no level loaded. Mirroring the
        // switch onto the camera removes that work at the source instead of neutralising it per effect.
        // The visual result is identical ONLY because a weight-0 stack resolves to URP's defaults;
        // the flag also owns FXAA/SMAA, dithering and Stop NaN, so if any of those is ever turned on
        // for the camera, this mirroring is what would silently disable them while the level's own
        // post-processing is off.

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

        // The other half of the note above, now that the camera's own anti-aliasing is a real
        // setting: FXAA is scheduled by renderPostProcessing exactly like UberPost is, so mirroring
        // the stack's switch onto the camera would take the player's anti-aliasing away with it -
        // on the levels that author post-processing off, and on the devices whose owners turned it
        // off, which is precisely where FXAA is the method they picked. This keeps the pass alive
        // without touching the volume's weight, so no EFFECT renders either way.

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
            _hueVsHueCurve?.Dispose();
            _satVsSatCurve?.Dispose();
        }

        public void Apply(ref LevelFrameState state)
        {
            var data = state.FramePostProcessing.Value;

            Enabled = !ForceDisabled && data.Active;

            ApplyBloom(data.Bloom);
            ApplyChromaticAberration(data.ChromaticAberration);
            ApplyVignette(data.Vignette);
            ApplyLensDistortion(data.LensDistortion);
            ApplyFilmGrain(data.FilmGrain);
            ApplyMotionBlur(data.MotionBlur);
            ApplyColorCurves(data.ColorCurves);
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
        private void ApplyColorCurves(ColorCurvesFrameData data)
        {
            _colorCurves.active = data.Active;
            if (!Mathf.Approximately(_hueVsHue, data.HueVsHue))
            {
                _hueVsHue = data.HueVsHue;
                _hueVsHueCurve?.Dispose();
                _hueVsHueCurve = CreateShiftCurve((data.HueVsHue - 0.5f) * 180f, -180f, 180f);
                _colorCurves.hueVsHue.value = _hueVsHueCurve;
            }
            if (!Mathf.Approximately(_satVsSat, data.SatVsSat))
            {
                _satVsSat = data.SatVsSat;
                _satVsSatCurve?.Dispose();
                _satVsSatCurve = CreateShiftCurve((data.SatVsSat - 0.5f) * 200f, -100f, 100f);
                _colorCurves.satVsSat.value = _satVsSatCurve;
            }
        }
        private void ApplyLiftGammaGain(LiftGammaGainFrameData data)
        {
            _liftGammaGain.active = data.Active;
            _liftGammaGain.lift.value = data.Lift ? data.LiftColor.ToVector4() : NeutralColorWeight;
            _liftGammaGain.gamma.value = data.Gamma ? data.GammaColor.ToVector4() : NeutralColorWeight;
            _liftGammaGain.gain.value = data.Gain ? data.GainColor.ToVector4() : NeutralColorWeight;
        }
        private void ApplyShadowsMidtonesHighlights(ShadowsMidtonesHighlightsFrameData data)
        {
            _shadowsMidtonesHighlights.active = data.Active;
            _shadowsMidtonesHighlights.shadows.value = data.Shadows ? data.ShadowsColor.ToVector4() : NeutralColorWeight;
            _shadowsMidtonesHighlights.midtones.value = data.Midtones ? data.MidtonesColor.ToVector4() : NeutralColorWeight;
            _shadowsMidtonesHighlights.highlights.value = data.Highlights ? data.HighlightsColor.ToVector4() : NeutralColorWeight;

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

        private static TextureCurve CreateShiftCurve(float shift, float minBound, float maxBound)
        {
            var keys = new[] { new Keyframe(0f, shift), new Keyframe(1f, shift) };
            return new TextureCurve(keys, shift, false, new Vector2(minBound, maxBound));
        }
    }
}
