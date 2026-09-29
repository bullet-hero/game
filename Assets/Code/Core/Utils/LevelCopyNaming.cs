using System.Collections.Generic;
using System.Globalization;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.Shared.Localization;

namespace BH.Core.Utils
{
    // NAMING A COPY, and the whole difficulty is that a level's name is not a string: LevelMeta
    // .LevelName is an IString, either one value or one value PER LANGUAGE. A copy has to suffix
    // each of those in its own language, or a player running the game in English turns a Russian
    // name into "Моё имя (copy)" - the name is the level's, not the reader's.
    //
    // THE KEYS ARE WHOLE-NAME TEMPLATES, not suffixes, and that is not cosmetic. A value of
    // " (copy)" begins with a space, and it would travel the public YAML -> the string table ->
    // back, through translators' editors; nothing along that route promises to preserve a leading space. Inside
    // "{0} (copy)" the space is interior and cannot be trimmed by anything.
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

        // FIRST FREE NUMBER, the same shape LevelBackupService.ResolveFreeBaseName uses for its
        // files - but over NAMES rather than paths, so a collision is a nuisance rather than a
        // failure. Which is why the scan gives up rather than minting a guid: two levels may share
        // a name, and a name is not what finds a level.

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

        // THE SOURCE NAME IS TRIMMED, NOT THE RESULT. StringLanguage.Value carries
        // [RuleStringMax(MaxGameString)], so a name already at the limit would produce a copy that
        // fails validation - but cutting the COMPOSED string could also slice a surrogate pair in
        // half and leave half a character at the end. Trimming the input leaves the suffix intact.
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