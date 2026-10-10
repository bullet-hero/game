namespace BH.Core.Utils
{
    // No platform branch and no setting, on purpose: a player cannot know the answer, and a mobile-only
    // path would run where the author cannot step through. The trim is a few MB behind a loading screen.
    // Measurements: Docs/Architecture/LEVEL_PLAYBACK.md ("Memory").

    /// <summary> Whether a closed level's native buffers are worth trimming back. </summary>
    public static class LevelStateShrinkPolicy
    {
        // Four rather than two: a level twice the recommended size is ordinary content, and trimming
        // after every one of those would reallocate on every level change for nothing. Four is where
        // what is held stops being explicable as "the next level will want it too".
        private const int Factor = 4;

        // The next level is part of the question: a change is close-then-open, so trimming and regrowing
        // is waste between two heavy levels. Zero means "nothing follows".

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
