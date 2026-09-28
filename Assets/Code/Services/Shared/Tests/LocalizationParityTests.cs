using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using BH.Services.Editor.Localization;
using BH.Services.Shared.Build;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    // A translator edits text between the markup, never the markup itself (DocsPublic/game/README.md),
    // and every way of getting that wrong is silent in the game: a dropped </b> bolds the rest of the
    // label, a translated {0} prints literally, a changed hint link opens nothing. LocalizationStyleTests
    // checks each value on its own; this compares every translated value against its English one.
    //
    // An EMPTY value is skipped: it is a key not translated yet, which the fallback to English covers.
    // Placeholders compare as a SET of names, not a multiset: a Smart Format plural repeats its value
    // once per form ({0:plural:no keys|1 key|{} keys}) and languages have different numbers of forms,
    // so only the selectors ({0}, {1}, ...) are the contract - the anonymous {} inside a form is not.
    //
    // Two rules are deliberately looser than "identical", because ru broke the identical versions on
    // purpose: tags compare as the SET of kinds (a translation may bold one phrase more - balance is
    // LocalizationStyleTests' job), and only the game's OWN link targets are compared - a hint key
    // and a bullethero.space page. An external site may have a regional copy (vertoker.ru).

    [TestFixture]
    public class LocalizationParityTests
    {
        private const string SourceLocale = "en";
        private const int ListedProblems = 20;

        private static readonly Regex Tag = new(@"<(?<close>/?)(?<name>#|[A-Za-z]+)[^>]*>", RegexOptions.Compiled);
        private static readonly Regex Link = new(@"<link=""(?<target>[^""]*)""", RegexOptions.Compiled);
        private static readonly Regex BracketPlaceholder = new(@"\[[A-Z][A-Z0-9_]*\]", RegexOptions.Compiled);

        private static readonly Regex SiteLanguage = new(
            "^" + Regex.Escape(SiteLinks.Base) + "[^/]+", RegexOptions.Compiled);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EveryTranslation_KeepsTheRichTextTags()
        {
            AssertParity("rich-text tag kinds", value => Tag.Matches(value).Select(TagName), multiset: false);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EveryTranslation_KeepsThePlaceholders()
        {
            AssertParity("placeholders", Placeholders, multiset: false);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EveryTranslation_KeepsTheLinkTargets()
        {
            AssertParity("link targets", value => Link.Matches(value).Select(LinkTarget).Where(t => t != null),
                multiset: true);
        }

        private static string TagName(Match match) => match.Groups["close"].Value + match.Groups["name"].Value;

        /// <summary> The game's own link targets: a site link with its language segment normalized
        /// away (each language links to its own copy of the page), or a hint key as is. Null for an
        /// external site, which is not compared. </summary>
        private static string LinkTarget(Match match)
        {
            var target = match.Groups["target"].Value;
            if (target.StartsWith(SiteLinks.Base, System.StringComparison.Ordinal))
                return SiteLanguage.Replace(target, SiteLinks.Base + "*");

            return target.Contains("://") ? null : target;
        }

        /// <summary> Smart Format selectors (the name before a ':' or '}') plus [UPPER_CASE]
        /// placeholders. An anonymous {} is skipped - see the header. </summary>
        private static IEnumerable<string> Placeholders(string value)
        {
            for (var i = 0; i < value.Length; i++)
            {
                if (value[i] != '{') continue;

                var name = new StringBuilder();
                for (var j = i + 1;
                     j < value.Length && (char.IsLetterOrDigit(value[j]) || value[j] == '_' || value[j] == '.');
                     j++)
                    name.Append(value[j]);

                if (name.Length > 0) yield return "{" + name + "}";
            }

            foreach (Match match in BracketPlaceholder.Matches(value))
                yield return match.Value;
        }

        private static void AssertParity(string what, System.Func<string, IEnumerable<string>> extract, bool multiset)
        {
            Assert.IsTrue(Directory.Exists(StringsSync.Folder), "DocsPublic submodule is not checked out.");

            var source = StringsSync.ReadFile(StringsSync.PathOf(SourceLocale));
            var problems = new List<string>();

            foreach (var path in Directory.GetFiles(StringsSync.Folder, "*.yaml")
                         .OrderBy(p => p, System.StringComparer.Ordinal))
            {
                var locale = Path.GetFileNameWithoutExtension(path);
                if (locale == SourceLocale) continue;

                foreach (var (key, value) in StringsSync.ReadFile(path))
                {
                    if (string.IsNullOrEmpty(value) || !source.TryGetValue(key, out var english)) continue;

                    var expected = Normalize(extract(english), multiset);
                    var actual = Normalize(extract(value), multiset);
                    if (expected.SequenceEqual(actual)) continue;

                    problems.Add($"{key} [{locale}]: en has [{string.Join(" ", expected)}], " +
                                 $"{locale} has [{string.Join(" ", actual)}]");
                }
            }

            Assert.IsEmpty(problems,
                $"{problems.Count} translated value(s) do not keep the {what} of their English value:\n" +
                string.Join("\n", problems.Take(ListedProblems)) +
                (problems.Count > ListedProblems ? "\n..." : string.Empty));
        }

        private static List<string> Normalize(IEnumerable<string> items, bool multiset)
        {
            var list = multiset ? items.ToList() : items.Distinct().ToList();
            list.Sort(System.StringComparer.Ordinal);
            return list;
        }
    }
}