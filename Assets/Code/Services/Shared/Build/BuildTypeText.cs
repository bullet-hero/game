using BH.Shared.Utils;

namespace BH.Services.Shared.Build
{
    // Deliberately NOT translated: these are the enum members BUILD_CLIENT.md names, which a report must be
    // greppable by. The variant arrives as a bool because BuildProfileVariant is Editor-only; see
    // `DebugUtils.IsDebug`. Why: BUILD_SPECIFICATIONS.md

    /// <summary> The <c>Platform, Channel, Variant</c> tail of the version line. </summary>
    public static class BuildTypeText
    {
        /// <summary> What a build compiled to be debugged calls itself. </summary>
        public const string DebugName = "Debug";

        /// <summary> What a build compiled to ship calls itself. </summary>
        public const string ReleaseName = "Release";

        /// <summary> The three words, comma-separated like the numbers they follow. </summary>
        public static string Of(GamePlatform platform, GameDistributionChannel channel, bool debug) =>
            platform.ToString() + ", " + channel + ", " + (debug ? DebugName : ReleaseName);

        /// <summary> The three words for the build this code is running in. </summary>
        public static string Current(GamePlatform platform, GameDistributionChannel channel) =>
            Of(platform, channel, DebugUtils.IsDebug());
    }
}
