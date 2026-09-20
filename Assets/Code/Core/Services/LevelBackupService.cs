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
    // folder and rename it to `level.json` (or `level.blob`). That is the whole procedure with or
    // without this class - `RestoreBackup` below only does it on the author's behalf, behind a
    // confirmation - which is the point of writing plain level files rather than an archive format
    // of our own.
    //
    // A BACKUP OF A PROTECTED LEVEL IS PROTECTED, with that level's own passphrase, and this is the
    // one thing here that is not a convenience. Backups went through `SaveEnvelope` and were
    // therefore written in the CLEAR: an author who put a password on a level got
    // `backup_level_*.json` accumulating beside it, on a timer, holding exactly the content the
    // password was for. The encryption is the level's own, so the file is `backup_level_*.json.gpg`
    // and `gpg -d` opens it - a backup the author cannot read would be no backup at all.
    //
    // WHAT RESTORING A BACKUP OF THE OTHER KIND DOES follows from a restore being a byte copy: an
    // encrypted backup restores as `level.*.gpg` and the level is protected again under the
    // passphrase that backup was written with, while a plain one restores as `level.*` and the level
    // is no longer protected. Both are honest - the bytes are what they are - and neither can
    // silently produce a file nobody can open.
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

        // The FORMAT is the level's own, not a choice made here: a backup of a blob level is blob, so
        // restoring it is a rename and nothing else. `maxFiles` is the author's `MaxAutosaveFiles` -
        // the depth of the safety net, traded against disk, and it is applied AFTER the write so a
        // failed write never costs an existing copy.
        //
        // The PASSPHRASE is the level's own too, and passing none is what an unprotected level does -
        // the same argument `LevelLoaderService.SaveLevelProtected` takes, for the same reason. Core
        // never holds one: which passphrases this run has been told is `Services.Root`'s
        // LevelProtectionService, one layer up, and it hands one down per call.

        /// <summary> Writes one backup of a level and drops the oldest ones past `maxFiles`. </summary>
        public async UniTask<FileInfo> SaveBackup(LevelId levelId, Level level, SerializationType format,
            int maxFiles, DateTime timestamp, char[] passphrase = null, CancellationToken token = default)
        {
            var payload = await _fileLoader.SerializeEnvelopeBytes(level, format, token);
            return await SaveBackup(levelId, payload, format, maxFiles, timestamp, passphrase, token);
        }

        // THE PAYLOAD IS THE CALLER'S WHEN THE CALLER ALREADY HAS ONE, and on the autosave path it
        // does: the same level reaches `backups/` and the level's own folder in the same pass, so
        // serializing it twice is the whole walk and the whole buffer for bytes that are equal by
        // construction. What is NOT shared is the encryption - a passphrase binds the plaintext to
        // the name it is written under, so the two files differ even here. See FileLoaderService.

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
        //    Restoring a blob backup into a folder holding `level.json` would otherwise leave the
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

        // EVERY FORMAT CONTRIBUTES TWO FILES, and the encrypted twin is the one that bites: restoring
        // a plain backup over a protected level would leave `level.json.gpg` beside the `level.json`
        // just written, and the loader consults the protected probe first - so the restore would
        // appear to do nothing and go on asking for a passphrase. Same rule and same reasoning as
        // FileLoaderService.DeleteOtherFormats, one layer down.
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

        // Every format AND its encrypted twin, not just the one about to be written:
        // `FileLoaderService.SaveEnvelope` removes every other file under the same base name, so a
        // name that looks free in one shape and is taken in another would delete a real backup on the
        // way past - and a level that gained or lost its passphrase between two backups has both.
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

        // THE SUFFIX IS THE WHOLE TAIL PAST THE BASE NAME, one string rather than two, because every
        // consumer needs both halves at once: a protected backup restores as `level.json.gpg` and the
        // sweep compares against that exact tail. Null means "not a level file", which is what keeps
        // a stray `.txt` out of the listing - and it is returned rather than thrown, since a backups
        // folder is a place an author drops things.
        private static string DataSuffixOf(string fileName)
        {
            var name = fileName;
            var encrypted = name.EndsWith(FileNames.EncryptedExtension, StringComparison.OrdinalIgnoreCase);
            if (encrypted) name = name[..^FileNames.EncryptedExtension.Length];

            if (!SerializationTypeExtensions.TryFromFileExtension(Path.GetExtension(name), out var format))
                return null;

            return format.ToFileExtension() + (encrypted ? FileNames.EncryptedExtension : string.Empty);
        }

        // WHICH LEVELS HAVE COPIES KEPT FOR THEM. Backups live outside the level folder so they
        // survive it being zipped, shared and deleted - and the price of that is that they survive
        // the level being deleted too, with nothing to sweep them up. This is what a cleanup lists.
        //
        // A subfolder whose name is not a Guid belongs to something else and is left alone: the
        // backups root is a place an author drops things, the same assumption DataSuffixOf already
        // makes one level down.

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