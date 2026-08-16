namespace BH.Services.GameEditor.Models.Search
{
    // Which characters of a title the query hit, as a bitmask rather than a list of ranges. A list
    // would be an allocation per candidate, and the palette re-matches every indexed entry on every
    // keystroke - at LevelRules.MaxObjects that is 262k allocations per typed character.
    //
    // The mask covers the first 64 characters of the title and nothing past them. That is a display
    // limit only: a hit past character 64 still MATCHES and still scores, it is merely not
    // highlighted. A name that long is already truncated by the cell it draws in.

    /// <summary> Which characters of a title were hit, for highlighting. </summary>
    public readonly struct SearchMatchRanges
    {
        public const int MaxHighlightedChars = 64;

        private readonly ulong _mask;

        public SearchMatchRanges(ulong mask) => _mask = mask;

        public static SearchMatchRanges None => new(0UL);

        /// <summary> Every character in [start, start + length) that falls inside the highlight window. </summary>
        public static SearchMatchRanges Contiguous(int start, int length)
        {
            var mask = 0UL;
            var end = start + length;
            if (end > MaxHighlightedChars) end = MaxHighlightedChars;
            for (var i = start; i < end; i++)
            {
                if (i < 0) continue;
                mask |= 1UL << i;
            }
            return new SearchMatchRanges(mask);
        }

        public bool IsHighlighted(int index)
            => index >= 0 && index < MaxHighlightedChars && (_mask & (1UL << index)) != 0UL;

        public bool IsEmpty => _mask == 0UL;
        public ulong RawMask => _mask;
    }

    // The score's tiers are 200 apart while every bonus and penalty stays under 100, so the ordering
    // between tiers is a property of the tier alone - a very short fuzzy hit can never outrank a long
    // exact one. Tests depend on that gap; changing either number changes the guarantee.

    /// <summary> How well a title matched, and where. </summary>
    public readonly struct SearchMatch
    {
        public const int TierExact = 1000;
        public const int TierPrefix = 800;
        public const int TierWordBoundary = 600;
        public const int TierSubstring = 400;
        public const int TierFuzzy = 200;

        public readonly int Score;
        public readonly SearchMatchRanges Ranges;

        public SearchMatch(int score, SearchMatchRanges ranges)
        {
            Score = score;
            Ranges = ranges;
        }

        /// <summary> What an empty query produces - everything matches, nothing is highlighted. </summary>
        public static SearchMatch Everything => new(0, SearchMatchRanges.None);
    }
}
