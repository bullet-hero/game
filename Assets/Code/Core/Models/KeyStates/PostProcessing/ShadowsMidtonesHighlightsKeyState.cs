using System;
using System.Runtime.CompilerServices;
using BH.Core.Models.Interfaces;
using BH.Core.Models.Interfaces.PostProcessing;
using BH.Core.Models.States;
using BH.SDK.Models.Enums;
using BH.SDK.Models.PostProcessing;
using BH.Shared.Utils;

namespace BH.Core.Models.KeyStates.PostProcessing
{
    [Serializable]
    public struct ShadowsMidtonesHighlightsKeyState : IKeyframeState, IShadowsMidtonesHighlightsState, IPostProcessingActiveState
    {
        public Color4State shadowsColor;
        public Color4State midtonesColor;
        public Color4State highlightsColor;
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
            shadowsColor = new Color4State(shadowsMidtonesHighlightsKey.ShadowsColor4);
            midtones = shadowsMidtonesHighlightsKey.Midtones;
            midtonesColor = new Color4State(shadowsMidtonesHighlightsKey.MidtonesColor4);
            highlights = shadowsMidtonesHighlightsKey.Highlights;
            highlightsColor = new Color4State(shadowsMidtonesHighlightsKey.HighlightsColor4);
            shadowLimits = new Vector2State(shadowsMidtonesHighlightsKey.ShadowLimits);
            highlightLimits = new Vector2State(shadowsMidtonesHighlightsKey.HighlightLimits);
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
        public Color4State GetShadowsColor() => shadowsColor;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool GetMidtones() => midtones;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Color4State GetMidtonesColor() => midtonesColor;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool GetHighlights() => highlights;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Color4State GetHighlightsColor() => highlightsColor;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Vector2State GetShadowLimits() => shadowLimits;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Vector2State GetHighlightLimits() => highlightLimits;
    }
}
