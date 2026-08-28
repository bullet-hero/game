using BH.Services.GameEditor.Utils;
using NUnit.Framework;
using BH.Services.Shared.Search.Models;
using BH.Services.Shared.Search.Utils;

namespace BH.Services.GameEditor.Tests
{
    /// <summary>
    /// SearchQueryParser's whole grammar, which is now two things: the frame jump and the inline tag
    /// tokens. The domain prefixes are gone with the mixed palette that needed them - which half of
    /// the editor is searched is which button was pressed - so the cases that used to pin ">" and "@"
    /// now pin the opposite: those characters are ordinary text and change no domain.
    /// </summary>
    public class SearchQueryParserTests
    {
        private static SearchQuery Content => SearchQuery.Content();
        private static SearchQuery LockedToShape => SearchQuery.Locked(SearchDomain.Shape);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Parse_PlainText_KeepsEveryDomainItWasGiven()
        {
            var result = SearchQueryParser.Parse("circle", Content);

            Assert.AreEqual("circle", result.Query.Text);
            Assert.AreEqual(SearchDomainMask.Content, result.Query.Domains);
            Assert.IsNull(result.FrameJump);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Parse_NullAndEmpty_AreTheSameAsNoInput()
        {
            Assert.AreEqual(string.Empty, SearchQueryParser.Parse(null, Content).Query.Text);
            Assert.AreEqual(string.Empty, SearchQueryParser.Parse(string.Empty, Content).Query.Text);
        }

        // The removal, stated as a rule rather than as an absence: a leading ">" is a character an
        // author may genuinely be searching for, and it must reach the matcher untouched.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Parse_FormerDomainPrefixes_AreOrdinaryText()
        {
            foreach (var prefix in new[] { ">", "@", "#" })
            {
                var result = SearchQueryParser.Parse(prefix + "boss", Content);

                Assert.AreEqual(SearchDomainMask.Content, result.Query.Domains,
                    $"'{prefix}' must not select a domain any more");
                Assert.AreEqual(prefix + "boss", result.Query.Text,
                    $"'{prefix}' must not be stripped from the text");
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Parse_LockedQuery_KeepsItsDomainWhateverIsTyped()
        {
            var result = SearchQueryParser.Parse("@boss tag:inactive", LockedToShape);

            Assert.AreEqual(SearchDomainMask.Shape, result.Query.Domains);
            Assert.AreEqual(SearchDomainMask.Shape, result.Query.LockedDomains);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Parse_FrameJump_ReportsTheFrameAndSearchesForNothing()
        {
            var result = SearchQueryParser.Parse(":120", Content);

            Assert.AreEqual(120, result.FrameJump);
            Assert.AreEqual(string.Empty, result.Query.Text);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Parse_FrameJump_IgnoresIncompleteAndNegativeInput()
        {
            Assert.IsNull(SearchQueryParser.Parse(":", Content).FrameJump, "an author mid-typing");
            Assert.IsNull(SearchQueryParser.Parse(":abc", Content).FrameJump);
            Assert.IsNull(SearchQueryParser.Parse(":-5", Content).FrameJump);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Parse_TagToken_RequiresItAndLeavesTheTextClean()
        {
            var result = SearchQueryParser.Parse("tag:inactive glow", Content);

            Assert.AreEqual(SearchTag.Inactive, result.Query.RequiredTags);
            Assert.AreEqual("glow", result.Query.Text);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Parse_NegatedTagToken_ExcludesIt()
        {
            var result = SearchQueryParser.Parse("!tag:disabled play", Content);

            Assert.AreEqual(SearchTag.Disabled, result.Query.ExcludedTags);
            Assert.AreEqual(SearchTag.None, result.Query.RequiredTags);
            Assert.AreEqual("play", result.Query.Text);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Parse_SeveralTagTokens_AreAllRequired()
        {
            var result = SearchQueryParser.Parse("tag:placement tag:inactive", Content);

            Assert.AreEqual(SearchTag.Placement | SearchTag.Inactive, result.Query.RequiredTags);
            Assert.AreEqual(string.Empty, result.Query.Text);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Parse_UnknownToken_StaysInTheTextAndFiltersNothing()
        {
            var result = SearchQueryParser.Parse("tag:nonsense", Content);

            Assert.AreEqual(SearchTag.None, result.Query.RequiredTags);
            Assert.AreEqual("tag:nonsense", result.Query.Text);
        }

        // The origin vocabulary is gone with the axis itself, so this reads like any other word now.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Parse_OriginToken_IsNoLongerAToken()
        {
            var result = SearchQueryParser.Parse("origin:user", Content);

            Assert.AreEqual("origin:user", result.Query.Text);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Parse_CollapsesRunsOfSpaces()
        {
            var result = SearchQueryParser.Parse("a   b", Content);

            Assert.AreEqual("a b", result.Query.Text);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryParseTag_KnowsEveryDeclaredTag()
        {
            foreach (SearchTag tag in System.Enum.GetValues(typeof(SearchTag)))
            {
                if (tag == SearchTag.None) continue;

                var found = false;
                foreach (var name in new[]
                         {
                             "unused", "inactive", "overrides", "opaque",
                             "transparent", "disabled", "inframe", "placement",
                         })
                {
                    if (!SearchQueryParser.TryParseTag(name, out var parsed) || parsed != tag) continue;

                    found = true;
                    break;
                }

                Assert.IsTrue(found, $"{tag} has no name an author can type");
            }
        }
    }
}
