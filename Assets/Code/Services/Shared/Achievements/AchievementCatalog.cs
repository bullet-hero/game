using System.Collections.Generic;
using static BH.Services.Shared.Achievements.AchievementGroup;
using static BH.Services.Shared.Achievements.AchievementMetric;

namespace BH.Services.Shared.Achievements
{
    // Order inside a group is the order here. A shipped Id is never renamed or removed; a threshold, the
    // points or a new entry is an ordinary change. Points stay multiples of five, at most 1000 in total.

    /// <summary> Every achievement the game knows, compiled into the build. </summary>
    public static class AchievementCatalog
    {
        public static readonly IReadOnlyList<AchievementDefinition> All = new[]
        {
            new AchievementDefinition("tutorial_done", FirstSteps, TutorialCompletions, 1, 10,
                googlePlayId: "CgkIjZ-kvJ4FEAIQJA"),
            new AchievementDefinition("first_clear", FirstSteps, FairClears, 1, 10, googlePlayId: "CgkIjZ-kvJ4FEAIQEw"),
            new AchievementDefinition("two_devices", FirstSteps, DevicesUsed, 2, 10,
                googlePlayId: "CgkIjZ-kvJ4FEAIQBQ"),

            new AchievementDefinition("clears_5", Clears, FairClears, 5, 15, googlePlayId: "CgkIjZ-kvJ4FEAIQHQ"),
            new AchievementDefinition("clears_25", Clears, FairClears, 25, 30, googlePlayId: "CgkIjZ-kvJ4FEAIQAw"),
            new AchievementDefinition("clears_100", Clears, FairClears, 100, 60, googlePlayId: "CgkIjZ-kvJ4FEAIQEQ"),
            new AchievementDefinition("clears_250", Clears, FairClears, 250, 70, googlePlayId: "CgkIjZ-kvJ4FEAIQAQ"),

            new AchievementDefinition("flawless_1", Mastery, FlawlessClears, 1, 25, googlePlayId: "CgkIjZ-kvJ4FEAIQCw"),
            new AchievementDefinition("flawless_10", Mastery, FlawlessClears, 10, 50,
                googlePlayId: "CgkIjZ-kvJ4FEAIQIg"),
            new AchievementDefinition("one_life_1", Mastery, OneLifeClears, 1, 25, googlePlayId: "CgkIjZ-kvJ4FEAIQGQ"),
            new AchievementDefinition("one_life_10", Mastery, OneLifeClears, 10, 50,
                googlePlayId: "CgkIjZ-kvJ4FEAIQHA"),
            new AchievementDefinition("fast_clear", Mastery, FastClears, 1, 30, googlePlayId: "CgkIjZ-kvJ4FEAIQHg"),

            new AchievementDefinition("deaths_100", Persistence, TotalDeaths, 100, 5,
                googlePlayId: "CgkIjZ-kvJ4FEAIQCg"),
            new AchievementDefinition("deaths_1000", Persistence, TotalDeaths, 1000, 15,
                googlePlayId: "CgkIjZ-kvJ4FEAIQDg"),
            new AchievementDefinition("deaths_10000", Persistence, TotalDeaths, 10000, 30,
                googlePlayId: "CgkIjZ-kvJ4FEAIQBw"),
            new AchievementDefinition("stubborn", Persistence, StubbornClear, 50, 25,
                googlePlayId: "CgkIjZ-kvJ4FEAIQDw"),
            new AchievementDefinition("streak_5", Persistence, LongestClearStreak, 5, 15,
                googlePlayId: "CgkIjZ-kvJ4FEAIQJQ"),
            new AchievementDefinition("streak_20", Persistence, LongestClearStreak, 20, 40,
                googlePlayId: "CgkIjZ-kvJ4FEAIQFA"),
            new AchievementDefinition("hours_10", Persistence, GameHours, 10, 15, googlePlayId: "CgkIjZ-kvJ4FEAIQCA"),
            new AchievementDefinition("hours_100", Persistence, GameHours, 100, 40, googlePlayId: "CgkIjZ-kvJ4FEAIQBg"),

            new AchievementDefinition("dashes_1000", Avatar, TotalDashes, 1000, 10, googlePlayId: "CgkIjZ-kvJ4FEAIQCQ"),
            new AchievementDefinition("dashes_10000", Avatar, TotalDashes, 10000, 25,
                googlePlayId: "CgkIjZ-kvJ4FEAIQGg"),

            // About 125 runs at the measured ~800 units a run: Docs/Architecture/ACHIEVEMENTS.md, "Measurements".
            new AchievementDefinition("distance", Avatar, DistanceMoved, 100000, 15,
                googlePlayId: "CgkIjZ-kvJ4FEAIQIw"),

            new AchievementDefinition("first_level", Creator, LevelsCreated, 1, 10, googlePlayId: "CgkIjZ-kvJ4FEAIQGA"),
            new AchievementDefinition("author_test", Creator, OwnClears, 1, 15, googlePlayId: "CgkIjZ-kvJ4FEAIQEg"),
            new AchievementDefinition("levels_10", Creator, LevelsCreated, 10, 20, googlePlayId: "CgkIjZ-kvJ4FEAIQFQ"),
            new AchievementDefinition("levels_50", Creator, LevelsCreated, 50, 40, googlePlayId: "CgkIjZ-kvJ4FEAIQIQ"),
            new AchievementDefinition("objects_1000", Creator, ObjectsCreated, 1000, 15,
                googlePlayId: "CgkIjZ-kvJ4FEAIQBA"),
            new AchievementDefinition("objects_10000", Creator, ObjectsCreated, 10000, 35,
                googlePlayId: "CgkIjZ-kvJ4FEAIQDQ"),
            new AchievementDefinition("operations_1000", Creator, OperationsExecuted, 1000, 10,
                googlePlayId: "CgkIjZ-kvJ4FEAIQHw"),
            new AchievementDefinition("operations_10000", Creator, OperationsExecuted, 10000, 30,
                googlePlayId: "CgkIjZ-kvJ4FEAIQJg"),
            new AchievementDefinition("polisher", Creator, LevelSavesMax, 50, 20, googlePlayId: "CgkIjZ-kvJ4FEAIQFg"),
            new AchievementDefinition("level_marathon", Creator, LevelEditHoursMax, 10, 30,
                googlePlayId: "CgkIjZ-kvJ4FEAIQEA"),
            new AchievementDefinition("editor_hours_10", Creator, EditorHours, 10, 20,
                googlePlayId: "CgkIjZ-kvJ4FEAIQIA"),
            new AchievementDefinition("editor_hours_50", Creator, EditorHours, 50, 40,
                googlePlayId: "CgkIjZ-kvJ4FEAIQDA"),

            new AchievementDefinition("so_close", Secret, NearMisses, 1, 30, hidden: true,
                googlePlayId: "CgkIjZ-kvJ4FEAIQAg"),
            new AchievementDefinition("zen_clear", Secret, ZenClears, 1, 15, hidden: true,
                googlePlayId: "CgkIjZ-kvJ4FEAIQJw"),
            new AchievementDefinition("obsessed", Secret, LevelAttemptsMax, 500, 35, hidden: true,
                googlePlayId: "CgkIjZ-kvJ4FEAIQFw"),
            new AchievementDefinition("perfectionist", Secret, LevelsDeleted, 10, 15, hidden: true,
                googlePlayId: "CgkIjZ-kvJ4FEAIQGw"),
        };

        /// <summary> The entry with <paramref name="id"/>, or null. </summary>
        public static AchievementDefinition Find(string id)
        {
            foreach (var definition in All)
                if (definition.Id == id)
                    return definition;
            return null;
        }
    }
}
