using System;
using BH.SDK.Serialization.Serializers;

namespace BH.Core.Utils
{
    // The display half of SerializationType, in one place because every screen that offers the choice
    // used to spell it out itself: six .uxml files carried a hardcoded choices="Json,Bson" list and
    // five call sites parsed it back with `value == "Bson" ? Bson : Json`. That ternary reads any
    // third member of the enum as Json, silently - which is exactly what adding JsonPretty would have
    // done to all five.
    //
    // Choices is ordered BY ENUM VALUE, not alphabetically or by preference, because every consumer
    // here maps through DropdownField.index (the convention SettingsValues already follows for
    // FramerateTarget and every other enum dropdown). A .uxml authoring its own choices list must
    // repeat this order exactly.
    public static class SerializationModeUtils
    {
        /// <summary> Display names, index-aligned with the SerializationType values themselves. </summary>
        public static readonly string[] Choices = { "Json", "Bson", "Json Pretty" };

        public static string GetDisplayName(SerializationType type) => Choices[ToIndex(type)];

        public static int ToIndex(SerializationType type)
        {
            return type switch
            {
                SerializationType.Json => 0,
                SerializationType.Bson => 1,
                SerializationType.JsonPretty => 2,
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
                1 => SerializationType.Bson,
                2 => SerializationType.JsonPretty,
                _ => SerializationType.Json
            };
        }
    }
}
