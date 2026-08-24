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
    // A BACKUP IS NOT A SAVE, and every decision here follows from that one line. It is written to
    // `backups/<level id>/`, never into the level's own folder; it carries the level alone, never the
    // metadata, the audio or the images; and nothing in the game ever reads one back on its own. It
    // exists for the case where the author's saved file is the thing that went wrong - so it must
    // outlive the level folder, and it must never be able to damage it.
    //
    // Restoring one is therefore a deliberate act, and a legible one: copy the file into the level's
    // folder and rename it to `level.json` (or `level.bson`). That is the whole procedure with or
    // without this class - `RestoreBackup` below only does it on the author's behalf, behind a
    // confirmation - which is the point of writing plain level files rather than an archive format
    // of our own.
    public class LevelBackupService
    {
        // Sortable, filename-safe on every platform, and second-resolution because that is what makes
        // it readable at a glance - the ordinal sort of these names IS chronological order, which is
        // what both the rotation below and the newest-first listing rely on instead of reading file
        // timestamps (a copied or synced folder loses those; the name travels with the file).
        public const string TimestampFormat = "yyyy-MM-dd_HH-mm-ss";

        private readonly FileLoaderService _fileLoader;

        public LevelBackupService(FileLoaderService fileLoader)
        {
            _fileLoader = fileLoader;
        }

        // The FORMAT is the level's own, not a choice made here: a backup of a bson level is bson, so
        // restoring it is a rename and nothing else. `maxFiles` is the author's `MaxAutosaveFiles` -
        // the depth of the safety net, traded against disk, and it is applied AFTER the write so a
        // failed write never costs an existing copy.

        /// <summary> Writes one backup of a level and drops the oldest ones past `maxFiles`. </summary>
        public async UniTask<FileInfo> SaveBackup(LevelId levelId, Level level, SerializationType format,
            int maxFiles, DateTime timestamp, CancellationToken token = default)
        {
            var directory = PathUtils.GetBackupsDirectoryInfo(levelId);
            if (!directory.Exists) directory.Create();

            var baseName = ResolveFreeBaseName(directory, timestamp);
            await _fileLoader.SaveEnvelope(directory, baseName, level, format, token);

            Prune(directory, maxFiles);
            return new FileInfo(Path.Combine(directory.FullName, baseName + format.ToFileExtension()));
        }

        // RESTORING IS A FILE COPY, NOT A LOAD, and that is what makes it trustworthy: the bytes that
        // reach `level.*` are the bytes that were backed up, so nothing this project might have
        // changed about serialization since can rewrite them on the way in. Reading the model and
        // saving it back would also cost the whole serialize again, for a worse result.
        //
        // THE ORDER OF THE THREE STEPS IS THE CORRECTNESS, and it is not the obvious one:
        //
        // 1. the chosen backup is read into memory FIRST. Step 2 rotates, and rotation can delete the
        //    very file being restored from (restore the oldest of `MaxAutosaveFiles` copies and the
        //    one this step adds pushes it out) - by then its bytes are already held;
        // 2. what is being REPLACED is copied into the backups folder, so a restore is itself
        //    undoable by restoring the copy it just made. This is the one operation here that
        //    destroys the author's own saved file, so it is the one that must leave a way back;
        // 3. only then is `level.*` overwritten, and the OTHER format's `level.*` removed - the same
        //    "one (directory, base name) pair names exactly one file" rule `SaveEnvelope` enforces.
        //    Restoring a bson backup into a folder holding `level.json` would otherwise leave the
        //    json behind, and `PathUtils.FindDataFile` prefers it unconditionally, so the restore
        //    would look like it did nothing at all.

        /// <summary> Replaces a level's own `level.*` with one of its backups, backing up what it
        /// replaces first. </summary>
        public async UniTask RestoreBackup(FileInfo backup, DirectoryInfo levelDirectory, LevelId levelId,
            int maxFiles, DateTime timestamp, CancellationToken token = default)
        {
            if (backup == null || !backup.Exists)
                throw new FileNotFoundException("The backup is gone.", backup?.FullName ?? "<null>");

            var bytes = await File.ReadAllBytesAsync(backup.FullName, token);

            var extension = backup.Extension;
            if (!IsDataFile(extension))
                throw new InvalidOperationException($"{backup.Name} is not a level file.");

            BackUpCurrentLevelFile(levelDirectory, levelId, timestamp, maxFiles);

            if (!levelDirectory.Exists) levelDirectory.Create();
            var restored = Path.Combine(levelDirectory.FullName, FileNames.LevelFileBaseName + extension);
            await File.WriteAllBytesAsync(restored, bytes, token);
            DeleteOtherLevelFormats(levelDirectory, extension);

            BHLogger.Log($"Restored {backup.Name} into {levelDirectory.Name}", null, nameof(LevelBackupService));
        }

        // A plain file copy rather than a `SaveBackup` of the level in memory, deliberately: what is
        // about to be lost is the FILE, and the model may well differ from it (unsaved edits) or be
        // unreadable (which is the case a restore exists for).
        private static void BackUpCurrentLevelFile(DirectoryInfo levelDirectory, LevelId levelId,
            DateTime timestamp, int maxFiles)
        {
            var current = PathUtils.FindDataFile(levelDirectory, FileNames.LevelFileBaseName);
            if (current == null) return;

            var directory = PathUtils.GetBackupsDirectoryInfo(levelId);
            if (!directory.Exists) directory.Create();

            var baseName = ResolveFreeBaseName(directory, timestamp);
            var target = Path.Combine(directory.FullName, baseName + current.Value.File.Extension);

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

        private static void DeleteOtherLevelFormats(DirectoryInfo levelDirectory, string writtenExtension)
        {
            foreach (SerializationType other in Enum.GetValues(typeof(SerializationType)))
            {
                var extension = other.ToFileExtension();
                if (extension == writtenExtension) continue;

                var stale = new FileInfo(Path.Combine(levelDirectory.FullName,
                    FileNames.LevelFileBaseName + extension));
                if (!stale.Exists) continue;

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
        }

        /// <summary> Every backup of one level, newest first. Empty when it has none. </summary>
        public static IReadOnlyList<FileInfo> GetBackups(LevelId levelId) =>
            GetBackups(PathUtils.GetBackupsDirectoryInfo(levelId));

        /// <summary> The name one backup taken at that moment is written under, extension excluded. </summary>
        public static string GetBaseName(DateTime timestamp) =>
            FileNames.BackupLevelFilePrefix + timestamp.ToString(TimestampFormat, CultureInfo.InvariantCulture);

        // Two backups inside one second are not the ordinary case - the timer that drives them counts
        // in seconds at the least - but "save now" beside a firing timer can produce it, and silently
        // overwriting the first one would lose exactly the copy the author asked for. The suffix sorts
        // AFTER the bare name ('.' < '_' ordinally), so appending one keeps chronological order.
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

        // Both extensions, not just the one about to be written: `FileLoaderService.SaveEnvelope`
        // removes the other format's file under the same base name, so a name that looks free in one
        // format and is taken in the other would delete a real backup on the way past.
        private static bool AnyFormatExists(DirectoryInfo directory, string baseName) =>
            PathUtils.FindDataFile(directory, baseName) != null;

        private static IReadOnlyList<FileInfo> GetBackups(DirectoryInfo directory)
        {
            if (!directory.Exists) return Array.Empty<FileInfo>();

            return directory
                .GetFiles(FileNames.BackupLevelFilePrefix + "*")
                .Where(file => IsDataFile(file.Extension))
                .OrderByDescending(file => file.Name, StringComparer.Ordinal)
                .ToArray();
        }

        private static bool IsDataFile(string extension) =>
            extension.Equals(".json", StringComparison.OrdinalIgnoreCase) ||
            extension.Equals(".bson", StringComparison.OrdinalIgnoreCase);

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