using System;

namespace BH.Services.Shared.Achievements
{
    // A new metric is a member of AchievementMetric, a case here and a test. No default branch on purpose:
    // an unhandled member throws, which AchievementCatalogTests turns into a failure.

    /// <summary> Reads one metric's current value out of the facts. Pure. </summary>
    public static class AchievementMetrics
    {
        /// <summary> Seconds a device must have steered to count as used. </summary>
        public const double DeviceUsedSeconds = 60.0;

        private const double SecondsPerHour = 3600.0;

        public static long Evaluate(AchievementMetric metric, AchievementFacts facts)
        {
            var global = facts.Global;

            switch (metric)
            {
                case AchievementMetric.FairClears: return Count(facts, l => !l.IsOwn && l.FairClear);
                case AchievementMetric.FlawlessClears: return Count(facts, l => !l.IsOwn && l.FlawlessClear);
                case AchievementMetric.OneLifeClears: return Count(facts, l => !l.IsOwn && l.OneLifeClear);
                case AchievementMetric.FastClears: return Count(facts, l => !l.IsOwn && l.FastClear);
                case AchievementMetric.ZenClears: return Count(facts, l => !l.IsOwn && l.ZenClear);
                case AchievementMetric.OwnClears: return Count(facts, l => l.IsOwn && l.FairClear);
                case AchievementMetric.NearMisses:
                    return Count(facts, l => !l.IsOwn && !l.FairClear && l.BestFairProgress >= LevelFacts.NearMissProgress);
                case AchievementMetric.StubbornClear: return Max(facts, l => !l.IsOwn && l.FairClear, l => l.Attempts);
                case AchievementMetric.LevelAttemptsMax: return Max(facts, l => !l.IsOwn, l => l.Attempts);

                case AchievementMetric.TotalDeaths: return global.Totals.TotalDeaths;
                case AchievementMetric.LongestClearStreak: return global.Streaks.LongestClearStreak;
                case AchievementMetric.TotalDashes: return global.Avatar.TotalDashes;
                case AchievementMetric.DistanceMoved: return Whole(global.Avatar.TotalDistanceMoved);
                case AchievementMetric.GameHours: return Hours(global.Screens.GameSeconds);
                case AchievementMetric.EditorHours: return Hours(global.Screens.EditorSeconds);
                case AchievementMetric.DevicesUsed: return DevicesUsed(facts);

                case AchievementMetric.TutorialCompletions: return global.Tutorial.Completions;
                case AchievementMetric.LevelsCreated: return global.Editor.LevelsCreated;
                case AchievementMetric.LevelsDeleted: return global.Editor.LevelsDeleted;
                case AchievementMetric.ObjectsCreated: return global.Editor.ObjectsCreated;
                case AchievementMetric.OperationsExecuted: return global.Editor.OperationsExecuted;
                case AchievementMetric.LevelSavesMax: return Max(facts, _ => true, l => l.Saves);
                case AchievementMetric.LevelEditHoursMax: return Max(facts, _ => true, l => Hours(l.EditSeconds));
            }

            throw new ArgumentOutOfRangeException(nameof(metric), metric, "No evaluation for this metric");
        }

        private static long Count(AchievementFacts facts, Func<LevelFacts, bool> predicate)
        {
            var count = 0L;
            foreach (var level in facts.Levels)
                if (predicate(level))
                    count++;
            return count;
        }

        private static long Max(AchievementFacts facts, Func<LevelFacts, bool> predicate, Func<LevelFacts, long> value)
        {
            var max = 0L;
            foreach (var level in facts.Levels)
                if (predicate(level))
                    max = Math.Max(max, value(level));
            return max;
        }

        private static long DevicesUsed(AchievementFacts facts)
        {
            var devices = facts.Global.Devices;
            var count = 0L;
            if (devices.KeyboardMouseSeconds >= DeviceUsedSeconds) count++;
            if (devices.TouchscreenSeconds >= DeviceUsedSeconds) count++;
            if (devices.GamepadSeconds >= DeviceUsedSeconds) count++;
            if (devices.DeviceGyroSeconds >= DeviceUsedSeconds) count++;
            return count;
        }

        private static long Hours(double seconds) => Whole(seconds / SecondsPerHour);

        private static long Whole(double value) => value <= 0.0 || double.IsNaN(value) ? 0L : (long)Math.Floor(value);
    }
}
