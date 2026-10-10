using System;
using BH.SDK.Serialization.Serializers;

namespace BH.Core.Utils
{
    // Choices is ordered BY ENUM VALUE (consumers map through DropdownField.index; a .uxml list must repeat
    // it). The index is not the enum's number (Bson was 1, Blob is 3, 1 is never reissued): order is the
    // promise.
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
