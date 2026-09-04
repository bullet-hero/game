using UnityEngine;

namespace BH.Services.Shared.UI
{
    // WHICH SOFT KEYBOARD A FIELD DESERVES, answered in one place because until now it was answered
    // nowhere: `keyboardType` was never set on any field in this project, so every numeric field on
    // a phone opened a full QWERTY and the author hunted for the digits.
    //
    // The sign button is the part worth writing down. Android's numeric layouts - `NumberPad` and
    // `DecimalPad` both - ship NO MINUS KEY, and most of this project's numeric fields accept
    // negative values (a position, an offset, a rotation). So the `+/-` button in the input window is
    // the only way to enter one, which makes it a functional control rather than a convenience, and
    // it is asked for here rather than inferred at the window, where "it is a number" and "it can be
    // negative" would drift apart.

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
