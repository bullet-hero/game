using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BH.Core.Models.Interfaces.PostProcessing;

namespace BH.Core.Models.States.PostProcessing
{
    [Serializable]
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct ShadowsMidtonesHighlightsState : IShadowsMidtonesHighlightsState
    {
        // size = 200 bytes, elements size = 195 bytes, padding = 5 bytes
        public const int ByteSize = 200;

        public Color4State shadowsColor; // 48 bytes
        public Color4State midtonesColor; // 48 bytes
        public Color4State highlightsColor; // 48 bytes
        public Vector2State shadowLimits; // 24 bytes
        public Vector2State highlightLimits; // 24 bytes
        public bool shadows; // 1 byte
        public bool midtones; // 1 byte
        public bool highlights; // 1 byte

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
