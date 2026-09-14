using BH.Shared.Utils;

namespace BH.Services.Shared.Build
{
    // WHAT A BUILD IS, in the three words a bug report needs: which platform, which store, and
    // whether it was compiled to ship or to be stepped through. It reads beside the three version
    // numbers (`Shared`'s VersionText) because those three alone do not identify a binary at all -
    // every store ships the same `gv`, and the Debug and Release halves of one pair differ in
    // whether Burst and il2cpp's checks are there, which is most of what a performance or crash
    // report is about.
    //
    // DELIBERATELY NOT TRANSLATED. These are the enum members BUILD_CLIENT.md names and the variant
    // `BuildProfileGenerator` writes; a report quoting them in the reader's language names nothing
    // anyone here can grep for.
    //
    // The variant arrives as a BOOL rather than as the Editor's BuildProfileVariant, which is
    // Editor-only by design - see its header, nothing at runtime may branch on it. This does not
    // branch on it, it prints it, and `DebugUtils.IsDebug` is the project's one answer to that
    // question. It says Debug in the Editor, which is the honest answer: an Editor session is not a
    // Release build of anything.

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
