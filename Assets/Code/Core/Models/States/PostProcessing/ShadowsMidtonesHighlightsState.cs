using System;
using System.Runtime.CompilerServices;
using BH.Core.Models.Interfaces.PostProcessing;

namespace BH.Core.Models.States.PostProcessing
{
    [Serializable]
    public struct ShadowsMidtonesHighlightsState : IShadowsMidtonesHighlightsState
    {
        public Color3State shadowsColor;
        public Color3State midtonesColor;
        public Color3State highlightsColor;
        public Vector2State shadowLimits;
        public Vector2State highlightLimits;
        public bool shadows;
        public bool midtones;
        public bool highlights;

        public ShadowsMidtonesHighlightsState(
            bool shadows, Color3State shadowsColor,
            bool midtones, Color3State midtonesColor,
            bool highlights, Color3State highlightsColor,
            Vector2State shadowLimits, Vector2State highlightLimits)
        {
            this.shadows = shadows;
            this.shadowsColor = shadowsColor;
            this.midtones = midtones;
            this.midtonesColor = midtonesColor;
            this.highlights = highlights;
            this.highlightsColor = highlightsColor;
            this.shadowLimits = shadowLimits;
            this.highlightLimits = highlightLimits;
        }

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
    }
}
