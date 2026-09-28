using System;
using System.Collections.Generic;
using BH.Core.Models.Controls;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Controls;
using BH.SDK.Models.Enums.Controls.Modes;
using BH.SDK.Models.Enums.Settings;
using BH.SDK.Models.SettingGroups;
using BH.Services.Root.Services;

namespace BH.Services.Root.Utils
{
    // A PRESET IS A PATCH, NEVER A STORED CHOICE. Each one writes a handful of existing fields and
    // answers whether the live settings still hold exactly those values - so "which preset is on" is
    // derived every time it is asked, and a player who changes one row in Settings sees Quick Setup
    // say Custom without anything having been written to say so. Storing the choice would have been
    // a new member of UserSettings, i.e. a generation bump (root Rule 11), to record something the
    // settings themselves already answer.
    //
    // THE AXES DO NOT OVERLAP, and that is the property the tests pin: Performance owns frame rate,
    // resolution scale, anti-aliasing, texture budget and the effects' own frame rate; Comfort owns
    // the post-processing switches and the shatter; Controls owns the primary device's mode and the
    // motion sensor's Active. Applying one axis can never move another axis' answer, which is what
    // lets three rows sit on one screen without fighting.
    //
    // THE PLATFORM DEFAULT IS ALWAYS ONE OF THE OPTIONS and it is built from the same seed a fresh
    // install writes (a new group + GameSavesFlow.ApplyPlatformGraphics / InputPlatformRules), never
    // restated as numbers here - so a default that moves in the SDK moves the Recommended preset with it.

    /// <summary> One button of a Quick Setup row: a localized caption and the patch behind it. </summary>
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

    /// <summary> The Quick Setup rows, per platform. </summary>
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

