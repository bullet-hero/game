using System;
using System.Collections.Generic;
using System.Threading;
using BH.Services.Shared.Achievements;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using Steamworks;

namespace BH.Specifics.Steam.Achievements
{
    // The catalog Id IS the Steam API name. The client fetches the user's stats itself after Init
    // (RequestCurrentStats is obsolete), so a load waits for StatsRecieved, pumped by SteamRuntime.
    // Docs/Architecture/ACHIEVEMENTS.md

    /// <summary> <see cref="IAchievementPlatform"/> over <c>ISteamUserStats</c>. </summary>
    internal sealed class SteamAchievementPlatform : IAchievementPlatform
    {
        private const double StatsTimeoutSeconds = 10.0;

        public bool IsAvailable => SteamRuntime.IsRunning;

        public async UniTask<IReadOnlyList<RemoteAchievement>> LoadAsync(IReadOnlyList<AchievementDefinition> catalog,
            CancellationToken token)
        {
            var deadline = DateTime.UtcNow.AddSeconds(StatsTimeoutSeconds);
            while (!SteamUserStats.StatsRecieved)
            {
                if (!SteamRuntime.IsRunning || DateTime.UtcNow > deadline)
                    throw new TimeoutException("Steam did not deliver the user's stats");
                await UniTask.Yield(PlayerLoopTiming.Update, token);
            }

            var known = new HashSet<string>(StringComparer.Ordinal);
            foreach (var definition in catalog) known.Add(definition.Id);

            var result = new List<RemoteAchievement>();
            foreach (var achievement in SteamUserStats.Achievements)
            {
                var id = achievement.Identifier;
                if (!known.Contains(id)) continue;

                var unlocked = achievement.State;
                var time = achievement.UnlockTime;
                var utc = unlocked && time.HasValue ? DateTime.SpecifyKind(time.Value.ToUniversalTime(), DateTimeKind.Utc)
                    : default;
                result.Add(new RemoteAchievement(id, unlocked, utc));
            }

            return result;
        }

        public void Unlock(AchievementDefinition definition)
        {
            if (definition == null || !SteamRuntime.IsRunning) return;

            try
            {
                // apply: true stores the stats at once; the overlay shows Steam's own banner.
                if (!new Steamworks.Data.Achievement(definition.Id).Trigger())
                    BHLogger.LogWarning($"Steam refused to unlock {definition.Id}", null,
                        nameof(SteamAchievementPlatform));
            }
            catch (Exception e)
            {
                BHLogger.LogWarning($"Steam could not unlock {definition.Id} ({e.Message})", null,
                    nameof(SteamAchievementPlatform));
            }
        }
    }
}
