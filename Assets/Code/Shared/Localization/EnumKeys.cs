using System;
using System.Text;

namespace BH.Shared.Localization
{
    // Key = `enum_<type>_<value>` in kebab-case, derived so a new enum member appears in the UI by
    // existing. Renaming a member renames its key. Docs/Issues/LOCALIZATION_HISTORY.md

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

        /// <summary> "PingPong" -> "ping-pong", "T32" -> "t32", "MSAA" -> "msaa",
        /// "CC_BY_NC_4_0" -> "cc-by-nc-4-0". </summary>
        public static string ToKebabCase(string name)
        {
            if (string.IsNullOrEmpty(name)) return string.Empty;

            var builder = new StringBuilder(name.Length + 4);
            for (var i = 0; i < name.Length; i++)
            {
                var symbol = name[i];

                // An underscore in a member name is a word break and becomes a hyphen: `_` is the key
                // grammar's SEGMENT separator, so it would read as extra segments and be rejected.
                if (symbol == '_')
                {
                    if (builder.Length > 0 && builder[^1] != '-') builder.Append('-');
                    continue;
                }

                // A boundary is a capital after a lower-case letter or digit ("PingPong", "Msaa2x"), or the
                // last capital of a run before a lower-case one ("MSAAMode" -> "msaa-mode").
                if (i > 0 && char.IsUpper(symbol) && builder.Length > 0 && builder[^1] != '-')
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