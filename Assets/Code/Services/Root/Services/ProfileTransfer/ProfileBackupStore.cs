using System;
using System.IO;

namespace BH.Services.Root.Services.ProfileTransfer
{
    /// <summary> What the one kept backup is, for the Settings line that names it. </summary>
    public readonly struct ProfileBackupInfo
    {
        public ProfileBackupInfo(DateTime createdUtc, long bytes)
        {
            CreatedUtc = createdUtc;
            Bytes = bytes;
        }

        /// <summary> When it was written. </summary>
        public DateTime CreatedUtc { get; }

        /// <summary> Its size on disk. </summary>
        public long Bytes { get; }
    }

    // EXACTLY ONE BACKUP EXISTS AT ANY TIME, decided with the author: it is the undo of the last
    // import, not a history. A new one is written beside the old under a temporary name and only then
    // replaces it, so a backup that fails half-way leaves the previous one intact rather than none.

    /// <summary> The one profile backup in <c>profile-backups/</c>. Thread-safe file operations only. </summary>
    public sealed class ProfileBackupStore
    {
        private const string PendingSuffix = ".tmp";

        private readonly ProfilePaths _paths;

        public ProfileBackupStore(ProfilePaths paths) => _paths = paths;

        /// <summary> The backup file's path. </summary>
        public string Path => _paths.BackupFile;

        /// <summary> Where a new backup is written before it replaces the old one. </summary>
        public string PendingPath => _paths.BackupFile + PendingSuffix;

        /// <summary> Whether a backup exists. </summary>
        public bool Exists => File.Exists(_paths.BackupFile);

        /// <summary> The backup's date and size, or null when there is none. </summary>
        public ProfileBackupInfo? Info
        {
            get
            {
                var file = new FileInfo(_paths.BackupFile);
                return file.Exists ? new ProfileBackupInfo(file.LastWriteTimeUtc, file.Length) : (ProfileBackupInfo?)null;
            }
        }

        /// <summary> Opens a stream <see cref="Commit"/> turns into the backup. </summary>
        public Stream OpenPending()
        {
            Directory.CreateDirectory(_paths.Backups);
            return new FileStream(PendingPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920);
        }

        /// <summary> Makes the pending file the backup, replacing the previous one. </summary>
        public void Commit()
        {
            if (File.Exists(_paths.BackupFile))
                File.Replace(PendingPath, _paths.BackupFile, null);
            else
                File.Move(PendingPath, _paths.BackupFile);
        }

        /// <summary> Drops a pending file a failed backup left behind. </summary>
        public void DiscardPending()
        {
            if (File.Exists(PendingPath)) File.Delete(PendingPath);
        }

        /// <summary> Opens the backup for reading. </summary>
        public Stream OpenRead() =>
            new FileStream(_paths.BackupFile, FileMode.Open, FileAccess.Read, FileShare.Read, 81920);

        /// <summary> Deletes the backup. </summary>
        public void Delete()
        {
            if (File.Exists(_paths.BackupFile)) File.Delete(_paths.BackupFile);
        }
    }
}
