namespace BH.Services.Shared.Achievements
{
    // A STATIC field installed by the build's store integration in `Specifics.*` (a lower layer never
    // sees a higher one), reset on SubsystemRegistration by that installer.
    // Docs/Architecture/SPECIFICS_LAYER.md

    /// <summary> The platform this build mirrors achievement unlocks into. </summary>
    public static class AchievementPlatformProvider
    {
        /// <summary> Null in every build without a platform mirror. </summary>
        public static IAchievementPlatform Platform;
    }
}
