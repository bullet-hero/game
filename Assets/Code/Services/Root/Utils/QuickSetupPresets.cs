using System;
using System.Collections.Generic;
using BH.Core.Models.Controls;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Settings;
using BH.SDK.Models.SettingGroups;
using BH.Services.Root.Services;

namespace BH.Services.Root.Utils
{
    // A preset is a PATCH, never a stored choice: "which is on" is derived by comparison (storing it would be
    // a UserSettings bump). Performance and Comfort own disjoint fields; the platform default is built from
    // the fresh-install seed, never restated. Controls are not asked here.

    /// <summary> One answer to a Quick Setup question: a localized caption and the patch behind it. </summary>
    public sealed class QuickSetupPreset
    {
        public QuickSetupPreset(string id, string captionKey, string noteKey,
            Action<UserSettings> apply, Func<UserSettings, bool> matches, bool isDefault)
        {
            Id = id;
            CaptionKey = captionKey;
            NoteKey = noteKey;
            Apply = apply;
            Matches = matches;
            IsDefault = isDefault;
        }

        /// <summary> Stable name, for tests and logs. </summary>
        public string Id { get; }

        public string CaptionKey { get; }

        /// <summary> One line saying what the preset changes. </summary>
        public string NoteKey { get; }

        /// <summary> Writes this preset's fields and nothing else. </summary>
        public Action<UserSettings> Apply { get; }

        /// <summary> Whether every field this preset writes currently holds its value. </summary>
        public Func<UserSettings, bool> Matches { get; }

        /// <summary> What a fresh install on this platform already is. </summary>
        public bool IsDefault { get; }
    }

    /// <summary> The Quick Setup questions that are presets, per platform. </summary>
    public static class QuickSetupPresets
    {
        private const string Prefix = "settings_quick-setup_";

        /// <summary> Index of the first preset that matches, or -1 when none does (Custom). </summary>
        public static int IndexOfMatch(IReadOnlyList<QuickSetupPreset> presets, UserSettings settings)
        {
            for (var i = 0; i < presets.Count; i++)
                if (presets[i].Matches(settings))
                    return i;

            return -1;
        }

        // ============================================================
        //  Performance
        // ============================================================

