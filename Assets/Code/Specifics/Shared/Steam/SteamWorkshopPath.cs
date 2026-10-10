using System;
using System.Globalization;
using System.IO;
using System.Security;
using BH.Services.Shared.Build;

namespace BH.Specifics.Shared.Steam
{
    // Arithmetic on the path Steam itself reported (`SteamApps.AppInstallDir`): up two folders, down into
    // `workshop/content/<appid>`; no `#if`, no per-OS default. It does NOT check that the result exists: a
    // wrong layout then reads as "nothing subscribed" instead of a hard failure. Pure.

    /// <summary> The workshop content folder for an app, from that app's install folder. </summary>
    public static class SteamWorkshopPath
    {
        /// <summary> The workshop content folder inside a Steam LIBRARY root - the same folder
        /// <see cref="Resolve"/> arrives at, for a caller that already knows the library rather than
        /// one game inside it. Null on an unset app id or an empty root. Never throws. </summary>
        public static string InLibrary(string libraryRoot, uint appId)
        {
            if (appId == BuildSpec.NoSteamAppId) return null;
            if (string.IsNullOrWhiteSpace(libraryRoot)) return null;

            try
            {
                return Path.GetFullPath(Path.Combine(libraryRoot,
                    SteamInstallLocations.SteamAppsFolder, "workshop", "content",
                    appId.ToString(CultureInfo.InvariantCulture)));
            }
            catch (Exception exception) when (exception is ArgumentException
                                              || exception is NotSupportedException
                                              || exception is PathTooLongException
                                              || exception is SecurityException)
            {
                return null;
            }
        }

        /// <summary> The workshop content folder for <paramref name="appId"/>, or null when the app
        /// id is unset or Steam reported no install folder. Never throws. </summary>
        public static string Resolve(string installDirectory, uint appId)
        {
            if (appId == BuildSpec.NoSteamAppId) return null;
            if (string.IsNullOrWhiteSpace(installDirectory)) return null;

            try
            {
                // GetFullPath is what collapses the two `..` segments and settles the separators, so
                // a trailing slash on what Steam handed back changes nothing about the answer.
                return Path.GetFullPath(Path.Combine(installDirectory, "..", "..",
                    "workshop", "content", appId.ToString(CultureInfo.InvariantCulture)));
            }
            catch (Exception exception) when (exception is ArgumentException
                                              || exception is NotSupportedException
                                              || exception is PathTooLongException
                                              || exception is SecurityException)
            {
                // This runs while the container is being built, so it may not throw: a malformed
                // install path costs the workshop source, not the game.
                return null;
            }
        }
    }
}