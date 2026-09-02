using System;
using BH.SDK.Serialization.Serializers;

namespace BH.Core.Utils
{
    // The display half of SerializationType, in one place because every screen that offers the choice
    // used to spell it out itself: six .uxml files carried a hardcoded choices list and five call
    // sites parsed it back with `value == "Bson" ? Bson : Json`. That ternary reads any third member
    // of the enum as Json, silently - which is exactly what a third member did to all five.
    //
    // Choices is ordered BY ENUM VALUE, not alphabetically or by preference, because every consumer
    // here maps through DropdownField.index (the convention SettingsValues already follows for
    // FramerateTarget and every other enum dropdown). A .uxml authoring its own choices list must
    // repeat this order exactly.
    //
    // THE INDEX IS NO LONGER THE ENUM'S OWN NUMBER, and that is the price of retiring a member
    // rather than reusing its slot: Bson was 1, Blob is 3, and 1 is never reissued so that an old
    // settings file holding it lands on an undefined value RuleEnumValid repairs, instead of
    // silently meaning something new. Order is what this class promises; equality was a
    // coincidence of the numbers happening to be 0, 1, 2.
    public static class SerializationModeUtils
    {
        /// <summary> Display names, in the enum's own order. </summary>
        public static readonly string[] Choices = { "Json", "Blob" };

        public static string GetDisplayName(SerializationType type) => Choices[ToIndex(type)];

        public static int ToIndex(SerializationType type)
        {
            return type switch
            {
                SerializationType.Json => 0,
                SerializationType.Blob => 1,
                _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
            };
        }

        /// <summary> Out-of-range index resolves to Json rather than throwing - a dropdown with no
        /// selection reports -1, and the default format is the right answer for it. </summary>
        public static SerializationType FromIndex(int index)
        {
            return index switch
            {
                0 => SerializationType.Json,
                1 => SerializationType.Blob,
                _ => SerializationType.Json
            };
        }
    }
}
