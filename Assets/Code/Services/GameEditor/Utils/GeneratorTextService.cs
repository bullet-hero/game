using System.Text;
using BH.SDK.Generators;
using BH.Shared.Localization;

namespace BH.Services.GameEditor.Utils
{
    // Generators name themselves and their fields with stable snake_case keys; this RESOLVES them, humanizing
    // is the fallback. ILocalizedText is passed IN so these stay pure. FIELD labels are NOT localized
    // (LOCALIZATION_HISTORY.md) and a class name is never shown: only the key survives a rename.

    /// <summary> Turns a generator's NameKey / field key into the text a form shows. </summary>
    public static class GeneratorTextService
    {
        // A hint key is the generator's own key with one prefix ("gen_bullet_wave" -> "hint_gen_bullet_wave",
        // which satisfies the key grammar), so a new generator gets a hint by existing. Sections follow the
        // rule.

        /// <summary> The localization key of a generator's own hint. </summary>
        public static string HintKey(IGenerator generator) => HintPrefix + generator.NameKey;

        /// <summary> The localization key of a form section's hint. </summary>
        public static string SectionHintKey(string sectionKey) => HintPrefix + sectionKey;

        private const string HintPrefix = "hint_";

        /// <summary> A generator's name from the table, falling back to its key humanized -
        /// "gen_bullet_wave" -> "Bullet Wave". The kind prefix is dropped from the fallback: the UI
        /// already groups by kind, so repeating it in every row is noise. </summary>
        public static string GeneratorLabel(IGenerator generator, ILocalizedText text)
            => text.GetOr(generator.NameKey, Humanize(StripKindPrefix(generator.NameKey)));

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
        public static string SectionLabel(string sectionKey, ILocalizedText text)
            => text.GetOr(sectionKey, Humanize(sectionKey != null && sectionKey.StartsWith("gen_section_")
                ? sectionKey.Substring("gen_section_".Length)
                : sectionKey));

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