using System.IO;
using BH.SDK.Models;
using BH.SDK.Models.Profile;
using BH.SDK.Services.Profile;

namespace BH.Services.Root.Services.ProfileTransfer
{
    // Captured ONCE, on the main thread: Application.persistentDataPath is a Unity call, and every
    // path below is used from the thread pool where it may not be made.

    /// <summary> Where the profile lives and where its transfer works, resolved from the profile root. </summary>
    public sealed class ProfilePaths
    {
        public ProfilePaths(string root)
        {
            Root = root;
            Backups = Path.Combine(root, FileNames.ProfileBackupsDirectory);
            Staging = Path.Combine(Backups, FileNames.ProfileStagingDirectory);
            BackupFile = Path.Combine(Backups, FileNames.ProfileBackupFileName);
        }

        /// <summary> The profile root, <c>persistentDataPath</c>. </summary>
        public string Root { get; }

        /// <summary> <c>profile-backups/</c> - the one backup and every temporary of a transfer. </summary>
        public string Backups { get; }

        /// <summary> <c>profile-backups/staging/</c> - an import's working folder. </summary>
        public string Staging { get; }

        /// <summary> The one kept backup. </summary>
        public string BackupFile { get; }

        /// <summary> Where an import unpacks to, mirroring the profile root. </summary>
        public string Unpacked => Path.Combine(Staging, "new");

        /// <summary> Where a merge builds the trees it then swaps in. </summary>
        public string Merged => Path.Combine(Staging, "merged");

        /// <summary> The live path a category owns. </summary>
        public string LiveOf(ProfileCategory category) => Path.Combine(Root, ProfileLayout.RootOf(category));

        /// <summary> The unpacked path a category owns. </summary>
        public string UnpackedOf(ProfileCategory category) => Path.Combine(Unpacked, ProfileLayout.RootOf(category));
    }
}
