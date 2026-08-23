namespace BH.Services.Shared.Build
{
    // The five platforms BUILD_CLIENT.md names, and nothing else: consoles and servers are out of
    // reach, so a value for them would be a promise the project cannot keep. WebGL is absent for the
    // same reason.
    //
    // Undefined is 0 rather than Windows, unlike GameDistributionChannel where Independent is 0. The
    // two zeroes answer different questions: a build with no channel symbol genuinely IS the
    // independent one, while a build on a platform this enum does not name is not "Windows" - it is
    // a platform nothing here was written for, and saying so is what lets a caller notice.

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