        // Everything the performance question owns in one value, so Apply and Matches agree. A null
        // RenderScale means the platform does not honour it (DisplayModeUtils) and is neither written nor
        // compared.
        private readonly struct PerformanceProfile
        {
            public readonly FramerateTarget FpsTarget;
            public readonly int FpsFixed;
            public readonly float? RenderScale;
            public readonly AntiAliasingType AntiAliasing;
            public readonly MsaaType Msaa;
            public readonly TextureSizeLimit TextureSize;
            public readonly bool EffectsRender;
            public readonly FramerateTarget EffectsFpsTarget;
            public readonly int EffectsFpsFixed;
            public readonly bool PostProcessingRender;

            public PerformanceProfile(FramerateTarget fpsTarget, int fpsFixed, float? renderScale,
                AntiAliasingType antiAliasing, MsaaType msaa, TextureSizeLimit textureSize, bool effectsRender,
                FramerateTarget effectsFpsTarget, int effectsFpsFixed, bool postProcessingRender)
            {
                FpsTarget = fpsTarget;
                FpsFixed = fpsFixed;
                RenderScale = renderScale;
                AntiAliasing = antiAliasing;
                Msaa = msaa;
                TextureSize = textureSize;
                EffectsRender = effectsRender;
                EffectsFpsTarget = effectsFpsTarget;
                EffectsFpsFixed = effectsFpsFixed;
                PostProcessingRender = postProcessingRender;
            }

            public static PerformanceProfile Of(GraphicsSettings graphics, bool withRenderScale) => new(
                graphics.FpsTarget, graphics.FpsFixed,
                withRenderScale ? graphics.Display.RenderScale : null,
                graphics.AntiAliasing.Type, graphics.AntiAliasing.MSAA, graphics.Textures.SizeLimit,
                graphics.Effects.Render, graphics.Effects.FpsTarget, graphics.Effects.FpsFixed,
                graphics.PostProcessing.Render);

            public void ApplyTo(GraphicsSettings graphics)
            {
                graphics.FpsTarget = FpsTarget;
                graphics.FpsFixed = FpsFixed;
                if (RenderScale.HasValue) graphics.Display.RenderScale = RenderScale.Value;
                graphics.AntiAliasing.Type = AntiAliasing;
                graphics.AntiAliasing.MSAA = Msaa;
                graphics.Textures.SizeLimit = TextureSize;
                graphics.Effects.Render = EffectsRender;
                graphics.Effects.FpsTarget = EffectsFpsTarget;
                graphics.Effects.FpsFixed = EffectsFpsFixed;
                graphics.PostProcessing.Render = PostProcessingRender;
            }

            // A number only means something while the switch above it selects it, so a preset that
            // does not select it ignores whatever is stored - otherwise typing 75 into a disabled
            // field would silently turn Recommended into Custom.
            public bool Matches(GraphicsSettings graphics)
            {
                if (graphics.FpsTarget != FpsTarget) return false;
                if (FpsTarget == FramerateTarget.Fixed && graphics.FpsFixed != FpsFixed) return false;
                if (RenderScale.HasValue && Math.Abs(graphics.Display.RenderScale - RenderScale.Value) > 0.001f)
                    return false;
                if (graphics.AntiAliasing.Type != AntiAliasing) return false;
                if (AntiAliasing == AntiAliasingType.Msaa && graphics.AntiAliasing.MSAA != Msaa) return false;
                if (graphics.Textures.SizeLimit != TextureSize) return false;
                if (graphics.PostProcessing.Render != PostProcessingRender) return false;
                if (graphics.Effects.Render != EffectsRender) return false;
                if (!EffectsRender) return true;

                if (graphics.Effects.FpsTarget != EffectsFpsTarget) return false;
                if (EffectsFpsTarget == FramerateTarget.Fixed && graphics.Effects.FpsFixed != EffectsFpsFixed)
                    return false;

                return true;
            }
        }

        /// <summary> Whether this platform lets the player set the render scale at all. </summary>
        private static bool HonoursRenderScale(PlatformKind platform) => platform != PlatformKind.Mobile;

        /// <summary> Minimum / Economy / Recommended / Max. </summary>
        public static IReadOnlyList<QuickSetupPreset> Performance(PlatformKind platform)
        {
            var scale = HonoursRenderScale(platform);
            var mobile = platform == PlatformKind.Mobile;

            var fresh = new GraphicsSettings();
            GameSavesFlow.ApplyPlatformGraphics(fresh, platform);
            var recommended = PerformanceProfile.Of(fresh, scale);

            // Every preset runs at the screen's rate: a preset lowers what a frame COSTS, never caps it. The
            // fixed number is carried over and ignored unless the target is Fixed
            // (PerformanceProfile.Matches).
            const FramerateTarget rate = FramerateTarget.ScreenHz;
            var fps = recommended.FpsFixed;

            // MINIMUM IS "ANY DEVICE AT ALL": the two switches that cost the most per frame go off -
            // particle effects and the post-processing pass - and images load at the ladder's floor.
            // Level text stays: it is content, and a level can say something only in words.
            var minimum = mobile
                ? new PerformanceProfile(rate, fps, null, AntiAliasingType.None,
                    recommended.Msaa, TextureSizeLimit.Side512, false, FramerateTarget.Fixed, 30, false)
                : new PerformanceProfile(rate, fps, 0.5f, AntiAliasingType.None,
                    recommended.Msaa, TextureSizeLimit.Side512, false, FramerateTarget.Fixed, 30, false);

            // ECONOMY IS A WEAK GPU OR A BATTERY. A phone keeps its textures to 1024; a desktop buys its
            // headroom from the resolution as well, which is the one lever a phone does not have. The
            // effects run at their own lower rate, and both keep whatever the platform draws by default.
            var economy = mobile
                ? new PerformanceProfile(rate, fps, null, AntiAliasingType.None,
                    recommended.Msaa, TextureSizeLimit.Side1024, recommended.EffectsRender,
                    FramerateTarget.Fixed, 30, recommended.PostProcessingRender)
                : new PerformanceProfile(rate, fps, 0.75f, AntiAliasingType.None,
                    recommended.Msaa, TextureSizeLimit.Side2048, recommended.EffectsRender,
                    FramerateTarget.Fixed, 30, recommended.PostProcessingRender);

            // MAX never raises the render scale above 1: supersampling is the one knob that can halve a
            // frame rate by itself, and a preset a player picks without reading should not do that.
            var max = mobile
                ? new PerformanceProfile(rate, fps, null,
                    AntiAliasingType.Msaa, MsaaType.X2, TextureSizeLimit.Auto, recommended.EffectsRender,
                    FramerateTarget.ScreenHz, recommended.EffectsFpsFixed, recommended.PostProcessingRender)
                : new PerformanceProfile(rate, fps, 1f,
                    AntiAliasingType.Msaa, MsaaType.X4, TextureSizeLimit.Auto, recommended.EffectsRender,
                    FramerateTarget.ScreenHz, recommended.EffectsFpsFixed, recommended.PostProcessingRender);

            return new[]
            {
                Performance("minimum", minimum, false),
                Performance("economy", economy, false),
                Performance("recommended", recommended, true),
                Performance("max", max, false),
            };
        }

