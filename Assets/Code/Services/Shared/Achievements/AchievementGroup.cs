namespace BH.Services.Shared.Achievements
{
    // Declaration order IS the order on screen. A member is never renamed: its string key derives from it.

    /// <summary> The heading an achievement is listed under. </summary>
    public enum AchievementGroup : byte
    {
        FirstSteps = 0,
        Clears = 1,
        Mastery = 2,
        Persistence = 3,
        Avatar = 4,
        Creator = 5,
        Secret = 6,
    }
}
