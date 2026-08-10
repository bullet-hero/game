using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BH.Core.Models.Interfaces;
using BH.SDK.Models.Enum;
using BH.SDK.Models.Enum.Text;
using BH.SDK.Models.Keyframes;
using BH.SDK.Rules;
using BH.Shared.Utils;

namespace BH.Core.Models.KeyStates
{
    // The runtime half of FillmentKey/AppearingKey. One struct serves both because they are the same
    // shape - a bounded fraction plus a one-byte mode - and the mode's MEANING is the track's, not
    // the state's: the text job casts it back to whichever enum it is reading. Two structs would be
    // two copies of the same resolver in FrameMath for no gain.
    //
    // Deliberately NOT a FloatKeyState with an extra byte. That struct carries the whole polymorphic
    // value machinery (value2/additional/FloatType) for RandomMinMax draws, and a fraction of a
    // string has no business being random per keyframe - the text would write itself to a different
    // length every key rather than animating. Hence a plain float and no random track.

    /// <summary>
    /// One keyframe of a per-character text effect: how much of the effect applies, and the mode it
    /// applies in.
    /// </summary>
    [Serializable]
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct TextEffectKeyState : IKeyframeState
    {
        // size = 16 bytes, elements size = 14 bytes, padding = 2 bytes
        public const int ByteSize = 16;

        public float value; // 4 bytes
        public int frame; // 4 bytes
        public float time; // 4 bytes

        public EaseType ease; // 1 byte

        /// <summary> The track's own enum, stored width-erased - TextFillDirection on a fillment
        /// track, TextAppearingMode on an appearing one. </summary>
        public byte mode; // 1 byte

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
