using System;
using System.Text;

namespace BH.Services.Shared.Localization
{
    // An enum value shown in a dropdown had no key anywhere, because Enum.GetNames WAS the display
    // text. Deriving the key from the type and the member instead of writing one per value keeps
    // that property - a value added to an enum appears in the UI by existing - while making the text
    // translatable. The cost is that renaming a member renames its key; that is the same trade the
    // rest of the project's derived keys make (a generator's hint key is its NameKey with a prefix).
    //
    // The shape is `enum_<type>_<value>` in kebab-case, which satisfies the project's grammar
    // (>= 3 segments, single underscores, lower case) for every CLR identifier without rewriting:
    // CurveWrapMode.PingPong -> "enum_curve-wrap-mode_ping-pong".

    /// <summary> Derives the localization key of one enum value. Pure - no table, no Unity types. </summary>
    public static class EnumKeys
    {
        public const string Scope = "enum";

        /// <summary> The key of <paramref name="value"/>, e.g. "enum_curve-wrap-mode_ping-pong". </summary>
        public static string Key<TEnum>(TEnum value) where TEnum : struct, Enum
            => $"{Scope}_{ToKebabCase(typeof(TEnum).Name)}_{ToKebabCase(value.ToString())}";

        /// <summary> The key of the value named <paramref name="member"/> on <paramref name="type"/>,
        /// for a call site holding the enum type only as a <see cref="Type"/>. </summary>
        public static string Key(Type type, string member)
            => $"{Scope}_{ToKebabCase(type.Name)}_{ToKebabCase(member)}";

        /// <summary> "PingPong" -> "ping-pong", "T32" -> "t32", "MSAA" -> "msaa". </summary>
        public static string ToKebabCase(string name)
        {
            if (string.IsNullOrEmpty(name)) return string.Empty;

            var builder = new StringBuilder(name.Length + 4);
            for (var i = 0; i < name.Length; i++)
            {
                var symbol = name[i];

                // A boundary is a capital that follows a lower-case letter or a digit ("PingPong",
                // "Msaa2x"), or the last capital of a run that is followed by a lower-case one
                // ("MSAAMode" -> "msaa-mode"). An acronym therefore stays one segment instead of
                // becoming one segment per letter.
                if (i > 0 && char.IsUpper(symbol))
                {
                    var previous = name[i - 1];
                    var startsWord = !char.IsUpper(previous) ||
                                     (i + 1 < name.Length && char.IsLower(name[i + 1]));
                    if (startsWord) builder.Append('-');
                }

                builder.Append(char.ToLowerInvariant(symbol));
            }
            return builder.ToString();
        }
    }
}
