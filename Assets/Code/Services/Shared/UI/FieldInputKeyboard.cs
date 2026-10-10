using UnityEngine;

namespace BH.Services.Shared.UI
{
    // Which soft keyboard a field deserves, answered in one place. The sign button is functional: Android's
    // NumberPad and DecimalPad ship NO MINUS KEY. Docs/Issues/TEXT_INPUT_HISTORY.md

    /// <summary> What kind of value a field holds, as far as a soft keyboard is concerned. </summary>
    public enum FieldInputKind : byte
    {
        /// <summary> Free text - a name, a search query, a path. </summary>
        Text,

        /// <summary> A whole number - a frame, a count, a layer. </summary>
        Integer,

        /// <summary> A number with a fractional part. </summary>
        Decimal,
    }

    /// <summary> Maps a field's kind to the soft keyboard it should open. </summary>
    public static class FieldInputKeyboard
    {
        /// <summary> The keyboard layout the device should show for this kind of value. </summary>
        public static TouchScreenKeyboardType Resolve(FieldInputKind kind) => kind switch
        {
            FieldInputKind.Integer => TouchScreenKeyboardType.NumberPad,
            FieldInputKind.Decimal => TouchScreenKeyboardType.DecimalPad,
            _ => TouchScreenKeyboardType.Default,
        };

        /// <summary> Whether the input window must offer its own sign button - see the header. </summary>
        public static bool NeedsSignButton(FieldInputKind kind) => kind != FieldInputKind.Text;
    }
}
