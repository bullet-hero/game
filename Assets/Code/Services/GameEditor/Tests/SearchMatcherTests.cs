using BH.Services.GameEditor.Utils;
using NUnit.Framework;
using BH.Services.Shared.Search.Models;
using BH.Services.Shared.Search.Utils;

namespace BH.Services.GameEditor.Tests
{
    /// <summary>
    /// SearchMatcher's tiers, their ordering guarantee and the highlight mask. The ordering is the
    /// part worth pinning: the tiers sit 200 apart while every penalty stays under 100, so a very
    /// short fuzzy hit must never outrank a long exact one - a property of the numbers, not of any
    /// particular pair of strings.
    /// </summary>
    public class SearchMatcherTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryMatch_EmptyQuery_MatchesEverythingWithoutHighlight()
        {
            Assert.IsTrue(SearchMatcher.TryMatch("Anything", string.Empty, out var match));
            Assert.AreEqual(0, match.Score);
            Assert.IsTrue(match.Ranges.IsEmpty);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryMatch_EmptyTitle_NeverMatches()
        {
            Assert.IsFalse(SearchMatcher.TryMatch(string.Empty, "a", out _));
            Assert.IsFalse(SearchMatcher.TryMatch(null, "a", out _));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryMatch_IsCaseInsensitive()
        {
            Assert.IsTrue(SearchMatcher.TryMatch("Bullet", "BULLET", out var match));
            Assert.GreaterOrEqual(match.Score, SearchMatch.TierExact - 100);
        }

        // The whole ranking, in one assertion chain rather than five separate tests: what matters is
        // that the ORDER holds between them, and separate tests would each pass while the order broke.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryMatch_RanksExactAbovePrefixAboveWordAboveSubstringAboveFuzzy()
        {
            Assert.IsTrue(SearchMatcher.TryMatch("beat", "beat", out var exact));
            Assert.IsTrue(SearchMatcher.TryMatch("beatmap", "beat", out var prefix));
            Assert.IsTrue(SearchMatcher.TryMatch("level beat", "beat", out var word));
            Assert.IsTrue(SearchMatcher.TryMatch("xbeatx", "beat", out var substring));
            Assert.IsTrue(SearchMatcher.TryMatch("bxexaxt", "beat", out var fuzzy));

            Assert.Greater(exact.Score, prefix.Score);
            Assert.Greater(prefix.Score, word.Score);
            Assert.Greater(word.Score, substring.Score);
            Assert.Greater(substring.Score, fuzzy.Score);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryMatch_ShortFuzzyNeverOutranksLongExact()
        {
            var longTitle = new string('a', 90);
            Assert.IsTrue(SearchMatcher.TryMatch(longTitle, longTitle, out var longExact));
            Assert.IsTrue(SearchMatcher.TryMatch("ab", "ab", out var shortExact));
            Assert.IsTrue(SearchMatcher.TryMatch("axb", "ab", out var shortFuzzy));

            Assert.Greater(longExact.Score, shortFuzzy.Score);
            Assert.Greater(shortExact.Score, longExact.Score); // shorter still wins within a tier
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryMatch_FuzzyPrefersTighterRuns()
        {
            Assert.IsTrue(SearchMatcher.TryMatch("axxbxxc", "abc", out var loose));
            Assert.IsTrue(SearchMatcher.TryMatch("aXbc", "abc", out var tight));
            Assert.Greater(tight.Score, loose.Score);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryMatch_FuzzyFailsWhenACharacterIsMissing()
        {
            Assert.IsFalse(SearchMatcher.TryMatch("abc", "abd", out _));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryMatch_HighlightsTheMatchedSubstringOnly()
        {
            Assert.IsTrue(SearchMatcher.TryMatch("xxbeat", "beat", out var match));

            Assert.IsFalse(match.Ranges.IsHighlighted(0));
            Assert.IsFalse(match.Ranges.IsHighlighted(1));
            for (var i = 2; i < 6; i++) Assert.IsTrue(match.Ranges.IsHighlighted(i), $"char {i}");
            Assert.IsFalse(match.Ranges.IsHighlighted(6));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryMatch_HighlightsScatteredFuzzyCharacters()
        {
            Assert.IsTrue(SearchMatcher.TryMatch("a_b_c", "abc", out var match));

            Assert.IsTrue(match.Ranges.IsHighlighted(0));
            Assert.IsFalse(match.Ranges.IsHighlighted(1));
            Assert.IsTrue(match.Ranges.IsHighlighted(2));
            Assert.IsFalse(match.Ranges.IsHighlighted(3));
            Assert.IsTrue(match.Ranges.IsHighlighted(4));
        }

        // A hit past the highlight window still matches and still scores - the window is a display
        // limit, and treating it as a match limit would make long names unsearchable by their tail.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryMatch_MatchesPastTheHighlightWindowWithoutHighlightingIt()
        {
            var title = new string('x', SearchMatchRanges.MaxHighlightedChars) + "needle";

            Assert.IsTrue(SearchMatcher.TryMatch(title, "needle", out var match));
            Assert.IsTrue(match.Ranges.IsEmpty);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void IsWordStart_TreatsSeparatorsAndCamelHumpsAsBoundaries()
        {
            Assert.IsTrue(SearchMatcher.IsWordStart("level beat", 6));
            Assert.IsTrue(SearchMatcher.IsWordStart("level_beat", 6));
            Assert.IsTrue(SearchMatcher.IsWordStart("level-beat", 6));
            Assert.IsTrue(SearchMatcher.IsWordStart("levelBeat", 5));
            Assert.IsTrue(SearchMatcher.IsWordStart("beat", 0));
            Assert.IsFalse(SearchMatcher.IsWordStart("levelbeat", 5));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void IndexOfIgnoreCase_FindsFirstOccurrenceOrMinusOne()
        {
            Assert.AreEqual(0, SearchMatcher.IndexOfIgnoreCase("Beat", "bea"));
            Assert.AreEqual(2, SearchMatcher.IndexOfIgnoreCase("xxBeat", "BEA"));
            Assert.AreEqual(-1, SearchMatcher.IndexOfIgnoreCase("Beat", "beats"));
        }
    }
}
