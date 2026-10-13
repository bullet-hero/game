using System.Collections.Generic;
using System.Text.RegularExpressions;
using BH.Services.Editor.Localization;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    // The house style over table VALUES (Assets/Addressables/TEXT-STYLE.md); editorial wording is not
    // asserted.

    [TestFixture]
    public class LocalizationStyleTests
    {
        // The em dash in these two is the project's own "no value" glyph rather than punctuation -
        // the table half of `MixedValueUI.Dash`.
        private static readonly HashSet<string> DashIsAMarker = new()
        {
            "settings_level-settings_shape-editor-point-index",
            "settings_level-settings_theme-editor-color-index",
        };

        // A letter meant to be pasted into an email keeps ordinary sentence punctuation. The style
        // governs the game's own prose, not a document quoted inside it.
        private static readonly HashSet<string> QuotedDocuments = new()
        {
            "hint_editor-settings_artist-permission_body",
        };

        private static readonly Regex LinkTag = new(@"<link=""(?<key>[^""]+)""", RegexOptions.Compiled);
        private static readonly Regex Entity = new(@"&[a-zA-Z]+;", RegexOptions.Compiled);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void NoValue_BreaksThePunctuationRules()
        {
            var offenders = new List<string>();

            foreach (var (key, locale, value) in Values())
            {
                if (value.IndexOf('–') >= 0 || value.IndexOf('—') >= 0)
                {
                    if (!DashIsAMarker.Contains(key))
                        offenders.Add($"{key} [{locale}] - dash, use a spaced hyphen");
                }

                if (value.IndexOf('«') >= 0 || value.IndexOf('»') >= 0)
                    offenders.Add($"{key} [{locale}] - guillemets, use straight quotes");

                if (value.IndexOf(';') >= 0 && !Entity.IsMatch(value))
                    offenders.Add($"{key} [{locale}] - semicolon");

                var cjk = IsCjk(locale);
                if (cjk && value.IndexOf('；') >= 0)
                    offenders.Add($"{key} [{locale}] - full-width semicolon");

                // Smart Format's plural rule for zh, ja and ko is Singular: it always picks the first form.
                if (cjk && value.IndexOf(":plural:", System.StringComparison.Ordinal) >= 0)
                    offenders.Add($"{key} [{locale}] - plural formatter, write a plain placeholder");

                if (IsFrench(locale))
                    CheckFrench(offenders, key, locale, value);

                if (QuotedDocuments.Contains(key)) continue;

                foreach (var line in value.Split('\n'))
                {
                    var trimmed = line.TrimEnd();
                    if (trimmed.Length == 0) continue;

                    if (cjk && trimmed.EndsWith("。"))
                        offenders.Add($"{key} [{locale}] - line closes with a full stop: '{Tail(trimmed)}'");

                    if (trimmed.EndsWith("...")) continue;
                    if (!trimmed.EndsWith(".")) continue;

                    // An abbreviation is not a closing full stop.
                    if (trimmed.Length >= 4 && trimmed[^2] == '.') continue;

                    offenders.Add($"{key} [{locale}] - line closes with a full stop: '{Tail(trimmed)}'");
                }
            }

            offenders.Sort(System.StringComparer.Ordinal);
            CollectionAssert.IsEmpty(offenders,
                "Values breaking Assets/Addressables/TEXT-STYLE.md, section 1.");
        }

        // Rich text is unforgiving in one direction only: an unknown or unbalanced tag is swallowed
        // silently, so the defect is invisible text rather than a visible error.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void EveryRichTextTag_IsBalancedAndEveryLinkResolves()
        {
            var collection = LocalizationTable.Find();
            Assert.IsNotNull(collection, "The string table collection did not resolve.");
            var present = LocalizationTable.Keys(collection);

            var offenders = new List<string>();

            foreach (var (key, locale, value) in Values())
            {
                AssertBalanced(offenders, key, locale, value, "<b>", "</b>");
                AssertBalanced(offenders, key, locale, value, "<i>", "</i>");
                AssertBalanced(offenders, key, locale, value, "<color=", "</color>");
                AssertBalanced(offenders, key, locale, value, "<link=", "</link>");

                if (Entity.IsMatch(value))
                    offenders.Add($"{key} [{locale}] - an XML entity reaches the screen literally");

                foreach (Match match in LinkTag.Matches(value))
                {
                    var target = match.Groups["key"].Value;

                    // An ADDRESS opens in the browser and is nobody's key. It is checked for shape
                    // only - whether the site answers is not something a test can know, and a
                    // scheme-less address would be opened as a relative path by the OS.
                    if (target.StartsWith("http://") || target.StartsWith("https://")) continue;
                    if (target.Contains("://") || target.Contains("."))
                    {
                        offenders.Add($"{key} [{locale}] - link to '{target}', which is neither a "
                                      + "key nor an http(s) address");
                        continue;
                    }

                    // A link opens a WINDOW, so what has to exist is the header of the pair. A link
                    // to a section heading resolves to nothing and opens "Missing hint".
                    if (!present.Contains(target + "_header"))
                        offenders.Add($"{key} [{locale}] - link to '{target}', which has no window");
                }
            }

            offenders.Sort(System.StringComparer.Ordinal);
            CollectionAssert.IsEmpty(offenders,
                "Rich text broken, see Assets/Addressables/TEXT-STYLE.md, sections 5 and 6.");
        }

        private static void AssertBalanced(List<string> offenders, string key, string locale,
            string value, string open, string close)
        {
            var opens = Count(value, open);
            var closes = Count(value, close);
            if (opens == closes) return;

            offenders.Add($"{key} [{locale}] - {opens} '{open}' against {closes} '{close}'");
        }

        private static int Count(string value, string token)
        {
            var found = 0;
            var at = value.IndexOf(token, System.StringComparison.Ordinal);
            while (at >= 0)
            {
                found++;
                at = value.IndexOf(token, at + token.Length, System.StringComparison.Ordinal);
            }

            return found;
        }

        private static string Tail(string line) => line.Length <= 48 ? line : line[^48..];

        /// <summary> `zh`, `ja`, `ko` and their variants: no plural formatter, and the ASCII rules mapped onto
        /// full-width punctuation for the two that use it (TEXT-STYLE.md, sections 8-10). </summary>
        private static bool IsCjk(string locale) =>
            locale == "zh" || locale.StartsWith("zh-", System.StringComparison.Ordinal) ||
            locale == "ja" || locale.StartsWith("ja-", System.StringComparison.Ordinal) ||
            locale == "ko" || locale.StartsWith("ko-", System.StringComparison.Ordinal);

        private static bool IsFrench(string locale) =>
            locale == "fr" || locale.StartsWith("fr-", System.StringComparison.Ordinal);

        /// <summary> `fr` (TEXT-STYLE.md, section 14): a no-break space before `?`, `!` and `:`, and the
        /// plural formatter with exactly two forms. </summary>
        private static void CheckFrench(List<string> offenders, string key, string locale, string value)
        {
            for (var i = 1; i < value.Length; i++)
            {
                var c = value[i];
                if ((c == '?' || c == '!' || c == ':') && value[i - 1] == ' ')
                    offenders.Add($"{key} [{locale}] - plain space before '{c}', use U+00A0");
            }

            // Smart Format's French rule returns 0 for n = 0 and 1, otherwise 1: a third form is never shown.
            var at = value.IndexOf(":plural:", System.StringComparison.Ordinal);
            while (at >= 0)
            {
                var forms = 1;
                var depth = 0;
                for (var i = at + ":plural:".Length; i < value.Length; i++)
                {
                    var c = value[i];
                    if (c == '{') depth++;
                    else if (c == '}' && depth-- == 0) break;
                    else if (c == '|' && depth == 0) forms++;
                }

                if (forms != 2)
                    offenders.Add($"{key} [{locale}] - plural formatter with {forms} forms, French takes two");

                at = value.IndexOf(":plural:", at + 1, System.StringComparison.Ordinal);
            }
        }

        /// <summary> Every non-empty (key, locale, value) in the table. </summary>
        private static IEnumerable<(string Key, string Locale, string Value)> Values()
        {
            var collection = LocalizationTable.Find();
            if (collection == null) yield break;

            foreach (var shared in collection.SharedData.Entries)
            {
                if (string.IsNullOrEmpty(shared.Key)) continue;

                foreach (var table in collection.StringTables)
                {
                    var entry = table.GetEntry(shared.Id);
                    if (entry == null || string.IsNullOrEmpty(entry.Value)) continue;

                    yield return (shared.Key, table.LocaleIdentifier.Code, entry.Value);
                }
            }
        }
    }
}