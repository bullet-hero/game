using System;
using System.Runtime.CompilerServices;
using BH.Core.Models.Interfaces;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Enums.Text;
using BH.SDK.Models.Keyframes;
using BH.SDK.Rules;
using BH.Shared.Utils;

namespace BH.Core.Models.KeyStates
{
    // Runtime half of FillmentKey/AppearingKey: one struct for both (a bounded fraction plus a one-byte mode
    // whose meaning is the track's). Not a FloatKeyState: a random fraction would write the text to a
    // different length every key rather than animating.

    /// <summary>
    /// One keyframe of a per-character text effect: how much of the effect applies, and the mode it
    /// applies in.
    /// </summary>
    [Serializable]
    public struct TextEffectKeyState : IKeyframeState
    {
        public float value;
        public int frame;
        public float time;

        public EaseType ease;

        /// <summary> The track's own enum, stored width-erased - TextFillDirection on a fillment
        /// track, TextAppearingMode on an appearing one. </summary>
        public byte mode;

        public TextEffectKeyState(FillmentKey key, int framerate)
            : this(key.Value, (byte)key.Direction, key.Frame, FrameUtils.ToTime(key.Frame, framerate), key.Ease) { }

        public TextEffectKeyState(AppearingKey key, int framerate)
            : this(key.Value, (byte)key.Mode, key.Frame, FrameUtils.ToTime(key.Frame, framerate), key.Ease) { }

        public TextEffectKeyState(float value, byte mode, int frame, float time, EaseType ease)
        {
            this.value = value;
            this.mode = mode;
            this.frame = frame;
            this.time = time;
            this.ease = ease;
        }
        public TextEffectKeyState(float value, byte mode = 0)
        {
            this.value = value;
            this.mode = mode;
            frame = FrameRules.MinFrame;
            time = FrameRules.MinTime;
            ease = FrameRules.DefaultEase;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetFrame() => frame;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetTime() => time;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public EaseType GetEase() => ease;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public TextFillDirection GetFillDirection() => (TextFillDirection)mode;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public TextAppearingMode GetAppearingMode() => (TextAppearingMode)mode;
    }
}
