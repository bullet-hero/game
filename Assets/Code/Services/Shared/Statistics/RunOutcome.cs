namespace BH.Services.Shared.Statistics
{
    // HOW A RUN ENDED, and the reason it is an enum rather than a bool is the first trap in this
    // whole subsystem: PlayerService.LevelStopped fires on a restart exactly as it does on a death
    // or on reaching the end, because all three go through Stop(). A "did the player win" flag
    // would therefore have to be inferred from state that has already moved, and a restart would
    // read as whatever the avatar happened to be at the moment it was torn down.

    /// <summary> How a run finished. </summary>
    public enum RunOutcome : byte
    {
        /// <summary> Still being played. Never stored. </summary>
        Open = 0,

        /// <summary> Reached the end of the level alive. </summary>
        Cleared = 1,

        /// <summary> Ran out of lives and the run stopped. Note that with the default settings a
        /// death does NOT end a run - the level rewinds to its checkpoint and play continues - so
        /// this is the losing END of a run rather than a death. </summary>
        Ended = 2,

        /// <summary> Restarted before the level ended. </summary>
        Restarted = 3,

        /// <summary> Left before the level ended. </summary>
        Quit = 4,
    }

    public static class RunOutcomeExtensions
    {
        /// <summary> Whether the run reached the end of the level. </summary>
        public static bool IsCleared(this RunOutcome outcome) => outcome == RunOutcome.Cleared;

        /// <summary> Whether the run is finished at all - anything but Open. </summary>
        public static bool IsClosed(this RunOutcome outcome) => outcome != RunOutcome.Open;

        /// <summary> Whether the player walked away rather than the level ending on its own. Both
        /// forms count as abandoning, which is what the Quits counter means. </summary>
        public static bool IsAbandoned(this RunOutcome outcome)
            => outcome is RunOutcome.Restarted or RunOutcome.Quit;
    }
}
