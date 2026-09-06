using System;
using System.Globalization;
using System.IO;
using System.Security;

namespace BH.Services.Shared.Steam
{
    // WHERE STEAM PUTS SUBSCRIBED CONTENT, as arithmetic on a path Steam itself reported rather than
    // as a location this project claims to know. Subscribed items always land in the SAME library as
    // the game they belong to, so the game's own install folder - `<library>/steamapps/common/<game>`
    // - locates them: up two folders, then down into `workshop/content/<appid>`.
    //
    // THAT IS ALSO THE WHOLE CROSS-PLATFORM STORY, and it is why there is not one `#if` and not one
    // per-OS default anywhere in this file. `C:\Program Files (x86)\Steam`, `~/.steam/steam` and
    // `~/Library/Application Support/Steam` all answer a question this never asks: only the client
    // knows where it put itself and which library the player installed into, and
    // `SteamApps.AppInstallDir` is how it says so on every platform at once. Guessing instead was
    // weighed and rejected before this shipped - walking up from `Application.dataPath` looking for
    // a folder named `steamapps`, and reading the install root out of the registry plus
    // `libraryfolders.vdf`; `LevelSourceKind` carries that record.
    //
    // IT DOES NOT CHECK THAT THE RESULT EXISTS, or that the folder two levels up is really named
    // `steamapps`. A path that is wrong because the layout changed produces a folder that is not
    // there, which every caller already handles as "nothing is subscribed" - and a validation rule
    // written against today's layout would turn that into a hard failure the day Steam moves.
    //
    // IT IS PURE so the arithmetic is testable with no Steam client, no live install and no Unity:
    // everything platform-shaped sits on the other side of the one string handed in.

    /// <summary> The workshop content folder for an app, from that app's install folder. </summary>
    public static class SteamWorkshopPath
    {
        /// <summary> App id meaning "nobody authored one". Zero is not a valid Steam app id, so it
        /// doubles as the unset marker everywhere this number is carried. </summary>
        public const uint NoAppId = 0;

        /// <summary> The workshop content folder inside a Steam LIBRARY root - the same folder
        /// <see cref="Resolve"/> arrives at, for a caller that already knows the library rather than
        /// one game inside it. Null on an unset app id or an empty root. Never throws. </summary>
        public static string InLibrary(string libraryRoot, uint appId)
        {
            if (appId == NoAppId) return null;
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
            if (appId == NoAppId) return null;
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