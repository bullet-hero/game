using System;

namespace BH.GameEditor.Composites.Fields
{
    // The SDK states a field's limits as a [RuleInRange] on the MODEL, which a UI control cannot
    // read: the same Vector2ValueView edits a PosKey (+-10000) and a ScaKey (+-100), and the
    // keyframe wrapper - not the Vector2Value underneath it - is what carries the rule. So the
    // limits travel from the call site as a value instead, built out of the very same
    // BH.SDK.Rules constants the attribute is built out of. Never write the numbers as literals
    // here or at a call site: two copies of a limit drift, and the copy the author sees is the
    // one that stops matching what validation enforces.

    /// <summary>
    /// One authored value's allowed interval, as the editor needs it: the bounds themselves, an
    /// optional quantization step and an optional display unit. Purely arithmetic - no Unity types -
    /// so every clamp/snap decision stays testable outside a live UI Toolkit panel.
    /// </summary>
    public readonly struct ValueRange : IEquatable<ValueRange>
    {
        /// <summary> No limits at all - the field is free, nothing is ever clamped. </summary>
        public static readonly ValueRange Unbounded =
            new(float.NegativeInfinity, float.PositiveInfinity, 0f, null);

        public readonly float Min;
        public readonly float Max;
        /// <summary> Quantization step; 0 means the value is continuous. </summary>
        public readonly float Step;
        /// <summary> Display-only suffix (dB, Hz, ms, ...); null or empty means none. </summary>
        public readonly string Unit;

        public bool IsBounded => !float.IsInfinity(Min) && !float.IsInfinity(Max);
        public float Span => Max - Min;

        // Min/Max are swapped rather than asserted when handed over backwards: this struct is built
        // from two separate rule constants at every call site, and an interval nothing can be
        // inside is worse than a silently corrected one - Clamp would otherwise pin every value to
        // whichever bound it tested last.
        public ValueRange(float min, float max, float step = 0f, string unit = null)
        {
            if (max < min) (min, max) = (max, min);
            Min = min;
            Max = max;
            Step = step > 0f ? step : 0f;
            Unit = string.IsNullOrEmpty(unit) ? null : unit;
        }

        public static ValueRange Of(float min, float max, float step = 0f, string unit = null) =>
            new(min, max, step, unit);

        /// <summary> 0..1, the shape most PostProcessing and colour fields have. </summary>
        public static ValueRange Normalized(float step = 0f) => new(0f, 1f, step);

        /// <summary> The same interval with a display unit attached. </summary>
        public ValueRange WithUnit(string unit) => new(Min, Max, Step, unit);
        /// <summary> The same interval quantized to <paramref name="step"/>. </summary>
        public ValueRange WithStep(float step) => new(Min, Max, step, Unit);

        // NaN is mapped onto Min rather than passed through: it compares false against both bounds,
        // so a plain clamp returns it unchanged and it reaches the model, where every downstream
        // frame/time conversion inherits it. A bounded field has no legal NaN.
        public float Clamp(float value)
        {
            if (float.IsNaN(value)) return IsBounded ? Min : 0f;
            if (value < Min) return Min;
            if (value > Max) return Max;
            return value;
        }

        public float Snap(float value)
        {
            if (Step <= 0f || float.IsNaN(value)) return value;
            var origin = IsBounded ? Min : 0f;
            var steps = Math.Round((value - origin) / (double)Step, MidpointRounding.AwayFromZero);
            return Clamp((float)(origin + steps * Step));
        }

        /// <summary> Clamp, then snap - the order every editor field commits through. </summary>
        public float Apply(float value) => Snap(Clamp(value));

        /// <summary> "[0..10]", or an empty string when the value is unbounded. </summary>
        public string Describe() => IsBounded ? $"[{Min:0.###}..{Max:0.###}]" : string.Empty;

        public bool Equals(ValueRange other) =>
            Min.Equals(other.Min) && Max.Equals(other.Max) && Step.Equals(other.Step) && Unit == other.Unit;
        public override bool Equals(object obj) => obj is ValueRange other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Min, Max, Step, Unit);
        public override string ToString() => $"{Describe()}{(Unit == null ? string.Empty : " " + Unit)}";
    }
}