        private static QuickSetupPreset Performance(string id, PerformanceProfile profile, bool isDefault) =>
            new(id, Prefix + "performance-" + id, Prefix + "performance-" + id + "-note",
                settings => profile.ApplyTo(settings.Graphics),
                settings => profile.Matches(settings.Graphics),
                isDefault);

        // ============================================================
        //  Visual comfort
        // ============================================================

        /// <summary> Full / Soft / Minimal. The same on every platform. </summary>
        public static IReadOnlyList<QuickSetupPreset> Comfort()
        {
            return new[]
            {
                Comfort("full", true, true, true, true),

                // SOFT turns off exactly the effects that flash, shake or smear the picture - the six a
                // photosensitive player or one prone to motion sickness asks about - and keeps the
                // ones that only grade colour, since those change nothing from one frame to the next.
                Comfort("soft", false, true, true, false),

                // MINIMAL is every effect off one by one, never the master switch: that switch is
                // Performance's, and a comfort answer that flipped it would un-press Minimum.
                Comfort("minimal", false, false, false, false),
            };
        }

        private static QuickSetupPreset Comfort(string id, bool motion, bool grading, bool shatter, bool isDefault) =>
            new(id, Prefix + "comfort-" + id, Prefix + "comfort-" + id + "-note",
                settings => SetComfort(settings, motion, grading, shatter),
                settings => IsComfort(settings, motion, grading, shatter),
                isDefault);

        private static void SetComfort(UserSettings settings, bool motion, bool grading, bool shatter)
        {
            var post = settings.Graphics.PostProcessing;

            post.RenderBloom = grading;
            post.RenderVignette = grading;
            post.RenderColorCurves = grading;
            post.RenderLiftGammaGain = grading;
            post.RenderShadowsMidtonesHighlights = grading;
            post.RenderWhiteBalance = grading;

            post.RenderChroma = motion;
            post.RenderLens = motion;
            post.RenderGrain = motion;
            post.RenderMotionBlur = motion;
            post.RenderAnalogGlitch = motion;
            post.RenderDigitalGlitch = motion;

            settings.Graphics.Avatar.Render = shatter;
        }

        private static bool IsComfort(UserSettings settings, bool motion, bool grading, bool shatter)
        {
            var post = settings.Graphics.PostProcessing;
            return post.RenderBloom == grading && post.RenderVignette == grading
                                               && post.RenderColorCurves == grading &&
                                               post.RenderLiftGammaGain == grading
                                               && post.RenderShadowsMidtonesHighlights == grading &&
                                               post.RenderWhiteBalance == grading
                                               && post.RenderChroma == motion && post.RenderLens == motion &&
                                               post.RenderGrain == motion
                                               && post.RenderMotionBlur == motion && post.RenderAnalogGlitch == motion
                                               && post.RenderDigitalGlitch == motion
                                               && settings.Graphics.Avatar.Render == shatter;
        }
    }
}