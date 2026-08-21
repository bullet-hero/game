using System.Text;
using BH.SDK.Generators;

namespace BH.Services.GameEditor.Utils
{
    // Unity Localization isn't wired into this project yet (EditorView still carries its own
    // "// TODO translate"), so this humanizes the key instead of looking it up. That indirection is
    // the point: a generator names itself and its fields with stable snake_case keys and never
    // spells out a display string, so switching to a real localization table later changes only the
    // two methods here, not any generator.
    //
    // A class name is deliberately never shown. RadialGenerator and gen_radial are two different
    // names for one thing, and only the key survives a rename.

    /// <summary> Turns a generator's NameKey / field key into the text a form shows. </summary>
    public static class GeneratorTextService
    {
        // A hint key is the generator's OWN key with one prefix in front of it, and that is the whole
        // mechanism: the key lives in code, the text lives in the string table, and a generator added
        // later gets a hint by existing rather than by anyone remembering to register it. The same
        // rule covers a form section, since a section key is already snake_case too.
        //
        // "gen_bullet_wave" -> "hint_gen_bullet_wave", which satisfies the project's key grammar
        // (>= 3 segments, single underscores, lower case) without any rewriting.

        /// <summary> The localization key of a generator's own hint. </summary>
        public static string HintKey(IGenerator generator) => HintPrefix + generator.NameKey;

        /// <summary> The localization key of a form section's hint. </summary>
        public static string SectionHintKey(string sectionKey) => HintPrefix + sectionKey;

        private const string HintPrefix = "hint_";

        /// <summary> "gen_bullet_wave" -> "Bullet Wave", "mod_stagger" -> "Stagger". The kind
        /// prefix is dropped: the UI already groups by kind, so repeating it in every row is noise. </summary>
        public static string GeneratorLabel(IGenerator generator) => Humanize(StripKindPrefix(generator.NameKey));

        /// <summary> The label for one parameter field. An explicit Hints.Labels entry wins;
        /// otherwise the field's own name is humanized ("RadiusStart" -> "Radius Start"). </summary>
        public static string FieldLabel(IGenerator generator, string field)
        {
            if (generator.Hints.TryGetLabel(field, out var label) && !string.IsNullOrEmpty(label))
                return Humanize(label);

            return SplitCamelCase(field);
        }

        /// <summary> The header of one form section: "gen_section_main" -> "Main". Section keys are
        /// SDK-wide rather than per-generator, so the "gen_section_" prefix carries no information a
        /// header needs. </summary>
        public static string SectionLabel(string sectionKey)
            => Humanize(sectionKey != null && sectionKey.StartsWith("gen_section_")
                ? sectionKey.Substring("gen_section_".Length)
                : sectionKey);

        /// <summary> The full key of one field, "{NameKey}_{field}" in snake_case - never stored by
        /// hand, and what a localization table will be keyed by once there is one. </summary>
        public static string FieldKey(IGenerator generator, string field)
            => $"{generator.NameKey}_{ToSnakeCase(field)}";

        /// <summary> "gen_bullet_wave" -> "Bullet Wave". </summary>
        public static string Humanize(string key)
        {
            if (string.IsNullOrEmpty(key)) return string.Empty;

            var builder = new StringBuilder(key.Length);
            var capitalize = true;
            foreach (var symbol in key)
            {
                if (symbol == '_')
                {
                    builder.Append(' ');
                    capitalize = true;
                    continue;
                }
                builder.Append(capitalize ? char.ToUpperInvariant(symbol) : symbol);
                capitalize = false;
            }
            return builder.ToString();
        }

        private static string StripKindPrefix(string nameKey)
        {
            if (nameKey.StartsWith("gen_level_")) return nameKey.Substring("gen_level_".Length);
            if (nameKey.StartsWith("gen_")) return nameKey.Substring("gen_".Length);
            if (nameKey.StartsWith("mod_")) return nameKey.Substring("mod_".Length);
            return nameKey;
        }

        private static string SplitCamelCase(string name)
        {
            if (string.IsNullOrEmpty(name)) return string.Empty;

            var builder = new StringBuilder(name.Length + 4);
            builder.Append(char.ToUpperInvariant(name[0]));
            for (var i = 1; i < name.Length; i++)
            {
                var symbol = name[i];
                if (char.IsUpper(symbol) && !char.IsUpper(name[i - 1])) builder.Append(' ');
                builder.Append(symbol);
            }
            return builder.ToString();
        }

        private static string ToSnakeCase(string name)
        {
            if (string.IsNullOrEmpty(name)) return string.Empty;

            var builder = new StringBuilder(name.Length + 4);
            for (var i = 0; i < name.Length; i++)
            {
                var symbol = name[i];
                if (char.IsUpper(symbol))
                {
                    if (i > 0) builder.Append('_');
                    builder.Append(char.ToLowerInvariant(symbol));
                    continue;
                }
                builder.Append(symbol);
            }
            return builder.ToString();
        }
    }
}
