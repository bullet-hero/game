using System;
using System.Collections.Generic;
using BH.SDK.Models.Achievements;

namespace BH.Services.Shared.Achievements
{
    /// <summary> What a reconcile against a platform decided. </summary>
    public sealed class AchievementReconcileResult
    {
        /// <summary> Local unlocks the platform lacks, dropped: the next evaluation re-derives each one and
        /// pushes it back if its condition still holds. </summary>
        public List<string> Dropped { get; } = new();

        /// <summary> Platform unlocks taken into the local record, or whose local date was replaced. </summary>
        public List<string> Taken { get; } = new();

        /// <summary> Catalog entries the platform does not list at all - never created on it. They stay
        /// local only. </summary>
        public List<string> Absent { get; } = new();
    }

    // On Steam and Google Play the platform's record wins: its unlock (and date) is taken, a local unlock it
    // lacks is dropped. An id outside the catalog is never touched. Docs/Architecture/ACHIEVEMENTS.md

    /// <summary> Reconciles the local record with a platform's. Pure. </summary>
    public static class AchievementReconcile
    {
        /// <summary> Rewrites <paramref name="record"/> so the platform's record wins. </summary>
        public static AchievementReconcileResult Reconcile(IReadOnlyList<AchievementDefinition> definitions,
            AchievementsRecord record, IReadOnlyList<RemoteAchievement> remote)
        {
            var result = new AchievementReconcileResult();
            var byId = Index(remote);

            foreach (var definition in definitions)
            {
                if (!byId.TryGetValue(definition.Id, out var platform))
                {
                    result.Absent.Add(definition.Id);
                    continue;
                }

                var local = record.Find(definition.Id);
                if (platform.Unlocked)
                {
                    if (local == null)
                    {
                        record.Add(definition.Id, platform.UnlockedUtc);
                        result.Taken.Add(definition.Id);
                    }
                    else if (platform.UnlockedUtc != default && local.UnlockedUtc != platform.UnlockedUtc)
                    {
                        local.UnlockedUtc = platform.UnlockedUtc;
                        result.Taken.Add(definition.Id);
                    }

                    continue;
                }

                if (local == null) continue;
                record.Unlocked.Remove(local);
                result.Dropped.Add(definition.Id);
            }

            return result;
        }

        /// <summary> Local unlocks the platform lists as locked: what a push owes it. </summary>
        public static List<string> ToPush(IReadOnlyList<AchievementDefinition> definitions, AchievementsRecord record,
            IReadOnlyList<RemoteAchievement> remote)
        {
            var byId = Index(remote);
            var push = new List<string>();

            foreach (var definition in definitions)
                if (record.IsUnlocked(definition.Id) && byId.TryGetValue(definition.Id, out var platform) &&
                    !platform.Unlocked)
                    push.Add(definition.Id);

            return push;
        }

        private static Dictionary<string, RemoteAchievement> Index(IReadOnlyList<RemoteAchievement> remote)
        {
            var byId = new Dictionary<string, RemoteAchievement>(StringComparer.Ordinal);
            if (remote == null) return byId;

            foreach (var achievement in remote)
                if (!string.IsNullOrEmpty(achievement.Id))
                    byId[achievement.Id] = achievement;

            return byId;
        }
    }
}
