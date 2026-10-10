using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.SDK.Models.Primitives;
using BH.SDK.Serialization.Serializers;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;

namespace BH.Core.Services
{
    // A BACKUP IS NOT A SAVE: it lives in backups/<level id>/, carries the level alone, is never read back
    // on its own, and a protected level's backup is encrypted with the same passphrase. Restoring is a
    // byte copy. Why: Docs/Issues/AUTOSAVE_HISTORY.md
    public class LevelBackupService
    {
        // Sortable, filename-safe: the ordinal sort IS chronological (file times do not survive a copy).
        public const string TimestampFormat = "yyyy-MM-dd_HH-mm-ss";

        private readonly FileLoaderService _fileLoader;

        public LevelBackupService(FileLoaderService fileLoader)
        {
            _fileLoader = fileLoader;
        }

        // The format and passphrase are the level's own (none passed = unprotected); Core never holds a
        // passphrase. Rotation runs AFTER the write, so a failed write never costs a copy.

        /// <summary> Writes one backup of a level and drops the oldest ones past `maxFiles`. </summary>
        public async UniTask<FileInfo> SaveBackup(LevelId levelId, Level level, SerializationType format,
            int maxFiles, DateTime timestamp, char[] passphrase = null, CancellationToken token = default)
        {
            var payload = await _fileLoader.SerializeEnvelopeBytes(level, format, token);
            return await SaveBackup(levelId, payload, format, maxFiles, timestamp, passphrase, token);
        }

        // The payload is the caller's when it already has one; encryption is not shared (FILE_IO.md).

        /// <summary> The same backup from a level that has already been serialized. </summary>
        public async UniTask<FileInfo> SaveBackup(LevelId levelId, byte[] payload, SerializationType format,
            int maxFiles, DateTime timestamp, char[] passphrase = null, CancellationToken token = default)
        {
            var directory = PathUtils.GetBackupsDirectoryInfo(levelId);
            if (!directory.Exists) directory.Create();

            var baseName = ResolveFreeBaseName(directory, timestamp);
            var suffix = format.ToFileExtension();
            if (passphrase is { Length: > 0 }) suffix += FileNames.EncryptedExtension;

            await _fileLoader.WriteEnvelopeBytes(directory, baseName, payload, format, passphrase,
                nameof(Level), token);

            // ON THE POOL, because the await above resumes on the main thread: a rotation left here
            // enumerates a directory and deletes files mid-frame, on a timer. It still runs after the
            // write, which is the whole of what the rotation's own rule asks for.
            await UniTask.RunOnThreadPool(() => Prune(directory, maxFiles), cancellationToken: token);
            return new FileInfo(Path.Combine(directory.FullName, baseName + suffix));
        }

        // A restore is a file COPY, not a load, and the ORDER of its three steps is the correctness: read the
        // backup, back up what is replaced, then overwrite. Why: Docs/Issues/AUTOSAVE_HISTORY.md, section 8

        /// <summary> Replaces a level's own `level.*` with one of its backups, backing up what it
        /// replaces first. </summary>
        public async UniTask RestoreBackup(FileInfo backup, DirectoryInfo levelDirectory, LevelId levelId,
            int maxFiles, DateTime timestamp, CancellationToken token = default)
        {
            if (backup == null || !backup.Exists)
                throw new FileNotFoundException("The backup is gone.", backup?.FullName ?? "<null>");

            var bytes = await File.ReadAllBytesAsync(backup.FullName, token);

            // NOT `backup.Extension`, which answers ".gpg" for a protected backup and would restore
            // it as `level.gpg` - a name nothing probes for and whose format nothing could recover.
            // The suffix travels with the bytes, so the restored file keeps both halves of it.
            var suffix = DataSuffixOf(backup.Name);
            if (suffix == null)
                throw new InvalidOperationException($"{backup.Name} is not a level file.");

            BackUpCurrentLevelFile(levelDirectory, levelId, timestamp, maxFiles);

            if (!levelDirectory.Exists) levelDirectory.Create();
            var restored = Path.Combine(levelDirectory.FullName, FileNames.LevelFileBaseName + suffix);
            await File.WriteAllBytesAsync(restored, bytes, token);
            DeleteOtherLevelFormats(levelDirectory, suffix);

            BHLogger.Log($"Restored {backup.Name} into {levelDirectory.Name}", null, nameof(LevelBackupService));
        }

