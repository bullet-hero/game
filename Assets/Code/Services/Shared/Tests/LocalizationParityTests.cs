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
    // Every translated value against its English one: placeholders as a SET of names, tags as a set of kinds,
    // only the game's own link targets; an EMPTY value is skipped.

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