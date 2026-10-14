using System;
using System.Collections.Generic;
using BH.SDK.Models.Achievements;

namespace BH.Services.Shared.Achievements
{
    /// <summary> How far one achievement is: the metric's value, capped at the threshold. </summary>
    public readonly struct AchievementProgress
    {
        public readonly long Value;
        public readonly long Threshold;

        public AchievementProgress(long value, long threshold)
        {
            Value = value;
            Threshold = threshold;
        }

        /// <summary> Zero to one; zero for a threshold not set. </summary>
        public float Fraction => Threshold <= 0 ? 0f : (float)Math.Min(1.0, (double)Value / Threshold);
    }

    // Never removes an unlock: relocking is not a local operation (only a platform's record can drop one,
    // AchievementReconcile). An unlock is dated `now`, the moment it was derived, retroactive ones too.

    /// <summary> Decides which achievements the facts justify. Pure. </summary>
    public static class AchievementEvaluator
    {
        /// <summary> Whether <paramref name="definition"/>'s condition holds. A threshold not set never does. </summary>
        public static bool IsMet(AchievementDefinition definition, AchievementFacts facts) =>
            definition.Threshold > 0 && AchievementMetrics.Evaluate(definition.Metric, facts) >= definition.Threshold;

        public static AchievementProgress Progress(AchievementDefinition definition, AchievementFacts facts)
        {
            var value = AchievementMetrics.Evaluate(definition.Metric, facts);
            var threshold = definition.Threshold;
            return new AchievementProgress(threshold > 0 ? Math.Min(value, threshold) : value, threshold);
        }

        /// <summary> Unlocks into <paramref name="record"/> everything the facts justify and it lacks.
        /// Returns the ids it unlocked, in catalog order. </summary>
        public static List<string> Evaluate(IReadOnlyList<AchievementDefinition> definitions, AchievementFacts facts,
            AchievementsRecord record, DateTime now)
        {
            var unlocked = new List<string>();
            foreach (var definition in definitions)
            {
                if (record.IsUnlocked(definition.Id) || !IsMet(definition, facts)) continue;

                record.Add(definition.Id, now);
                unlocked.Add(definition.Id);
            }

            return unlocked;
        }
    }
}
