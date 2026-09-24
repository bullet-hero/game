using System.Globalization;
using BH.Services.Shared.Utils;
using UnityEngine;

namespace BH.Services.Shared.UI
{
    // TEXT IN, TEXT OUT, because that is what the input window holds while the author is typing -
    // parsing to a number and back on every keystroke would round `0.10` to `0.1` under the caret.
    //
    // A COMMA IS A DECIMAL POINT here. The soft keyboard's decimal key is the platform's own and
    // types whatever the device's locale says, while `level.json` holds invariant numbers - so a
    // comma is accepted on the way in and never produced on the way out. Everything else about the
    // parse is invariant for the same reason.

    /// <summary> Parsing, stepping and sign-flipping for the values the input window edits. </summary>
    public static class FieldInputNumbers
    {
        /// <summary> Parses a float the way this project stores one, accepting a locale comma. </summary>
        public static bool TryParseFloat(string text, out float value)
        {
            value = 0f;
            if (string.IsNullOrWhiteSpace(text)) return false;

            return float.TryParse(text.Replace(',', '.'), NumberStyles.Float,
                CultureInfo.InvariantCulture, out value);
        }

        /// <summary> Parses a whole number. A fractional text is truncated rather than refused -
        /// a decimal key exists on the numeric keyboard whether the field wanted one or not. </summary>
        public static bool TryParseInt(string text, out int value)
        {
            value = 0;
            if (string.IsNullOrWhiteSpace(text)) return false;

            if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
                return true;

            if (!TryParseFloat(text, out var real)) return false;

            value = Mathf.RoundToInt(real);
            return true;
        }

        /// <summary> Flips the sign of a numeric text. False when it is not a number. This is the
        /// ONLY way to enter a negative value on Android, whose numeric layouts have no minus. </summary>
        public static bool TryNegate(string text, FieldInputKind kind, out string result)
        {
            result = text;

            if (kind == FieldInputKind.Integer)
            {
                if (!TryParseInt(text, out var whole)) return false;

                result = (-whole).ToString(CultureInfo.InvariantCulture);
                return true;
            }

            if (!TryParseFloat(text, out var value)) return false;

            result = Format(-value);
            return true;
        }

        /// <summary> Moves a numeric text one step in either direction. </summary>
        public static bool TryStep(string text, FieldInputKind kind, int direction, out string result)
        {
            result = text;
            if (direction == 0) return false;

            if (kind == FieldInputKind.Integer)
            {
                if (!TryParseInt(text, out var whole)) return false;

                result = (whole + direction).ToString(CultureInfo.InvariantCulture);
                return true;
            }

            if (!TryParseFloat(text, out var value)) return false;

            var step = DecimalStep(value);

            // Rounded to the step's own magnitude, or 0.1 + 0.2 lands in the field as 0.30000001.
            result = Format(UIUtils.RoundBasedOnMinimumDifference(value + step * direction, step));
            return true;
        }

        /// <summary> How much one press of the step button moves a decimal value. Scaled by
        /// magnitude, so a frame time and a scale of 0.4 both step by something usable. </summary>
        public static float DecimalStep(float value)
        {
            var magnitude = Mathf.Abs(value);

            if (magnitude < 10f) return 0.1f;
            if (magnitude < 100f) return 1f;

            return 10f;
        }

        // A NUMERIC KEYBOARD IS A REQUEST, NOT A GUARANTEE: a hardware keyboard, the Device Simulator
        // and a third-party soft keyboard all type letters into a field that asked for a NumberPad. So
        // what the window holds is filtered here, keystroke by keystroke, rather than refused at Done -
        // where a letter would only have surfaced as a commit that silently did nothing.

        /// <summary> Drops every character a value of this kind cannot contain: digits and a minus for
        /// an integer, plus both decimal separators for a decimal. Text passes through untouched. </summary>
        public static string Sanitize(string text, FieldInputKind kind)
        {
            if (kind == FieldInputKind.Text || string.IsNullOrEmpty(text)) return text;

            var decimals = kind == FieldInputKind.Decimal;

            var keep = 0;
            foreach (var c in text)
                if (IsAllowed(c, decimals)) keep++;

            if (keep == text.Length) return text;

            var result = new char[keep];
            var i = 0;
            foreach (var c in text)
                if (IsAllowed(c, decimals)) result[i++] = c;

            return new string(result);
        }

        private static bool IsAllowed(char c, bool decimals)
            => c is >= '0' and <= '9' or '-' || (decimals && c is '.' or ',');

        /// <summary> Formats a number the way the field stores it - invariant, no exponent. </summary>
        public static string Format(float value) => value.ToString("0.#####", CultureInfo.InvariantCulture);
    }
}
