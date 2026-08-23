using System.Collections.Generic;
using System.Text.RegularExpressions;
using BH.Services.Editor.Localization;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    // The house style over the VALUES, where `LocalizationTableTests` covers the keys.
    // `Assets/Addressables/TEXT-STYLE.md` is the rule book and this is its lock - every rule here
    // is one that shipped to a player at least once before it was written down.
    //
    // It reads the table rather than the CSV, because the table is what the game loads and the CSV
    // is one authoring surface of three. A value that is only wrong in the file is a sync problem,
    // and `sheet_sync.py diff` is what finds those.
    //
    // What is deliberately NOT asserted: wording, length, and whether a paragraph carries the right
    // label. Those are editorial and belong to a reader, the same call `Audit Terms` makes about a
    // retired spelling.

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
        // governs the guide's own prose, not a document quoted inside it.
        private static readonly HashSet<string> QuotedDocuments = new()
        {
            "guide_licensing_permission-letter_body",
            "hint_editor-settings_artist-permission_body",
        };

        private const string GuidePrefix = "guide_";
        private const string SummarySuffix = "_summary";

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

                if (QuotedDocuments.Contains(key)) continue;

                foreach (var line in value.Split('\n'))
                {
                    var trimmed = line.TrimEnd();
                    if (trimmed.Length == 0) continue;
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

        // A summary is drawn as one line inside a list row, where a colour fights the row's own
        // styling and a link is not clickable. Markup there is invisible at best.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void NoGuideSummary_CarriesMarkup()
        {
            var offenders = new List<string>();

            foreach (var (key, locale, value) in Values())
            {
                if (!key.StartsWith(GuidePrefix) || !key.EndsWith(SummarySuffix)) continue;
                if (value.IndexOf('<') < 0) continue;

                offenders.Add($"{key} [{locale}]");
            }

            offenders.Sort(System.StringComparer.Ordinal);
            CollectionAssert.IsEmpty(offenders,
                "Guide summaries must be plain text, see Assets/Addressables/TEXT-STYLE.md, section 7.");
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
