namespace BH.Services.Shared.Achievements
{
    // Each member is one case of AchievementMetrics.Evaluate. What counts as a fair run, and an own level:
    // Docs/Architecture/ACHIEVEMENTS.md

    /// <summary> The number an achievement's threshold is compared against, read from the statistics. </summary>
    public enum AchievementMetric : byte
    {
        /// <summary> Levels, not own, with a fair record at full progress. </summary>
        FairClears = 0,

        /// <summary> Of those, the ones whose fair record took no hit. </summary>
        FlawlessClears = 1,

        /// <summary> Levels, not own, cleared fairly on one life with no checkpoints. </summary>
        OneLifeClears = 2,

        /// <summary> Levels, not own, cleared fairly at speed 1.5 or above. </summary>
        FastClears = 3,

        /// <summary> Levels, not own, cleared immortal (Zen); nothing else relaxed. </summary>
        ZenClears = 4,

        /// <summary> Own levels with a fair record at full progress. </summary>
        OwnClears = 5,

        /// <summary> Levels, not own, never cleared fairly, with a fair record at 99% or more. </summary>
        NearMisses = 6,

        /// <summary> The most attempts any fairly cleared, not own, level has. </summary>
        StubbornClear = 7,

        /// <summary> The most attempts on any not own level. </summary>
        LevelAttemptsMax = 8,

        TotalDeaths = 9,
        LongestClearStreak = 10,
        TotalDashes = 11,

        /// <summary> World units the avatar moved, whole. </summary>
        DistanceMoved = 12,

        /// <summary> Whole hours on the game screen. </summary>
        GameHours = 13,

        /// <summary> Whole hours in the editor. </summary>
        EditorHours = 14,

        /// <summary> Control devices that steered for at least a minute. </summary>
        DevicesUsed = 15,

        TutorialCompletions = 16,
        LevelsCreated = 17,
        LevelsDeleted = 18,
        ObjectsCreated = 19,
        OperationsExecuted = 20,

        /// <summary> The most explicit saves on any one level. </summary>
        LevelSavesMax = 21,

        /// <summary> The most whole hours spent editing any one level. </summary>
        LevelEditHoursMax = 22,
    }
}
