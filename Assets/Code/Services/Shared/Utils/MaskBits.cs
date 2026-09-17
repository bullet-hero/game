using System;
using System.Text;

namespace BH.Services.Shared.Utils
{
    // THE HALF OF A MASK EDITOR THAT CAN BE TESTED. A Toggle sitting on no panel dispatches no
    // ChangeEvent, so nothing that drives real controls is reachable from EditMode - splitting the
    // arithmetic and the spelling out here is what leaves a covered half behind, the same split
    // ShapeMeshGraph and EditorInputRoles keep from the views that drive them.
    //
    // Convert.ToInt64 throughout rather than a generic math constraint: a flags enum here is backed
    // by byte, ushort or int depending on how many bits it needs, and Enum.ToObject is the one
    // conversion that answers all three without the caller saying which.

    /// <summary> Bit arithmetic over any flags enum, plus how one is spelled on screen. </summary>
    public static class MaskBits
    {
        public static bool Has<TFlags>(TFlags mask, TFlags flag) where TFlags : struct, Enum
            => (Convert.ToInt64(mask) & Convert.ToInt64(flag)) != 0;

        public static TFlags Add<TFlags>(TFlags mask, TFlags flag) where TFlags : struct, Enum
            => (TFlags)Enum.ToObject(typeof(TFlags), Convert.ToInt64(mask) | Convert.ToInt64(flag));

        public static TFlags Remove<TFlags>(TFlags mask, TFlags flag) where TFlags : struct, Enum
            => (TFlags)Enum.ToObject(typeof(TFlags), Convert.ToInt64(mask) & ~Convert.ToInt64(flag));

        // ONE DIGIT PER DECLARED FLAG, not per bit of the underlying type: a byte-backed enum with
        // five members would otherwise print three trailing zeroes that nothing can ever set, and a
        // readout nobody can change every digit of is a readout nobody reads.
        //
        // Aggregate members (the All/Objects kind, more than one bit set) are skipped for the same
        // reason - they are a name for a combination, not a column of their own.

        /// <summary> A flags value as "10101" - one digit per declared single-bit member, in
        /// declaration order, the first-declared on the left. </summary>
        public static string Format<TFlags>(TFlags mask) where TFlags : struct, Enum
        {
            var builder = new StringBuilder(8);

            foreach (TFlags flag in Enum.GetValues(typeof(TFlags)))
            {
                if (!IsSingleBit(flag)) continue;
                builder.Append(Has(mask, flag) ? '1' : '0');
            }

            return builder.ToString();
        }

        /// <summary> Whether this member names exactly one bit - what a mask editor draws a toggle
        /// for. None and every aggregate answer false. </summary>
        public static bool IsSingleBit<TFlags>(TFlags flag) where TFlags : struct, Enum
        {
            var value = Convert.ToInt64(flag);
            return value != 0 && (value & (value - 1)) == 0;
        }

        // The fallback for a member with no localization entry, and the ONLY spelling of a controls
        // mask - a dash key or a pad button is the label printed on the hardware ("South", "Space"),
        // the same word in every language and the one a player looks down at their device to check.

        /// <summary> "KeyboardMouse" to "Keyboard Mouse". </summary>
        public static string Humanize(string value)
        {
            if (string.IsNullOrEmpty(value)) return value;

            var builder = new StringBuilder(value.Length + 4);
            builder.Append(value[0]);

            for (var i = 1; i < value.Length; i++)
            {
                if (char.IsUpper(value[i]) && !char.IsUpper(value[i - 1])) builder.Append(' ');
                builder.Append(value[i]);
            }

            return builder.ToString();
        }
    }
}
