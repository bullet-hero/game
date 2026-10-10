namespace BH.Services.Shared.Build
{
    // The five platforms BUILD_CLIENT.md names, nothing else. Undefined is 0, not Windows: unlike
    // GameDistributionChannel.Independent, an unknown platform is not "Windows" and a caller must notice.

    /// <summary> A platform the game is built for, per BUILD_CLIENT.md. </summary>
    public enum GamePlatform : byte
    {
        Undefined = 0,
        Windows = 1,
        Linux = 2,
        MacOS = 3,
        Android = 4,
        IOS = 5,
    }
}