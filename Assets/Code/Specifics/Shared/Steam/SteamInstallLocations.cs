using System;
using System.Collections.Generic;
using System.IO;
using BH.Services.Shared.Build;

namespace BH.Specifics.Shared.Steam
{
    // WHERE THE STEAM CLIENT ITSELF MIGHT BE, and this is the answer of last resort rather than a
    // preferred one. `SteamApps.AppInstallDir` is what the client says about itself and is always
    // right; this is a list of GUESSES, used only when the client cannot answer - which is exactly
    // the case of a build that was not installed through Steam, i.e. every development build.
    //
    // THE PROJECT REJECTED THIS ONCE AND THE REJECTION IS BEING REVERSED ON PURPOSE, so the record
    // stays honest: it was rejected in favour of `AppInstallDir`, and the trade held for as long as
    // the only case that mattered was a shipped build. It does not cover a build running beside a
    // Steam library it was never installed into, and that case is now a requirement. Both routes
    // ship; this one runs second.
    //
    // THE PER-PLATFORM PART IS DATA, NOT BRANCHING LOGIC. One table, one lookup, no `#if`: the
    // caller says which platform it is and gets a list of paths back. That keeps the whole feature
    // free of the per-OS control flow `SteamWorkshopPath`'s header is proud of avoiding, and it is
    // what makes the table testable on a machine running none of the platforms in it.
    //
    // THE REGISTRY IS NOT AN OPTION HERE, and that is measured rather than assumed:
    // `Microsoft.Win32.Registry.dll` is in neither the player's nor the Editor's assembly references
    // under this project's `NET_Standard_2_0` profile. So a Windows client installed somewhere other
    // than Program Files is not found by this - `libraryfolders.vdf` covers relocated LIBRARIES, not
    // a relocated client.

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
