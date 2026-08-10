using System;
using System.Runtime.CompilerServices;
using BH.Core.Models.Interfaces.PostProcessing;

namespace BH.Core.Models.States.PostProcessing
{
    [Serializable]
    public struct ShadowsMidtonesHighlightsState : IShadowsMidtonesHighlightsState
    {
        public Color4State shadowsColor;
        public Color4State midtonesColor;
        public Color4State highlightsColor;
        public Vector2State shadowLimits;
        public Vector2State highlightLimits;
        public bool shadows;
        public bool midtones;
        public bool highlights;

        public ShadowsMidtonesHighlightsState(
            bool shadows, Color4State shadowsColor,
            bool midtones, Color4State midtonesColor,
            bool highlights, Color4State highlightsColor,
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
