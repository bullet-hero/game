using System;
using System.IO;
using BH.Services.Shared.Build;

namespace BH.Services.Editor.Build
{
    // The two decisions the Steam plugin gate rests on, pure so both halves are testable. Shared on purpose:
    // two copies of "which channel ships Steam" is how a guard passes while the artifact is wrong.

    /// <summary> Whether a build ships the Steam plugins, and which folder is its own. </summary>
    public static class SteamPluginPolicy
    {
        /// <summary> The folder every Steamworks binary is imported into. </summary>
        public const string SteamworksRoot = "Assets/Plugins/Facepunch.Steamworks";

        /// <summary> The vendored Discord Social SDK - Rich Presence ships in the Steam builds alone
        /// (`Assets/Code/Specifics/AGENTS.md`). Its importers carry `BH_BUILD_STEAM` Define
        /// Constraints too, which is exactly the gate `SteamPluginGate` refuses to trust on a native
        /// plugin, so it is gated here like the Steamworks binaries. </summary>
        public const string DiscordRoot = "Assets/Plugins/com.discord.partnersdk";

        /// <summary> Every folder the gate covers. Everything under one is gated, nothing outside
        /// them is - so installing an SDK there IS the registration. Each root is verified on its
        /// own: a Steam build missing one SDK's natives fails even when another's shipped. </summary>
        public static readonly string[] PluginRoots = { SteamworksRoot, DiscordRoot };

        /// <summary> Whether a build for this channel carries the Steam plugins at all. </summary>
        public static bool IncludeInBuild(GameDistributionChannel channel)
            => channel == GameDistributionChannel.Steam;

        // The separator is part of the prefix: a bare StartsWith would claim a sibling folder such as
        // `Facepunch.Steamworks.Extra` and silently strip it from every build.

        /// <summary> Whether an asset path lies under any of <see cref="PluginRoots"/>. </summary>
        public static bool IsGated(string assetPath)
        {
            foreach (var root in PluginRoots)
                if (IsUnder(assetPath, root))
                    return true;

            return false;
        }

        /// <summary> Whether an asset path lies under <paramref name="root"/>. </summary>
        public static bool IsUnder(string assetPath, string root)
        {
            if (string.IsNullOrEmpty(assetPath) || string.IsNullOrEmpty(root)) return false;
            var normalized = assetPath.Replace('\\', '/');
            return normalized.StartsWith(root + "/", StringComparison.OrdinalIgnoreCase);
        }

        // Where a sweep may delete: the narrowest folder that can hold a native plugin (the `*_Data` next to
        // the executable; a macOS .app or Gradle project IS a directory). Only exact plugin file names go.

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
