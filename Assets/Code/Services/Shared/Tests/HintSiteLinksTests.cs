using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using BH.Services.Editor.Localization;
using BH.Services.Shared.Build;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    // A hint that goes deeper links to a page of the public docs by URL, and the page lives in
    // another repo (DocsPublic, a submodule). Nothing else notices when that page is renamed or
    // removed - the hint keeps its link and the player gets a 404. This test maps every site link in
    // the table back to the markdown file that publishes it, so a DocsPublic rename fails here first.
    //
    // THE ROUTING RULE IS THE SITE'S, restated: the language is the first segment, and every other
    // segment is a directory or file name under `DocsPublic/<lang>/` with its `N_` ordering prefix
    // stripped (`2_editor/1_basics/1_what-is-a-level.md` -> `docs/editor/basics/what-is-a-level`). A
    // route ending on a directory is that directory's `index.md`. If the frontend ever changes the
    // rule, this is the copy to change with it.
    //
    // A UI language can ship before the site has a single page in it (`zh` did): with no
    // `DocsPublic/<lang>/` folder there is no route to link into, so such a value links to the
    // English page. Once the folder exists the value's own language is required again.

    [TestFixture]
    public class HintSiteLinksTests
    {
        private const string DocsRoot = "DocsPublic";
        private const string FallbackSiteLanguage = "en";

        private static readonly Regex SiteLink = new(
            @"<link=""" + Regex.Escape(SiteLinks.Base) + @"(?<route>[^""]*)""", RegexOptions.Compiled);

        private static readonly Regex OrderPrefix = new(@"^\d+_", RegexOptions.Compiled);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EverySiteLink_ResolvesToADocsPublicPage()
        {
            Assert.IsTrue(Directory.Exists(DocsRoot), "DocsPublic submodule is not checked out");

            var collection = LocalizationTable.Find();
            Assert.IsNotNull(collection, "The Strings table collection was not found.");

            var broken = new List<string>();
            var checkedLinks = 0;

            foreach (var shared in collection.SharedData.Entries)
            {
                if (string.IsNullOrEmpty(shared.Key)) continue;

                foreach (var table in collection.StringTables)
                {
                    var entry = table.GetEntry(shared.Id);
                    if (entry == null || string.IsNullOrEmpty(entry.Value)) continue;

                    var locale = table.LocaleIdentifier.Code;
                    foreach (Match match in SiteLink.Matches(entry.Value))
                    {
                        checkedLinks++;
                        var route = match.Groups["route"].Value;
                        if (!TryResolve(route, locale, out var reason))
                            broken.Add($"{shared.Key} [{locale}] -> {SiteLinks.Base}{route}: {reason}");
                    }
                }
            }

            broken.Sort(System.StringComparer.Ordinal);
            CollectionAssert.IsEmpty(broken,
                $"{broken.Count} of {checkedLinks} site links in the table point at no DocsPublic page.");
        }

        /// <summary> Maps a route (the part after the site's base) to a file under DocsPublic,
        /// and checks its language segment is the value's own locale - or English, for a locale the
        /// site has no folder for. </summary>
        private static bool TryResolve(string route, string locale, out string reason)
        {
            var siteLanguage = Directory.Exists(Path.Combine(DocsRoot, locale)) ? locale : FallbackSiteLanguage;

            var end = route.IndexOfAny(new[] { '#', '?' });
            if (end >= 0) route = route[..end];

            var segments = route.Trim('/').Split('/');
            if (segments.Length == 0 || segments[0].Length == 0)
            {
                reason = "no language segment";
                return false;
            }

            if (segments[0] != siteLanguage)
            {
                reason = $"language segment '{segments[0]}' in a '{locale}' value, expected '{siteLanguage}'";
                return false;
            }

            var directory = Path.Combine(DocsRoot, segments[0]);
            if (!Directory.Exists(directory))
            {
                reason = $"no {directory}";
                return false;
            }

            for (var i = 1; i < segments.Length; i++)
            {
                var last = i == segments.Length - 1;
                var nextDirectory = FindEntry(Directory.GetDirectories(directory), segments[i], string.Empty);

                if (last)
                {
                    var file = FindEntry(Directory.GetFiles(directory, "*.md"), segments[i], ".md");
                    if (file != null)
                    {
                        reason = null;
                        return true;
                    }

                    if (nextDirectory != null && File.Exists(Path.Combine(nextDirectory, "index.md")))
                    {
                        reason = null;
                        return true;
                    }

                    reason = $"no page '{segments[i]}' in {directory}";
                    return false;
                }

                if (nextDirectory == null)
                {
                    reason = $"no directory '{segments[i]}' in {directory}";
                    return false;
                }

                directory = nextDirectory;
            }

            // The route was the language alone: the site's home for it.
            reason = null;
            return true;
        }

        private static string FindEntry(string[] paths, string segment, string extension)
        {
            foreach (var path in paths)
            {
                var name = Path.GetFileName(path);
                if (OrderPrefix.Replace(name, string.Empty) == segment + extension) return path;
            }

            return null;
        }
    }
}