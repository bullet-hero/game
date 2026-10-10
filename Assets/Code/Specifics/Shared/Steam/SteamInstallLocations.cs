using System;
using System.Collections.Generic;
using System.IO;
using BH.Services.Shared.Build;

namespace BH.Specifics.Shared.Steam
{
    // The answer of last resort: a table of GUESSES for when `SteamApps.AppInstallDir` cannot answer.
    // Per-platform part is DATA, not `#if`. The registry is unavailable (no Microsoft.Win32.Registry under
    // NET_Standard_2_0). Why: BUILD_SPECIFICATIONS.md

    /// <summary> Where the Steam client is likely installed, per platform. </summary>
    public static class SteamInstallLocations
    {
        /// <summary> Folder Steam keeps its apps and workshop content under, inside its own root. </summary>
        public const string SteamAppsFolder = "steamapps";

        /// <summary> Every place the client might be on this platform, most likely first. Empty for a
        /// platform Steam does not ship on, which is not a failure - it is Android and iOS. </summary>
        public static List<string> Candidates(GamePlatform platform, string home,
            string programFilesX86, string programFiles)
        {
            var found = new List<string>();

            switch (platform)
            {
                case GamePlatform.Windows:
                    Add(found, programFilesX86, "Steam");
                    Add(found, programFiles, "Steam");
                    break;

                case GamePlatform.Linux:
                    // `.steam/steam` is the symlink Steam maintains to wherever it actually put
                    // itself, so it comes first; the other two are where it points on a default
                    // install and on a Flatpak one.
                    Add(found, home, ".steam", "steam");
                    Add(found, home, ".local", "share", "Steam");
                    Add(found, home, ".var", "app", "com.valvesoftware.Steam", ".local", "share", "Steam");
                    break;

                case GamePlatform.MacOS:
                    Add(found, home, "Library", "Application Support", "Steam");
                    break;
            }

            return found;
        }

        /// <summary> The candidates for the platform this is running on. </summary>
        public static List<string> Candidates(GamePlatform platform)
            => Candidates(platform,
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles));

        private static void Add(List<string> found, string root, params string[] segments)
        {
            if (string.IsNullOrWhiteSpace(root)) return;

            var path = root;
            foreach (var segment in segments) path = Path.Combine(path, segment);
            if (!found.Contains(path)) found.Add(path);
        }
    }
}
