using System.Globalization;
using System.Text;
using BH.GameEditor.Composites.Fields;
using BH.Services.GameEditor.Models;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Utils
{
    // Turns one packed row value into Label text; pure, so EditMode can test it. It APPENDS into a caller-
    // owned StringBuilder and never returns a string (per row per frame): the caller calls ToString only on a
    // real difference. The angle unit arrives as a factor and a suffix (AngleUnits owns the display unit).

    /// <summary> Spells a resolved value, honouring a per-component mixed mask. </summary>
    public static class ResolvedValueFormat
    {
        /// <summary> Three decimals, trailing zeros dropped - a number that has not really moved
        /// keeps the same text, which is what makes the dirty check cheap. </summary>
        public const string Number = "0.###";

        private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

        /// <summary> Appends the value; returns nothing, by design - see this file's header. </summary>
        public static void Append(StringBuilder sb, ResolvedValueKind kind, in float4x4 value,
            ValueMixedMask mixed, float angleFactor, string angleSuffix)
        {
            switch (kind)
            {
                case ResolvedValueKind.Float2:
                    AppendComponent(sb, value.c0.x, mixed, ValueMixedMask.X);
                    sb.Append(", ");
                    AppendComponent(sb, value.c0.y, mixed, ValueMixedMask.Y);
                    return;

                case ResolvedValueKind.Angle:
                    AppendComponent(sb, value.c0.x * angleFactor, mixed, ValueMixedMask.X);
                    sb.Append(' ').Append(angleSuffix);
                    return;

                case ResolvedValueKind.Layer:
                case ResolvedValueKind.Fraction:
                    AppendComponent(sb, value.c0.x, mixed, ValueMixedMask.X);
                    return;

                case ResolvedValueKind.Bool:
                    if (Has(mixed, ValueMixedMask.X)) sb.Append(MixedValueUI.Dash);
                    else sb.Append(value.c0.x != 0f ? "on" : "off");
                    return;

                // Two bracketed pairs and no words: the row is one line in a docked panel, and
                // "tile"/"off" cost more width than they explain - what the two halves are is the
                // one thing the hint window already says.
                case ResolvedValueKind.UV:
                    sb.Append('(');
                    AppendComponent(sb, value.c0.x, mixed, ValueMixedMask.X);
                    sb.Append(", ");
                    AppendComponent(sb, value.c0.y, mixed, ValueMixedMask.Y);
                    sb.Append(") / (");
                    AppendComponent(sb, value.c0.z, mixed, ValueMixedMask.Z);
                    sb.Append(", ");
                    AppendComponent(sb, value.c0.w, mixed, ValueMixedMask.W);
                    sb.Append(')');
                    return;

                case ResolvedValueKind.Color4:
                    AppendColor(sb, value.c0, mixed != ValueMixedMask.None);
                    return;

                // Four corners, and the row has one line to spell them in. Equal corners are the
                // ordinary case and read as one colour; anything else is a gradient no single swatch
                // can honestly stand for, so it takes the dash the multi-selection case already uses.
                case ResolvedValueKind.Color4X4:
                    if (mixed != ValueMixedMask.None || !CornersEqual(value)) sb.Append(MixedValueUI.Dash);
                    else AppendColor(sb, value.c0, false);
                    return;

                case ResolvedValueKind.FontSize:
                    AppendFontSize(sb, value, mixed);
                    return;
            }
        }

        // TextFrameData always carries BOTH band edges - a plain key resolves to a zero-width band -
        // so the auto flag is what decides whether the second number means anything to show.
        private static void AppendFontSize(StringBuilder sb, in float4x4 value, ValueMixedMask mixed)
        {
            if (!ResolvedValuePack.FontSizeAuto(value))
            {
                AppendComponent(sb, ResolvedValuePack.FontSizeMax(value), mixed, ValueMixedMask.Y);
                return;
            }

            sb.Append("auto ");
            AppendComponent(sb, ResolvedValuePack.FontSizeMin(value), mixed, ValueMixedMask.X);
            sb.Append(" - ");
            AppendComponent(sb, ResolvedValuePack.FontSizeMax(value), mixed, ValueMixedMask.Y);
        }

        private static void AppendComponent(StringBuilder sb, float value, ValueMixedMask mixed,
            ValueMixedMask component)
        {
            if (Has(mixed, component)) sb.Append(MixedValueUI.Dash);
            else sb.Append(value.ToString(Number, Culture));
        }

        private static void AppendColor(StringBuilder sb, in float4 rgba, bool mixed)
        {
            if (mixed)
            {
                sb.Append(MixedValueUI.Dash);
                return;
            }

            sb.Append('#');
            AppendByte(sb, rgba.x);
            AppendByte(sb, rgba.y);
            AppendByte(sb, rgba.z);
            AppendByte(sb, rgba.w);
        }

        private static void AppendByte(StringBuilder sb, float channel)
        {
            var value = (int)math.round(math.saturate(channel) * 255f);
            sb.Append(HexDigits[(value >> 4) & 0xF]).Append(HexDigits[value & 0xF]);
        }

        private const string HexDigits = "0123456789ABCDEF";

        private static bool CornersEqual(in float4x4 value)
            => value.c0.Equals(value.c1) && value.c0.Equals(value.c2) && value.c0.Equals(value.c3);

        private static bool Has(ValueMixedMask mask, ValueMixedMask component) => (mask & component) != 0;
    }
}
