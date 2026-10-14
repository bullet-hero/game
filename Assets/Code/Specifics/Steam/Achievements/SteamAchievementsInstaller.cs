using BH.Services.Shared.Achievements;
using UnityEngine;

namespace BH.Specifics.Steam.Achievements
{
    // Installs Steam achievements into Services.Shared's seam. Docs/Architecture/SPECIFICS_LAYER.md

    internal static class SteamAchievementsInstaller
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetForSession() => AchievementPlatformProvider.Platform = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install() => AchievementPlatformProvider.Platform = new SteamAchievementPlatform();
    }
}
