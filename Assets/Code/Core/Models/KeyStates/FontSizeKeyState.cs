using System;
using System.Runtime.CompilerServices;
using BH.Core.Models.Interfaces;
using BH.Core.Models.States;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Enums.Keyframes;
using BH.SDK.Models.Interfaces.Keyframes;
using BH.SDK.Models.Keyframes;
using BH.SDK.Rules;
using BH.Shared.Utils;

namespace BH.Core.Models.KeyStates
{
    // A PLAIN KEY IS STORED AS A DEGENERATE BAND - min and max both hold its one value - and that is
    // what makes a track mixing the two kinds resolve with no special case at all: the blend lerps
    // both edges unconditionally, and only the TYPE has to be picked between the two keys. Doing it
    // the other way round (a value field plus two band fields) would leave three numbers of which one
    // is always dead, and every reader deciding which.
    //
    // FloatKeyState cannot serve this. Its value1/value2/additional are already spoken for by the
    // KIND of IFloat it holds (Value / RandomMinMax / RandomMinMaxStep), and an auto key carries TWO
    // IFloats, either of which may itself be a random. Hence two whole FloatStates.

    /// <summary> One key of a text's font-size track: either a size to draw at, or a band to fit
    /// into, flattened for the jobs. </summary>
    [Serializable]
    public struct FontSizeKeyState : IKeyframeState
    {
        /// <summary> Floor of the auto-sizing band; equal to <see cref="max"/> on a plain key. </summary>
        public FloatState min;

        /// <summary> Size drawn at while the text fits, and the size auto sizing starts down from.
        /// Carries the whole value of a plain key. </summary>
        public FloatState max;

        public int frame;
        public float time;

        public FontSizeKeyType type;
        public EaseType ease;

        public FontSizeKeyState(IFontSizeKey value, int framerate)
        {
            frame = value.Frame;
            time = FrameUtils.ToTime(value.Frame, framerate);
            ease = value.Ease;
            type = value.GetModelType();

            switch (type)
            {
                case FontSizeKeyType.Value:
                    var fontSizeKey = (FontSizeKey)value;
                    min = new FloatState(fontSizeKey.Value);
                    max = min;
                    break;
                case FontSizeKeyType.Auto:
                    var autoKey = (AutoFontSizeKey)value;
                    min = new FloatState(autoKey.MinValue);
                    max = new FloatState(autoKey.MaxValue);
                    break;
                default: throw new ArgumentOutOfRangeException();
            }
        }

        public FontSizeKeyState(FloatState min, FloatState max, FontSizeKeyType type,
            int frame, float time, EaseType ease)
        {
            this.min = min;
            this.max = max;
            this.type = type;
            this.frame = frame;
            this.time = time;
            this.ease = ease;
        }

        public FontSizeKeyState(float value)
        {
            min = new FloatState(value);
            max = min;
            type = FontSizeKeyType.Value;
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
        public bool IsAuto() => type == FontSizeKeyType.Auto;
    }
}
