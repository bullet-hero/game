using System;
using System.IO;
using BH.Services.Shared.Build;

namespace BH.Services.Editor.Build
{
    // The two decisions the Steam plugin gate rests on, kept pure so both halves of it are testable
    // with no build, no Steam running and no store credentials anywhere.
    //
    // THEY ARE SHARED ON PURPOSE. `SteamPluginGate` keeps the binaries out of a player and
    // `SteamPluginBuildVerifier` checks the finished output for them; two copies of "which channel
    // ships Steam" or of "where this build's own files live" is how a guard passes while the
    // artifact it guards is wrong. One computation used twice, the shape `OnScreenLayout` already
    // takes for the touch controls.

    /// <summary> Whether a build ships the Steam plugins, and which folder is its own. </summary>
    public static class SteamPluginPolicy
    {
        /// <summary> The folder every Steam binary is imported into. Everything under it is gated,
        /// nothing outside it is - so installing the SDK here IS the registration. </summary>
        public const string PluginRoot = "Assets/Plugins/Facepunch.Steamworks";

        /// <summary> Whether a build for this channel carries the Steam plugins at all. </summary>
        public static bool IncludeInBuild(GameDistributionChannel channel)
            => channel == GameDistributionChannel.Steam;

        // THE SEPARATOR IS PART OF THE PREFIX. A bare StartsWith would also claim a sibling folder
        // whose name merely begins with this one - `Facepunch.Steamworks.Extra` - and strip a plugin
        // that has nothing to do with Steam out of every build, silently, since nothing here reports
        // what it excluded.

        /// <summary> Whether an asset path lies under <see cref="PluginRoot"/>. </summary>
        public static bool IsGated(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath)) return false;
            var normalized = assetPath.Replace('\\', '/');
            return normalized.StartsWith(PluginRoot + "/", StringComparison.OrdinalIgnoreCase);
        }

        // WHERE A SWEEP MAY DELETE, and it is deliberately the narrowest folder that can hold a
        // native plugin rather than "wherever the build was written". An author picks the output
        // folder and may keep anything at all beside the executable; what Unity itself wrote is the
        // `*_Data` folder next to it. A macOS `.app` and an Android Gradle project are already
        // directories, so there the output path IS that folder.
        //
        // The fall back to the executable's own directory covers a platform whose content folder is
        // named otherwise. It is safe because only exact plugin FILE NAMES are ever removed - a
        // stray `steam_api64.dll` beside a non-Steam build is the thing being deleted, not collateral.

        /// <summary> The folder a finished build's own files live in, or null when the output path
        /// names nothing that exists. </summary>
        public static string ResolveContentRoot(string outputPath)
        {
            if (string.IsNullOrEmpty(outputPath)) return null;
            if (Directory.Exists(outputPath)) return outputPath;

            var directory = Path.GetDirectoryName(outputPath);
            if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory)) return null;

            var data = Path.Combine(directory, Path.GetFileNameWithoutExtension(outputPath) + "_Data");
            return Directory.Exists(data) ? data : directory;
        }
    }
}