        // Everything the performance row owns, in one value, so Apply and Matches cannot disagree
        // about which fields that is. RenderScale is null where the platform does not honour it (a
        // phone has one window and it is the screen - see DisplayModeUtils), and a null field is
        // neither written nor compared.
        private readonly struct PerformanceProfile
        {
            public readonly FramerateTarget FpsTarget;
            public readonly int FpsFixed;
            public readonly float? RenderScale;
            public readonly AntiAliasingType AntiAliasing;
            public readonly MsaaType Msaa;
            public readonly TextureSizeLimit TextureSize;
            public readonly FramerateTarget EffectsFpsTarget;
            public readonly int EffectsFpsFixed;

            public PerformanceProfile(FramerateTarget fpsTarget, int fpsFixed, float? renderScale,
                AntiAliasingType antiAliasing, MsaaType msaa, TextureSizeLimit textureSize,
                FramerateTarget effectsFpsTarget, int effectsFpsFixed)
            {
                FpsTarget = fpsTarget;
                FpsFixed = fpsFixed;
                RenderScale = renderScale;
                AntiAliasing = antiAliasing;
                Msaa = msaa;
                TextureSize = textureSize;
                EffectsFpsTarget = effectsFpsTarget;
                EffectsFpsFixed = effectsFpsFixed;
            }

            public static PerformanceProfile Of(GraphicsSettings graphics, bool withRenderScale) => new(
                graphics.FpsTarget, graphics.FpsFixed,
                withRenderScale ? graphics.Display.RenderScale : null,
                graphics.AntiAliasing.Type, graphics.AntiAliasing.MSAA, graphics.Textures.SizeLimit,
                graphics.Effects.FpsTarget, graphics.Effects.FpsFixed);

            public void ApplyTo(GraphicsSettings graphics)
            {
                graphics.FpsTarget = FpsTarget;
                graphics.FpsFixed = FpsFixed;
                if (RenderScale.HasValue) graphics.Display.RenderScale = RenderScale.Value;
                graphics.AntiAliasing.Type = AntiAliasing;
                graphics.AntiAliasing.MSAA = Msaa;
                graphics.Textures.SizeLimit = TextureSize;
                graphics.Effects.FpsTarget = EffectsFpsTarget;
                graphics.Effects.FpsFixed = EffectsFpsFixed;
            }

            // A fixed number only means something while its target is Fixed, so a preset that does
            // not pick Fixed ignores whatever number is stored - otherwise typing 75 into a disabled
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
                if (graphics.Effects.FpsTarget != EffectsFpsTarget) return false;
                if (EffectsFpsTarget == FramerateTarget.Fixed && graphics.Effects.FpsFixed != EffectsFpsFixed)
                    return false;

                return true;
            }
        }

        /// <summary> Whether this platform lets the player set the render scale at all. </summary>
        private static bool HonoursRenderScale(PlatformKind platform) => platform != PlatformKind.Mobile;

        /// <summary> Economy / Recommended / Max. </summary>
        public static IReadOnlyList<QuickSetupPreset> Performance(PlatformKind platform)
        {
            var scale = HonoursRenderScale(platform);

            var fresh = new GraphicsSettings();
            GameSavesFlow.ApplyPlatformGraphics(fresh, platform);
            var recommended = PerformanceProfile.Of(fresh, scale);

            // ECONOMY IS A BATTERY ON A PHONE AND A WEAK GPU ON A DESKTOP. A phone caps at 30 and keeps
            // its textures to 1024; a desktop keeps 60 - a bullet hell below that stops being readable
            // on a monitor - and buys its headroom from the resolution instead, which is the one lever
            // a phone does not have.
            var economy = platform == PlatformKind.Mobile
                ? new PerformanceProfile(FramerateTarget.Fixed, 30, null, AntiAliasingType.None,
                    recommended.Msaa, TextureSizeLimit.Side1024, FramerateTarget.Fixed, 30)
                : new PerformanceProfile(FramerateTarget.Fixed, 60, 0.75f, AntiAliasingType.None,
                    recommended.Msaa, TextureSizeLimit.Side2048, FramerateTarget.Fixed, 30);

            // MAX never raises the render scale above 1: supersampling is the one knob that can halve a
            // frame rate by itself, and a preset a player picks without reading should not do that.
            var max = platform == PlatformKind.Mobile
                ? new PerformanceProfile(FramerateTarget.ScreenHz, recommended.FpsFixed, null,
                    AntiAliasingType.Msaa, MsaaType.X2, TextureSizeLimit.Auto, FramerateTarget.ScreenHz,
                    recommended.EffectsFpsFixed)
                : new PerformanceProfile(FramerateTarget.ScreenHz, recommended.FpsFixed, 1f,
                    AntiAliasingType.Msaa, MsaaType.X4, TextureSizeLimit.Auto, FramerateTarget.ScreenHz,
                    recommended.EffectsFpsFixed);

            return new[]
            {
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
                new QuickSetupPreset("full", Prefix + "comfort-full", Prefix + "comfort-full-note",
                    settings => SetComfort(settings, true, true, true),
                    settings => IsComfort(settings, true, true, true),
                    true),

                // SOFT turns off exactly the effects that flash, shake or smear the picture - the six a
                // photosensitive player or one prone to motion sickness asks about - and keeps the
                // ones that only grade colour, since those change nothing from one frame to the next.
                new QuickSetupPreset("soft", Prefix + "comfort-soft", Prefix + "comfort-soft-note",
                    settings => SetComfort(settings, true, false, true),
                    settings => IsComfort(settings, true, false, true),
                    false),

                // MINIMAL writes only the two master switches and leaves every effect below them as
                // it was, so switching back to Full or Soft is the only thing that decides those.
                new QuickSetupPreset("minimal", Prefix + "comfort-minimal", Prefix + "comfort-minimal-note",
                    settings =>
                    {
                        settings.Graphics.PostProcessing.Render = false;
                        settings.Graphics.Avatar.Render = false;
                    },
                    settings => !settings.Graphics.PostProcessing.Render && !settings.Graphics.Avatar.Render,
                    false),
            };
        }

        private static void SetComfort(UserSettings settings, bool render, bool motion, bool shatter)
        {
            var post = settings.Graphics.PostProcessing;
            post.Render = render;

            post.RenderBloom = true;
            post.RenderVignette = true;
            post.RenderColorCurves = true;
            post.RenderLiftGammaGain = true;
            post.RenderShadowsMidtonesHighlights = true;
            post.RenderWhiteBalance = true;

            post.RenderChroma = motion;
            post.RenderLens = motion;
            post.RenderGrain = motion;
            post.RenderMotionBlur = motion;
            post.RenderAnalogGlitch = motion;
            post.RenderDigitalGlitch = motion;

            settings.Graphics.Avatar.Render = shatter;
        }

        private static bool IsComfort(UserSettings settings, bool render, bool motion, bool shatter)
        {
            var post = settings.Graphics.PostProcessing;
            return post.Render == render
                   && post.RenderBloom && post.RenderVignette && post.RenderColorCurves
                   && post.RenderLiftGammaGain && post.RenderShadowsMidtonesHighlights && post.RenderWhiteBalance
                   && post.RenderChroma == motion && post.RenderLens == motion && post.RenderGrain == motion
                   && post.RenderMotionBlur == motion && post.RenderAnalogGlitch == motion
                   && post.RenderDigitalGlitch == motion
                   && settings.Graphics.Avatar.Render == shatter;
        }

        // ============================================================
        //  Controls
        // ============================================================

        /// <summary> The device a platform is played with, whose mode this row picks. Every other
        /// device keeps whatever it has - they still take over by recency the moment one is used. </summary>
        public static ControlDevice PrimaryDevice(PlatformKind platform) =>
            platform == PlatformKind.Mobile ? ControlDevice.Touchscreen : ControlDevice.KeyboardMouse;

        /// <summary> The primary device's three modes, plus tilt on a phone that has the sensor. </summary>
        public static IReadOnlyList<QuickSetupPreset> Controls(PlatformKind platform, bool hasMotionSensor)
        {
            var primary = PrimaryDevice(platform);
            var defaultMode = InputPlatformRules.GetDefaultMode(platform, primary);
            var presets = new List<QuickSetupPreset>(4);

            // The platform's default mode first, so the preselected button is also the leftmost one.
            presets.Add(Mode(platform, primary, defaultMode, true));
            foreach (ControlMode mode in Enum.GetValues(typeof(ControlMode)))
                if (mode != defaultMode)
                    presets.Add(Mode(platform, primary, mode, false));

            // TILT IS OFFERED ONLY WHERE IT CAN WORK: a desktop does not permit the sensor at all
            // (InputPlatformRules), and a phone without one would be offered a scheme that steers
            // nothing. The touchscreen stays on, since a tap is still how a tilting player dashes.
            if (hasMotionSensor && InputPlatformRules.IsPermitted(platform, ControlDevice.DeviceGyro))
            {
                presets.Add(new QuickSetupPreset("tilt", Prefix + "controls-tilt", Prefix + "controls-tilt-note",
                    settings =>
                    {
                        var gyro = settings.Controls.DeviceGyro;
                        gyro.Active = true;
                        InputPlatformRules.SetMode(gyro, ControlMode.Direction);
                    },
                    settings => settings.Controls.DeviceGyro.Active,
                    false));
            }

            return presets;
        }

        private static QuickSetupPreset Mode(PlatformKind platform, ControlDevice device, ControlMode mode,
            bool isDefault)
        {
            var id = Id(device, mode);
            var gyroPermitted = InputPlatformRules.IsPermitted(platform, ControlDevice.DeviceGyro);

            return new QuickSetupPreset(id, Prefix + "controls-" + id, Prefix + "controls-" + id + "-note",
                settings =>
                {
                    var group = settings.Controls.GetDevice(device);
                    group.Active = true;
                    InputPlatformRules.SetMode(group, mode);

                    // Leaving tilt is part of picking a touch scheme - otherwise the sensor keeps
                    // taking the lead from the thumb the player just chose.
                    if (gyroPermitted) settings.Controls.DeviceGyro.Active = false;
                },
                settings =>
                {
                    var group = settings.Controls.GetDevice(device);
                    if (!group.Active || group.GeneralMode != mode) return false;
                    return !gyroPermitted || !settings.Controls.DeviceGyro.Active;
                },
                isDefault);
        }

        private static string Id(ControlDevice device, ControlMode mode)
        {
            // Named for what the player does, not for the mode: Direction on a keyboard is the keys, on
            // a touchscreen it is the on-screen stick.
            if (device == ControlDevice.Touchscreen)
            {
                return mode switch
                {
                    ControlMode.Absolute => "touch-finger",
                    ControlMode.Relative => "touch-drag",
                    _ => "touch-joystick",
                };
            }

            return mode switch
            {
                ControlMode.Absolute => "mouse-follow",
                ControlMode.Relative => "mouse-drag",
                _ => "keys",
            };
        }
    }
}