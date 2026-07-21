using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BH.Core.Models.Interfaces;
using BH.Core.Models.Interfaces.PostProcessing;
using BH.Core.Models.States;
using BH.SDK.Models.Enum;
using BH.SDK.Models.PostProcessing;
using BH.Shared.Utils;

namespace BH.Core.Models.KeyStates.PostProcessing
{
    [Serializable]
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct ShadowsMidtonesHighlightsKeyState : IKeyframeState, IShadowsMidtonesHighlightsState, IPostProcessingActiveState
    {
        // size = 208 bytes, elements size = 205 bytes, padding = 3 bytes
        public const int ByteSize = 208;

        public Color4State shadowsColor; // 48 bytes
        public Color4State midtonesColor; // 48 bytes
        public Color4State highlightsColor; // 48 bytes
        public Vector2State shadowLimits; // 24 bytes
        public Vector2State highlightLimits; // 24 bytes
        public int frame; // 4 bytes
        public float time; // 4 bytes
        public bool shadows; // 1 byte
        public bool midtones; // 1 byte
        public bool highlights; // 1 byte
        public EaseType ease; // 1 byte
        public bool active; // 1 byte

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