        // A plain file copy rather than a `SaveBackup` of the level in memory, deliberately: what is
        // about to be lost is the FILE, and the model may well differ from it (unsaved edits) or be
        // unreadable (which is the case a restore exists for).
        private static void BackUpCurrentLevelFile(DirectoryInfo levelDirectory, LevelId levelId,
            DateTime timestamp, int maxFiles)
        {
            // THE PROTECTED TWIN COUNTS AS THE CURRENT FILE, and missing it is how this method used
            // to fail quietly: a protected level has no `level.json` at all, so the probe found
            // nothing, returned, and the restore overwrote the author's only copy with no way back.
            var current = PathUtils.FindDataFile(levelDirectory, FileNames.LevelFileBaseName)
                          ?? PathUtils.FindProtectedDataFile(levelDirectory, FileNames.LevelFileBaseName);
            if (current == null) return;

            var directory = PathUtils.GetBackupsDirectoryInfo(levelId);
            if (!directory.Exists) directory.Create();

            var baseName = ResolveFreeBaseName(directory, timestamp);
            var target = Path.Combine(directory.FullName,
                baseName + (DataSuffixOf(current.Value.File.Name) ?? current.Value.File.Extension));

            try
            {
                current.Value.File.CopyTo(target);
            }
            // Best-effort, like the rotation: the restore the author asked for must not be refused
            // because the safety copy could not be written.
            catch (Exception e)
            {
                BHLogger.LogError($"Can't back up {current.Value.File.FullName} before restoring ({e})", null,
                    nameof(LevelBackupService));
                return;
            }

            Prune(directory, maxFiles);
        }

        // Every format contributes two files; the encrypted twin goes too (rule of FileLoaderService).
        private static void DeleteOtherLevelFormats(DirectoryInfo levelDirectory, string writtenSuffix)
        {
            foreach (SerializationType other in Enum.GetValues(typeof(SerializationType)))
            {
                var extension = other.ToFileExtension();

                DeleteIfStale(levelDirectory, extension, writtenSuffix);
                DeleteIfStale(levelDirectory, extension + FileNames.EncryptedExtension, writtenSuffix);
            }
        }

        private static void DeleteIfStale(DirectoryInfo levelDirectory, string suffix, string writtenSuffix)
        {
            if (suffix == writtenSuffix) return;

            var stale = new FileInfo(Path.Combine(levelDirectory.FullName,
                FileNames.LevelFileBaseName + suffix));
            if (!stale.Exists) return;

            try
            {
                stale.Delete();
            }
            catch (Exception e)
            {
                BHLogger.LogError($"Can't remove stale {stale.FullName} ({e})", null,
                    nameof(LevelBackupService));
            }
        }

        /// <summary> Every backup of one level, newest first. Empty when it has none. </summary>
        public static IReadOnlyList<FileInfo> GetBackups(LevelId levelId) =>
            GetBackups(PathUtils.GetBackupsDirectoryInfo(levelId));

        /// <summary> The name one backup taken at that moment is written under, extension excluded. </summary>
        public static string GetBaseName(DateTime timestamp) =>
            FileNames.BackupLevelFilePrefix + timestamp.ToString(TimestampFormat, CultureInfo.InvariantCulture);

        // A second backup inside one second gets a suffix that sorts AFTER the bare name ('.' < '_').
        private static string ResolveFreeBaseName(DirectoryInfo directory, DateTime timestamp)
        {
            var baseName = GetBaseName(timestamp);
            if (!AnyFormatExists(directory, baseName)) return baseName;

            for (var attempt = 2; attempt < 100; attempt++)
            {
                var candidate = baseName + "_" + attempt.ToString(CultureInfo.InvariantCulture);
                if (!AnyFormatExists(directory, candidate)) return candidate;
            }

            return baseName + "_" + Guid.NewGuid().ToString("N");
        }

        // Every format AND its encrypted twin: SaveEnvelope removes other files under the same base name.
        private static bool AnyFormatExists(DirectoryInfo directory, string baseName) =>
            PathUtils.FindDataFile(directory, baseName) != null ||
            PathUtils.FindProtectedDataFile(directory, baseName) != null;

