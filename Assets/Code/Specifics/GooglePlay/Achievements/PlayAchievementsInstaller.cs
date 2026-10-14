using BH.Services.Shared.Achievements;
using UnityEngine;

namespace BH.Specifics.GooglePlay.Achievements
{
    // Installs Play Games achievements into Services.Shared's seam. Docs/Architecture/SPECIFICS_LAYER.md

    internal static class PlayAchievementsInstaller
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetForSession() => AchievementPlatformProvider.Platform = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install() => AchievementPlatformProvider.Platform = new PlayAchievementPlatform();
    }
}
