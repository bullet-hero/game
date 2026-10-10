using System;

namespace BH.Services.Shared.Statistics
{
    // The three numbers and the one flag a card shows; a value it can copy, since a card is drawn per
    // level on every keystroke of the search field. This narrowness is what ILevelProgressSource relies on.

    /// <summary> What one level looks like in a list. </summary>
    public readonly struct LevelProgressBadge
    {
        /// <summary> The furthest the player ever got, 0 to 1. </summary>
        public readonly float BestProgress;

        /// <summary> Runs started on this level. </summary>
        public readonly int Attempts;

        /// <summary> Runs that reached the end. </summary>
        public readonly int Clears;

        // Who finished it differs from whether it was finished: `Clears` knows nothing of the run's setup.
        // Derived from the records, so an old unaided clear can age out (StatisticsRules.MaxRecordProfiles):
        // toward the bot mark, never away from a clear. Why: STATISTICS_HISTORY.md

        /// <summary> Whether any surviving record finished the level with no bot driving. </summary>
        public readonly bool ClearedUnassisted;

        /// <summary> When a run of this level last started; default when never. Carried for the level
        /// browser's Played recently filter, which has to answer from memory like the rest of this. </summary>
        public readonly DateTime LastPlayedUtc;

        public LevelProgressBadge(float bestProgress, int attempts, int clears,
            bool clearedUnassisted = false, DateTime lastPlayedUtc = default)
        {
            LastPlayedUtc = lastPlayedUtc;
            BestProgress = bestProgress;
            Attempts = attempts;
            Clears = clears;
            ClearedUnassisted = clearedUnassisted;
        }

        /// <summary> Whether the level was ever played. A default badge means "not played", which is
        /// a state the card draws as nothing rather than as a zero. </summary>
        public bool HasValue => Attempts > 0;

        /// <summary> Whether the level was ever finished. </summary>
        public bool Cleared => Clears > 0;

        /// <summary> Finished, but only ever with a bot at the controls. </summary>
        public bool ClearedByBotOnly => Cleared && !ClearedUnassisted;
    }
}
