using System;
using System.Runtime.CompilerServices;
using BH.Core.Models.Interfaces;
using BH.Core.Models.Interfaces.PostProcessing;
using BH.Core.Models.States;
using BH.SDK.Models.Enums;
using BH.SDK.Models.PostProcessing;
using BH.SDK.Rules;
using Unity.Mathematics;
using BH.Shared.Utils;

namespace BH.Core.Models.KeyStates.PostProcessing
{
    [Serializable]
    public struct ShadowsMidtonesHighlightsKeyState : IKeyframeState, IShadowsMidtonesHighlightsState, IPostProcessingActiveState
    {
        public Color3State shadowsColor;
        public Color3State midtonesColor;
        public Color3State highlightsColor;
        public Vector2State shadowLimits;
        public Vector2State highlightLimits;
        public int frame;
        public float time;
        public bool shadows;
        public bool midtones;
        public bool highlights;
        public EaseType ease;
        public bool active;

        public ShadowsMidtonesHighlightsKeyState(ShadowsMidtonesHighlightsKey shadowsMidtonesHighlightsKey, int framerate)
        {
            frame = shadowsMidtonesHighlightsKey.Frame;
            time = FrameUtils.ToTime(frame, framerate);
            ease = shadowsMidtonesHighlightsKey.Ease;
            active = shadowsMidtonesHighlightsKey.Active;

            shadows = shadowsMidtonesHighlightsKey.Shadows;
            // A NULL SUB-MODEL IS ONE THE AUTHOR NEVER SET and reads back as the neutral the rules
            // name - the model stopped constructing these so they stop being written.
            shadowsColor = Color(shadowsMidtonesHighlightsKey.ShadowsColor3);
            midtones = shadowsMidtonesHighlightsKey.Midtones;
            midtonesColor = Color(shadowsMidtonesHighlightsKey.MidtonesColor3);
            highlights = shadowsMidtonesHighlightsKey.Highlights;
            highlightsColor = Color(shadowsMidtonesHighlightsKey.HighlightsColor3);
            shadowLimits = shadowsMidtonesHighlightsKey.ShadowLimits is { } shadow
                ? new Vector2State(shadow)
                : new Vector2State(new float2(
                    PostProcessingRules.ShadowsMidtonesHighlights.ShadowLimitX_Default,
                    PostProcessingRules.ShadowsMidtonesHighlights.ShadowLimitY_Default));
            highlightLimits = shadowsMidtonesHighlightsKey.HighlightLimits is { } highlight
                ? new Vector2State(highlight)
                : new Vector2State(new float2(
                    PostProcessingRules.ShadowsMidtonesHighlights.HighlightLimitX_Default,
                    PostProcessingRules.ShadowsMidtonesHighlights.HighlightLimitY_Default));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetFrame() => frame;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetTime() => time;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public EaseType GetEase() => ease;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool GetActive() => active;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool GetShadows() => shadows;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Color3State GetShadowsColor() => shadowsColor;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool GetMidtones() => midtones;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Color3State GetMidtonesColor() => midtonesColor;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool GetHighlights() => highlights;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Color3State GetHighlightsColor() => highlightsColor;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Vector2State GetShadowLimits() => shadowLimits;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Vector2State GetHighlightLimits() => highlightLimits;

        private static Color3State Color(BH.SDK.Models.Interfaces.Values.IColor3 value) =>
            value is { } colour
                ? new Color3State(colour)
                : new Color3State(new float3(
                    PostProcessingRules.ShadowsMidtonesHighlights.ColorR_Default,
                    PostProcessingRules.ShadowsMidtonesHighlights.ColorG_Default,
                    PostProcessingRules.ShadowsMidtonesHighlights.ColorB_Default));
    }
}
