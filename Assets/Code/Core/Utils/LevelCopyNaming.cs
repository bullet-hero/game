using System.Collections.Generic;
using System.Globalization;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.Shared.Localization;

namespace BH.Core.Utils
{
    // LevelName is an IString, one value per language: each is suffixed in ITS language. The keys are
    // whole-name templates ("{0} (copy)"), not suffixes: a leading space does not survive YAML -> table.
    public static class LevelCopyNaming
    {
        /// <summary> "{0} (copy)" - the whole name, not the suffix. </summary>
        public const string SuffixKey = "level_copy_suffix";

        /// <summary> "{0} (copy {1})", for the second copy onward. </summary>
        public const string NumberedSuffixKey = "level_copy_suffix-numbered";

        /// <summary> Names a copy, suffixing every language the name carries. </summary>
        public static IString Apply(IString name, ILocalizedText text, int number)
        {
            if (name == null) return null;

            if (name is StringLocalized localized && localized.Strings != null)
            {
                var strings = new List<StringLanguage>(localized.Strings.Count);

                foreach (var language in localized.Strings)
                {
                    if (language == null) continue;

                    strings.Add(new StringLanguage(language.LanguageCode,
                        Format(Template(text, language.LanguageCode, number), language.Value, number)));
                }

                return new StringLocalized(strings);
            }

            var value = name as StringValue;
            return new StringValue
            {
                Value = Format(Template(text, null, number), value?.Value, number),
            };
        }

        // First free number, like LevelBackupService.ResolveFreeBaseName but over NAMES: a clash is a
        // nuisance, not a failure, so the scan gives up rather than minting a guid.

        /// <summary> The first copy number whose name nobody is using yet. </summary>
        public static int ResolveFreeNumber(string sourceName, ILocalizedText text,
            ICollection<string> takenNames)
        {
            if (takenNames == null || takenNames.Count == 0) return 1;

            for (var number = 1; number < MaxScannedCopies; number++)
            {
                var candidate = Format(Template(text, null, number), sourceName, number);
                if (!takenNames.Contains(candidate)) return number;
            }

            return MaxScannedCopies;
        }

        private const int MaxScannedCopies = 100;

        // The template of the language being suffixed, falling back to the one on screen. A level
        // may carry a language the game does not ship, and a shipped language's table may not be
        // loaded - both come back as a miss, and the current locale is always loaded.
        private static string Template(ILocalizedText text, string languageCode, int number)
        {
            var key = number > 1 ? NumberedSuffixKey : SuffixKey;

            if (text == null) return Fallback(number);

            if (languageCode != null && text.TryGetTemplate(key, languageCode, out var localized))
                return localized;

            // TryGetTemplate, never TryGet: the entry is Smart, and resolving it with no arguments
            // turns "{0} (copy)" into " (copy)" - which is what every copy used to be called.
            return text.TryGetTemplate(key, null, out var current) ? current : Fallback(number);
        }

        // Used when nothing resolves at all - a name is still better than an empty label, and this
        // is the shape both entries have.
        private static string Fallback(int number) => number > 1 ? "{0} (copy {1})" : "{0} (copy)";

        // The SOURCE name is trimmed, not the result: StringLanguage.Value is capped (MaxGameString) and
        // cutting the composed string could slice a surrogate pair.
        public static string Format(string template, string sourceName, int number)
        {
            var name = sourceName ?? string.Empty;
            var numberText = number.ToString(CultureInfo.InvariantCulture);

            var overhead = string.Format(template, string.Empty, numberText).Length;
            var room = ValueRules.MaxGameString - overhead;

            if (room < 0) room = 0;
            if (name.Length > room) name = Trim(name, room);

            return string.Format(template, name, numberText);
        }

        // char.IsHighSurrogate rather than a bare Substring: a name ending in an emoji would
        // otherwise keep the first half of it, which is not a character at all.
        private static string Trim(string name, int length)
        {
            if (length <= 0) return string.Empty;
            if (length < name.Length && char.IsHighSurrogate(name[length - 1])) length--;

            return name[..length];
        }
    }
}