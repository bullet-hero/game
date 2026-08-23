using System.Collections.Generic;
using BH.Services.GameEditor.Models;
using BH.Shared.Utils;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    // The catalog is a hand-written list, which is the whole point of it - and the price of writing
    // a list by hand is that a typo in it is invisible until someone opens that row and reads its
    // own key back at them. These tests are what makes the typo loud instead.
    //
    // What they deliberately do NOT check is that the entries exist: that is
    // LocalizationTableTests' job, it needs the string table, and it already covers every key
    // declared in code.

    public class GuideCatalogTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void EverySection_HasArticles()
        {
            foreach (var section in GuideCatalog.Sections)
            {
                Assert.IsNotNull(section.Articles, section.TitleKey);
                Assert.IsNotEmpty(section.Articles, section.TitleKey);
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void EveryKey_MatchesTheGrammarAndCarriesTheGuideScope()
        {
            foreach (var section in GuideCatalog.Sections)
            {
                AssertKey(section.TitleKey);
                foreach (var article in section.Articles)
                {
                    AssertKey(article.Key);
                    AssertKey(article.HeaderKey);
                    AssertKey(article.SummaryKey);
                }
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void NoArticle_IsListedTwice()
        {
            var seen = new HashSet<string>();
            foreach (var section in GuideCatalog.Sections)
                foreach (var article in section.Articles)
                    Assert.IsTrue(seen.Add(article.Key), $"'{article.Key}' is listed twice");
        }

        private static void AssertKey(string key)
        {
            Assert.IsTrue(key.StartsWith(GuideCatalog.KeyPrefix), $"'{key}' is not a guide key");
            Assert.IsTrue(LocalizationKeyFormat.IsValid(key, out var reason), $"'{key}': {reason}");
        }
    }
}