        private static IReadOnlyList<FileInfo> GetBackups(DirectoryInfo directory)
        {
            if (!directory.Exists) return Array.Empty<FileInfo>();

            return directory
                .GetFiles(FileNames.BackupLevelFilePrefix + "*")
                .Where(file => DataSuffixOf(file.Name) != null)
                .OrderByDescending(file => file.Name, StringComparer.Ordinal)
                .ToArray();
        }

        // The whole tail past the base name, since a protected backup restores as level.json.gpg.
        // Null = not a level file (a backups folder is a place an author drops things).
        private static string DataSuffixOf(string fileName)
        {
            var name = fileName;
            var encrypted = name.EndsWith(FileNames.EncryptedExtension, StringComparison.OrdinalIgnoreCase);
            if (encrypted) name = name[..^FileNames.EncryptedExtension.Length];

            if (!SerializationTypeExtensions.TryFromFileExtension(Path.GetExtension(name), out var format))
                return null;

            return format.ToFileExtension() + (encrypted ? FileNames.EncryptedExtension : string.Empty);
        }

        // Which levels have copies: backups outlive their level. A non-Guid subfolder is left alone.

        /// <summary> Every level that has a backups folder. Empty when the root does not exist. </summary>
        public static IReadOnlyList<LevelId> ListBackedUpLevels()
        {
            var result = new List<LevelId>();
            var root = PathUtils.GetBackupsDirectoryInfo();
            if (!root.Exists) return result;

            foreach (var directory in root.GetDirectories())
            {
                if (Guid.TryParse(directory.Name, out var guid)) result.Add(new LevelId(guid));
            }

            return result;
        }

        // Best-effort with a log, exactly like Prune below and for the same reason: one folder that
        // will not go must not take the rest of a cleanup with it, and the count handed back is then
        // honest about what actually happened.

        /// <summary> Removes one level's backups folder whole. False when there was none. </summary>
        public static async UniTask<bool> DeleteBackups(LevelId levelId)
        {
            var directory = PathUtils.GetBackupsDirectoryInfo(levelId);
            if (!directory.Exists) return false;

            return await UniTask.RunOnThreadPool(() => TryDeleteDirectory(directory));
        }

        /// <summary> Removes several levels' backups. Returns how many folders actually went. </summary>
        public static async UniTask<int> DeleteBackups(IReadOnlyList<LevelId> levelIds)
        {
            if (levelIds == null) return 0;

            var deleted = 0;
            for (var i = 0; i < levelIds.Count; i++)
            {
                if (await DeleteBackups(levelIds[i])) deleted++;
            }

            return deleted;
        }

        /// <summary> Removes every level's backups. Returns how many folders went. </summary>
        public static async UniTask<int> ClearAllBackups()
        {
            var root = PathUtils.GetBackupsDirectoryInfo();
            if (!root.Exists) return 0;

            return await UniTask.RunOnThreadPool(() =>
            {
                var deleted = 0;
                foreach (var directory in root.GetDirectories())
                {
                    if (TryDeleteDirectory(directory)) deleted++;
                }

                return deleted;
            });
        }

        private static bool TryDeleteDirectory(DirectoryInfo directory)
        {
            try
            {
                directory.Delete(recursive: true);
                return true;
            }
            catch (Exception e)
            {
                BHLogger.LogError($"Can't remove backups folder {directory.FullName} ({e})", null,
                    nameof(LevelBackupService));
                return false;
            }
        }

        // Rotation is best-effort by design: a copy that will not delete (open elsewhere, read-only,
        // a locked network share) is reported and left alone rather than being allowed to fail the
        // backup that has already been written successfully.
        private static void Prune(DirectoryInfo directory, int maxFiles)
        {
            if (maxFiles < 1) return;

            var backups = GetBackups(directory);
            for (var i = maxFiles; i < backups.Count; i++)
            {
                try
                {
                    backups[i].Delete();
                }
                catch (Exception e)
                {
                    BHLogger.LogError($"Can't remove old backup {backups[i].FullName} ({e})", null,
                        nameof(LevelBackupService));
                }
            }
        }
    }
}