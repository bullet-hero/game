namespace BH.Core.Utils
{
    // WHEN IT IS WORTH HANDING THE MEMORY BACK, and the answer is not "always" for one reason only:
    // trimming to nothing means the next level pays the whole growth again, one reallocation per
    // collection. Between two heavy levels that is pure waste, and between a heavy one and a light
    // one it is the entire point - so the question is not which platform this is, it is whether what
    // is reserved still bears any relation to what a level normally needs.
    //
    // NO PLATFORM BRANCH AND NO SETTING, deliberately, and both were considered. A setting fails the
    // test HistoryObjects passes: "should native buffers be trimmed when a level closes" has one
    // correct answer and a player does not know it. A mobile-only path is worse than either - it
    // would run on the one device the author cannot step through, and never in the Editor.
    //
    // THE COST IS WHY THIS CAN BE UNCONDITIONAL AT ALL. The 55k-object level's whole native footprint
    // measured 17.6 MB, so the trim is a copy of a few megabytes behind a loading screen that already
    // runs over a second (LoadingScreenService logs ~1200 ms for a heavy level). It is not a trade
    // anyone needs to opt into; the threshold below exists to skip the pointless case, not to make a
    // dangerous one safe.

    /// <summary> Whether a closed level's native buffers are worth trimming back. </summary>
    public static class LevelStateShrinkPolicy
    {
        // Four rather than two: a level twice the recommended size is ordinary content, and trimming
        // after every one of those would reallocate on every level change for nothing. Four is where
        // what is held stops being explicable as "the next level will want it too".
        private const int Factor = 4;

        // THE NEXT LEVEL IS PART OF THE QUESTION, and leaving it out is what made the common case
        // pure waste: a level change is one operation - close, then open - so trimming at the close
        // and growing again at the open pays a compaction plus a reallocation per collection for
        // nothing. Between two heavy levels the right answer is to do nothing at all, and only the
        // caller that knows what is about to be built can say so. Zero means "nothing follows".

        /// <summary> True when the buffers have grown far enough past what a level normally needs
        /// - and past what the level about to be built needs - that holding them is no longer the
        /// cheaper answer. </summary>
        public static bool ShouldShrink(int currentCapacity, int recommendedCapacity, int nextLevelCapacity = 0)
        {
            var baseline = recommendedCapacity > nextLevelCapacity ? recommendedCapacity : nextLevelCapacity;
            if (baseline <= 0) return currentCapacity > 0;

            return currentCapacity > baseline * Factor;
        }
    }
}
