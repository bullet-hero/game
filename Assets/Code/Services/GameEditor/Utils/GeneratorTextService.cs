using System.Text;
using BH.SDK.Generators;
using BH.Services.Shared.Localization;

namespace BH.Services.GameEditor.Utils
{
    // A generator names itself and its fields with stable snake_case keys and never spells out a
    // display string - which is what let the table arrive later and change only this file. It now
    // RESOLVES those keys, and humanizing them is the fallback rather than the answer: a generator
    // added today shows "Bullet Wave" from its key alone until someone writes an entry, instead of
    // showing nothing or a raw key.
    //
    // ILocalizedText is passed IN rather than held, so these stay pure functions of (key, table) -
    // there is no state here worth a service, and the callers are DI-constructed views that already
    // have the dependency.
    //
    // FIELD labels are deliberately NOT localized. Every generator's parameters would be hundreds of
    // keys for text that camelCase already spells ("RadiusStart" -> "Radius Start"), and that is a
    // decision recorded in docs/issues/LOCALIZATION_HISTORY.md, not an oversight.
    //
    // A class name is deliberately never shown. RadialGenerator and gen_geometry_radial are two
    // different names for one thing, and only the key survives a rename.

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