using System;
using BH.SDK.Models.Enums.Settings;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Statistics;
using BH.Services.Shared.Achievements;

namespace BH.Services.Shared.Tests.Achievements
{
    /// <summary> Builds level statistics for the achievement tests. Not a test. </summary>
    internal static class AchievementFactsBuilder
    {
        public static readonly RunProfile Fair = new RunProfile(3, 100, true, BotKind.None);

        public static LevelStatistics Level(RunProfile profile, float progress, int hits = 1, int attempts = 1,
            bool own = false)
        {
            var stats = new LevelStatistics(LevelId.NewId()) { Attempts = attempts };
            stats.SetRecord(profile, new BestRun(progress, 100, hits, 0, 1, 7, new Version(1, 0),
                new DateTime(2026, 10, 1, 0, 0, 0, DateTimeKind.Utc)));
            if (own) stats.Editor.EditorOpens = 1;
            return stats;
        }

        public static AchievementFacts With(params LevelStatistics[] levels)
        {
            var facts = new AchievementFacts(new GameStatistics());
            foreach (var level in levels) facts.Set(LevelFacts.From(level));
            return facts;
        }
    }
}
