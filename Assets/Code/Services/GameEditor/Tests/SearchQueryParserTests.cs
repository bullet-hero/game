using BH.Services.GameEditor.Models.Search;
using BH.Services.GameEditor.Utils;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    /// <summary>
    /// SearchQueryParser's whole grammar: the leading prefix, the inline tag/origin tokens, the frame
    /// jump, and the one rule everything else is subordinate to - a lock may only ever narrow. A
    /// picker opened on one domain must stay on it whatever the author types, because the caller
    /// asked for that domain's id and would be handed another domain's.
    /// </summary>
    public class SearchQueryParserTests
    {
        private static SearchQuery Free => SearchQuery.Everything();
        private static SearchQuery LockedToShape => SearchQuery.Locked(SearchDomain.Shape);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Parse_PlainText_KeepsEveryDomain()
        {
            var result = SearchQueryParser.Parse("circle", Free);

            Assert.AreEqual("circle", result.Query.Text);
            Assert.AreEqual(SearchDomainMask.All, result.Query.Domains);
            Assert.IsNull(result.FrameJump);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Parse_NullAndEmpty_AreTheSameAsNoInput()
        {
            Assert.AreEqual(string.Empty, SearchQueryParser.Parse(null, Free).Query.Text);
            Assert.AreEqual(string.Empty, SearchQueryParser.Parse(string.Empty, Free).Query.Text);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Parse_CommandPrefix_SelectsCommandsOnlyAndStripsItself()
        {
            var result = SearchQueryParser.Parse(">play", Free);

            Assert.AreEqual(SearchDomainMask.Command, result.Query.Domains);
            Assert.AreEqual("play", result.Query.Text);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Parse_ObjectPrefix_SelectsEveryTimelineDomain()
        {
            var result = SearchQueryParser.Parse("@boss", Free);

            Assert.AreEqual(SearchPrefixes.Timeline, result.Query.Domains);
            Assert.AreEqual("boss", result.Query.Text);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Parse_ResourcePrefix_SelectsEveryResourceDomain()
        {
            var result = SearchQueryParser.Parse("#glow", Free);

            Assert.AreEqual(SearchPrefixes.Resources, result.Query.Domains);
            Assert.AreEqual("glow", result.Query.Text);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Parse_PrefixAlone_SelectsItsDomainsWithEmptyText()
        {
            var result = SearchQueryParser.Parse(">", Free);

            Assert.AreEqual(SearchDomainMask.Command, result.Query.Domains);
            Assert.AreEqual(string.Empty, result.Query.Text);
        }

        // The rule the whole picker migration rests on.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Parse_PrefixCannotWidenPastALock()
        {
            var result = SearchQueryParser.Parse("@boss", LockedToShape);

            Assert.AreEqual(SearchDomainMask.Shape, result.Query.Domains);
            Assert.AreEqual("boss", result.Query.Text, "the prefix is still consumed, only disobeyed");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Parse_PrefixInsideALockThatAllowsIt_StillNarrows()
        {
            var locked = new SearchQuery(null, SearchPrefixes.Resources,
                lockedDomains: SearchPrefixes.Resources);

            var result = SearchQueryParser.Parse("#glow", locked);

            Assert.AreEqual(SearchPrefixes.Resources, result.Query.Domains);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Parse_FrameJump_ReportsTheFrameAndSearchesForNothing()
        {
            var result = SearchQueryParser.Parse(":120", Free);

            Assert.AreEqual(120, result.FrameJump);
            Assert.AreEqual(string.Empty, result.Query.Text);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Parse_FrameJump_IgnoresIncompleteAndNegativeInput()
        {
            Assert.IsNull(SearchQueryParser.Parse(":", Free).FrameJump, "an author mid-typing");
            Assert.IsNull(SearchQueryParser.Parse(":abc", Free).FrameJump);
            Assert.IsNull(SearchQueryParser.Parse(":-5", Free).FrameJump);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Parse_TagToken_RequiresItAndLeavesTheTextClean()
        {
            var result = SearchQueryParser.Parse("tag:unused glow", Free);

            Assert.AreEqual(SearchTag.Unused, result.Query.RequiredTags);
            Assert.AreEqual("glow", result.Query.Text);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Parse_NegatedTagToken_ExcludesIt()
        {
            var result = SearchQueryParser.Parse("!tag:disabled play", Free);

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
            var result = SearchQueryParser.Parse("tag:unused tag:inactive", Free);

            Assert.AreEqual(SearchTag.Unused | SearchTag.Inactive, result.Query.RequiredTags);
            Assert.AreEqual(string.Empty, result.Query.Text);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Parse_UnknownToken_StaysInTheTextAndFiltersNothing()
        {
            var result = SearchQueryParser.Parse("tag:nonsense", Free);

            Assert.AreEqual(SearchTag.None, result.Query.RequiredTags);
            Assert.AreEqual("tag:nonsense", result.Query.Text);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Parse_OriginToken_ReplacesTheDefaultRatherThanAddingToIt()
        {
            var result = SearchQueryParser.Parse("origin:user", Free);

            Assert.AreEqual(SearchOrigin.User, result.Query.Origins);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Parse_TwoOriginTokens_ReadAsEither()
        {
            var result = SearchQueryParser.Parse("origin:user origin:game", Free);

            Assert.AreEqual(SearchOrigin.Any, result.Query.Origins);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Parse_OriginTokenCannotWidenPastALock()
        {
            var locked = new SearchQuery(null, SearchDomainMask.All, SearchOrigin.User,
                lockedOrigins: SearchOrigin.User);

            var result = SearchQueryParser.Parse("origin:game", locked);

            Assert.AreEqual(SearchOrigin.User, result.Query.Origins,
                "the token is ignored, exactly like a locked-out prefix - never obeyed, never emptying");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Parse_CollapsesRunsOfSpaces()
        {
            var result = SearchQueryParser.Parse("a   b", Free);

            Assert.AreEqual("a b", result.Query.Text);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Parse_PrefixAndTokenTogether()
        {
            var result = SearchQueryParser.Parse("#tag:unused glow", Free);

            Assert.AreEqual(SearchPrefixes.Resources, result.Query.Domains);
            Assert.AreEqual(SearchTag.Unused, result.Query.RequiredTags);
            Assert.AreEqual("glow", result.Query.Text);
        }
    }
}
