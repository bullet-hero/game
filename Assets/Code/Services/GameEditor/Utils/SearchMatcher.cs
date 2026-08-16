using System;
using BH.Services.GameEditor.Models.Search;

namespace BH.Services.GameEditor.Utils
{
    // The one place that decides whether a query hits a title and how well. Pure, allocation-free and
    // Unity-free, which is what makes the ranking testable at all - the palette re-runs this over
    // every indexed entry on every keystroke, so anything allocating here allocates per entry per
    // character.
    //
    // Case-insensitive throughout, via char.ToLowerInvariant rather than string.ToLower: the latter
    // allocates a second string per comparison, and rather than CultureInfo-sensitive comparison
    // because a level's object names are author data, not UI text - the same name must rank the same
    // on every device, exactly like the seeded randomness elsewhere in this project.
    //
    // Only Title is ever matched. Subtitle is display-only on purpose: it holds ids and frame ranges,
    // and letting a query hit "42" inside an id turns every numeric search into noise.

    /// <summary> Fuzzy text matching and scoring for search results. </summary>
    public static class SearchMatcher
    {
        /// <summary>Characters that begin a new word for the word-boundary tier.</summary>
        private const string WordSeparators = " _-./\\()[]:,";

        /// <summary>Longest title still scored on its length; past it every title is equally long.</summary>
        private const int MaxLengthPenalty = 100;

        /// <summary>
        /// Whether <paramref name="query"/> hits <paramref name="title"/>, and how well. An empty or
        /// null query matches everything with score 0; a null title never matches.
        /// </summary>
        public static bool TryMatch(string title, string query, out SearchMatch match)
        {
            if (string.IsNullOrEmpty(query))
            {
                match = SearchMatch.Everything;
                return true;
            }
            if (string.IsNullOrEmpty(title))
            {
                match = SearchMatch.Everything;
                return false;
            }

            var lengthPenalty = Math.Min(title.Length, MaxLengthPenalty);

            if (title.Length == query.Length && EqualsAt(title, 0, query))
            {
                match = new SearchMatch(SearchMatch.TierExact - lengthPenalty,
                    SearchMatchRanges.Contiguous(0, query.Length));
                return true;
            }

            var index = IndexOfIgnoreCase(title, query);
            if (index >= 0)
            {
                var tier = index == 0 ? SearchMatch.TierPrefix
                    : IsWordStart(title, index) ? SearchMatch.TierWordBoundary
                    : SearchMatch.TierSubstring;

                match = new SearchMatch(tier - lengthPenalty,
                    SearchMatchRanges.Contiguous(index, query.Length));
                return true;
            }

            return TryMatchFuzzy(title, query, lengthPenalty, out match);
        }

        // Subsequence matching, greedy left to right. Greedy is not optimal - "abc" against "axbxabc"
        // takes the scattered first run rather than the tight tail - but an optimal walk is quadratic
        // and this runs per entry per keystroke. The gap penalty is what keeps the tier honest: a
        // subsequence spread across the whole title scores near the bottom of its own tier and never
        // reaches the substring tier above it.
        private static bool TryMatchFuzzy(string title, string query, int lengthPenalty, out SearchMatch match)
        {
            var mask = 0UL;
            var queryIndex = 0;
            var gaps = 0;
            var previousHit = -1;

            for (var i = 0; i < title.Length && queryIndex < query.Length; i++)
            {
                if (char.ToLowerInvariant(title[i]) != char.ToLowerInvariant(query[queryIndex])) continue;

                if (previousHit >= 0 && i != previousHit + 1) gaps++;
                previousHit = i;
                queryIndex++;

                if (i < SearchMatchRanges.MaxHighlightedChars)
                    mask |= 1UL << i;
            }

            if (queryIndex < query.Length)
            {
                match = SearchMatch.Everything;
                return false;
            }

            // Bonus stays under 100 so the fuzzy tier can never reach the substring tier above it.
            var gapPenalty = Math.Min(gaps * 4, 99);
            match = new SearchMatch(SearchMatch.TierFuzzy - gapPenalty - lengthPenalty,
                new SearchMatchRanges(mask));
            return true;
        }

        /// <summary> Case-insensitive IndexOf without allocating, ordinal. </summary>
        public static int IndexOfIgnoreCase(string title, string query)
        {
            var last = title.Length - query.Length;
            for (var start = 0; start <= last; start++)
            {
                if (EqualsAt(title, start, query)) return start;
            }
            return -1;
        }

        private static bool EqualsAt(string title, int start, string query)
        {
            for (var i = 0; i < query.Length; i++)
            {
                if (char.ToLowerInvariant(title[start + i]) != char.ToLowerInvariant(query[i]))
                    return false;
            }
            return true;
        }

        /// <summary>
        /// Whether index begins a word - it follows a separator, or a lowercase-to-uppercase step
        /// (so "levelTimeline" offers "Timeline" as a word start without a separator to lean on).
        /// </summary>
        public static bool IsWordStart(string title, int index)
        {
            if (index <= 0) return true;

            var previous = title[index - 1];
            if (WordSeparators.IndexOf(previous) >= 0) return true;

            return char.IsLower(previous) && char.IsUpper(title[index]);
        }
    }
}
