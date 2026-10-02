using System;

namespace BH.Services.Shared.Statistics
{
    // THE THREE NUMBERS AND THE ONE FLAG A LEVEL CARD SHOWS, and nothing else. A card is drawn for every level in a
    // folder on every keystroke of the search field, so what it reads has to be a value it can copy
    // rather than a model it has to walk - and keeping the type this narrow is also what lets the
    // browser take its progress through an interface with no reference to the statistics service at
    // all (see ILevelProgressSource).

    /// <summary> What one level looks like in a list. </summary>
    public readonly struct LevelProgressBadge
    {
        /// <summary> The furthest the player ever got, 0 to 1. </summary>
        public readonly float BestProgress;

        /// <summary> Runs started on this level. </summary>
        public readonly int Attempts;

        /// <summary> Runs that reached the end. </summary>
        public readonly int Clears;

        // WHO FINISHED IT, WHICH IS A DIFFERENT QUESTION FROM WHETHER IT WAS FINISHED. `Clears` is a
        // plain counter and knows nothing about the conditions of the run it counted, so a level a
        // bot walked through and one the player beat by hand read identically on the card. They are
        // not the same achievement, and this project already says so everywhere else - a record is
        // filed under a RunProfile precisely because lives, speed, checkpoints and the bot change
        // what a number means.
        //
        // IT IS DERIVED FROM THE RECORDS, so it inherits their one limit: a file holds at most
        // StatisticsRules.MaxRecordProfiles of them and drops the oldest when it overflows. A player
        // who cleared a level unaided long ago and has since set records under many other profiles
        // can therefore lose the evidence. The failure is toward the bot mark, never away from a
        // clear - the card still says the level was finished.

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
