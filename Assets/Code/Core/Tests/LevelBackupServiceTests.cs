using System;
using System.Collections;
using System.IO;
using System.Linq;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.SDK.Models.Primitives;
using BH.SDK.Serialization;
using BH.SDK.Serialization.Serializers;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace BH.Core.Tests
{
    // These run against the REAL save root rather than a temp folder, because the id -> path mapping
    // is half of what is under test: a backup that lands anywhere other than
    // `backups/<level id>/` is unfindable by the one person who ever goes looking for it. Every
    // fixture uses a fresh `LevelId`, so it owns its whole folder and takes it with it on the way out.
    public class LevelBackupServiceTests
    {
        private static readonly DateTime Timestamp = new(2026, 8, 24, 18, 5, 3);

        // What is under test here is the FILE - its name, its listing, its restore - so the passphrase
        // only has to open what it locked. How a non-ASCII one reaches gpg is the crypto layer's own
        // question and is covered where it belongs, in the SDK's PgpSymmetricServiceTests.
        private static readonly char[] Passphrase = "level password".ToCharArray();

        private LevelId _levelId;
        private LevelBackupService _backup;

        // The LEVEL folder is a temp one, unlike the backups folder: `RestoreBackup` takes it as an
        // argument, and writing a half-built level into the real `levels/` would put a folder with a
        // level and no metadata in front of the level browser for as long as the run lasts.
        private DirectoryInfo _levelDirectory;

        [SetUp]
        public void SetUp()
        {
            _levelId = LevelId.NewId();
            _backup = new LevelBackupService(new FileLoaderService(new SerializationService()));

            _levelDirectory = new DirectoryInfo(Path.Combine(Path.GetTempPath(),
                "BH_LevelBackupServiceTests_" + Guid.NewGuid()));
            _levelDirectory.Create();
        }

        [TearDown]
        public void TearDown()
        {
            var directory = PathUtils.GetBackupsDirectoryInfo(_levelId);
            if (directory.Exists) directory.Delete(recursive: true);
            if (_levelDirectory.Exists) _levelDirectory.Delete(recursive: true);
        }

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public IEnumerator SaveBackup_WritesUnderTheLevelsOwnFolder() => WritesUnderOwnFolder().ToCoroutine();

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public IEnumerator SaveBackup_TwiceInOneSecond_KeepsBoth() => KeepsBoth().ToCoroutine();

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public IEnumerator SaveBackup_PastTheLimit_DropsTheOldest() => DropsTheOldest().ToCoroutine();

        private async UniTask WritesUnderOwnFolder()
        {
            var file = await _backup.SaveBackup(_levelId, new Level(), SerializationType.Json, 25, Timestamp);

            Assert.IsTrue(file.Exists, "The backup was reported as written but is not on disk.");
            Assert.AreEqual(PathUtils.GetBackupsDirectoryInfo(_levelId).FullName, file.Directory?.FullName,
                "The backup landed outside the level's own backup folder.");
            Assert.AreEqual(FileNames.BackupLevelFilePrefix + "2026-08-24_18-05-03.json", file.Name);
        }

        private async UniTask KeepsBoth()
        {
            var first = await _backup.SaveBackup(_levelId, new Level(), SerializationType.Json, 25, Timestamp);
            var second = await _backup.SaveBackup(_levelId, new Level(), SerializationType.Json, 25, Timestamp);

            Assert.AreNotEqual(first.Name, second.Name, "The second backup overwrote the first one.");

            var backups = LevelBackupService.GetBackups(_levelId);
            Assert.AreEqual(2, backups.Count);

            // Newest first, and the suffixed name has to sort as the newer of the two - the whole
            // rotation below is that ordering.
            Assert.AreEqual(second.Name, backups[0].Name);
        }

        private async UniTask DropsTheOldest()
        {
            const int maxFiles = 3;
            const int written = 6;

            for (var i = 0; i < written; i++)
                await _backup.SaveBackup(_levelId, new Level(), SerializationType.Json, maxFiles,
                    Timestamp.AddSeconds(i));

            var backups = LevelBackupService.GetBackups(_levelId);
            Assert.AreEqual(maxFiles, backups.Count, "Rotation kept the wrong number of backups.");

            var expected = Enumerable.Range(written - maxFiles, maxFiles)
                .Select(i => LevelBackupService.GetBaseName(Timestamp.AddSeconds(i)) + ".json")
                .Reverse();
            CollectionAssert.AreEqual(expected, backups.Select(file => file.Name),
                "Rotation dropped the newest backups instead of the oldest.");
        }

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public IEnumerator RestoreBackup_ReplacesTheLevelFile_AndBacksUpWhatItReplaced() =>
            RestoreReplacesAndBacksUp().ToCoroutine();

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public IEnumerator RestoreBackup_FromAnotherFormat_RemovesTheStaleLevelFile() =>
            RestoreRemovesStale().ToCoroutine();

        private async UniTask RestoreReplacesAndBacksUp()
        {
            var backup = await _backup.SaveBackup(_levelId, new Level(), SerializationType.Json, 25, Timestamp);
            var backedUp = await File.ReadAllTextAsync(backup.FullName);

            var levelFile = Path.Combine(_levelDirectory.FullName, FileNames.LevelFileBaseName + ".json");
            await File.WriteAllTextAsync(levelFile, "{\"live\":true}");

            await _backup.RestoreBackup(backup, _levelDirectory, _levelId, 25, Timestamp.AddMinutes(1));

            Assert.AreEqual(backedUp, await File.ReadAllTextAsync(levelFile),
                "The level file does not hold the backup's own bytes.");

            // The file that was replaced has to be recoverable, which is the whole reason a restore
            // writes one of its own before overwriting anything.
            var backups = LevelBackupService.GetBackups(_levelId);
            Assert.AreEqual(2, backups.Count, "The replaced level file was not backed up.");
            Assert.AreEqual("{\"live\":true}", await File.ReadAllTextAsync(backups[0].FullName));
        }

        private async UniTask RestoreRemovesStale()
        {
            var backup = await _backup.SaveBackup(_levelId, new Level(), SerializationType.Blob, 25, Timestamp);

            var stale = Path.Combine(_levelDirectory.FullName, FileNames.LevelFileBaseName + ".json");
            await File.WriteAllTextAsync(stale, "{}");

            await _backup.RestoreBackup(backup, _levelDirectory, _levelId, 25, Timestamp.AddMinutes(1));

            // `PathUtils.FindDataFile` prefers .json unconditionally, so a leftover one would make the
            // restore read as having done nothing at all.
            Assert.IsFalse(File.Exists(stale), "The old format's level file survived the restore.");
            Assert.IsTrue(File.Exists(Path.Combine(_levelDirectory.FullName,
                FileNames.LevelFileBaseName + ".blob")), "The restored level file is missing.");
        }

        // A BACKUP OF A PROTECTED LEVEL IS PROTECTED. It was written through the plain path, so an
        // author who put a password on a level got the content they were protecting accumulating in
        // the clear beside it, on a timer. These four cover the whole of what that changed.

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public IEnumerator SaveBackup_WithAPassphrase_WritesAnEncryptedFile() =>
            ProtectedBackupIsEncrypted().ToCoroutine();

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public IEnumerator SaveBackup_Protected_IsListedAndRotatedLikeAnyOther() =>
            ProtectedBackupIsListed().ToCoroutine();

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public IEnumerator RestoreBackup_Protected_RestoresTheEncryptedTwin() =>
            RestoreProtected().ToCoroutine();

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public IEnumerator RestoreBackup_OverAProtectedLevel_BacksItUpAndSweepsIt() =>
            RestoreOverProtected().ToCoroutine();

        private async UniTask ProtectedBackupIsEncrypted()
        {
            var file = await _backup.SaveBackup(_levelId, new Level(), SerializationType.Blob, 25, Timestamp,
                Passphrase);

            Assert.AreEqual(LevelBackupService.GetBaseName(Timestamp) + ".blob.gpg", file.Name,
                "The encrypted backup did not keep its format's own extension.");
            Assert.IsTrue(file.Exists);

            // The point of the whole change: the level's content is NOT sitting in the clear. An
            // OpenPGP message opens with a packet tag, never with the blob's own magic.
            var bytes = await File.ReadAllBytesAsync(file.FullName);
            Assert.AreNotEqual((byte)'B', bytes[0], "The backup looks like a plain blob.");
            Assert.AreEqual(0x80, bytes[0] & 0x80, "Not an OpenPGP packet.");
        }

        private async UniTask ProtectedBackupIsListed()
        {
            await _backup.SaveBackup(_levelId, new Level(), SerializationType.Json, 25, Timestamp, Passphrase);
            var second = await _backup.SaveBackup(_levelId, new Level(), SerializationType.Json, 25, Timestamp,
                Passphrase);

            // The free-name probe has to see the encrypted twin, or the second write lands on the
            // first one's name and `SaveEnvelope`'s sweep takes a real backup with it.
            Assert.AreNotEqual(LevelBackupService.GetBaseName(Timestamp) + ".json.gpg", second.Name);

            var backups = LevelBackupService.GetBackups(_levelId);
            Assert.AreEqual(2, backups.Count, "An encrypted backup is not listed as one.");
        }

        private async UniTask RestoreProtected()
        {
            var backup = await _backup.SaveBackup(_levelId, new Level(), SerializationType.Json, 25, Timestamp,
                Passphrase);
            var bytes = await File.ReadAllBytesAsync(backup.FullName);

            await _backup.RestoreBackup(backup, _levelDirectory, _levelId, 25, Timestamp.AddMinutes(1));

            // NOT `level.gpg`: the inner extension is what says which format is behind the password,
            // and `PathUtils.FindProtectedDataFile` is what has to find it again.
            var restored = Path.Combine(_levelDirectory.FullName, FileNames.LevelFileBaseName + ".json.gpg");
            Assert.IsTrue(File.Exists(restored), "The restored level is not the encrypted twin.");
            CollectionAssert.AreEqual(bytes, await File.ReadAllBytesAsync(restored));

            var found = PathUtils.FindProtectedDataFile(_levelDirectory, FileNames.LevelFileBaseName);
            Assert.IsNotNull(found);
            Assert.AreEqual(SerializationType.Json, found.Value.Format);
        }

        private async UniTask RestoreOverProtected()
        {
            var backup = await _backup.SaveBackup(_levelId, new Level(), SerializationType.Json, 25, Timestamp);

            // The level on disk is protected, so it has no plain `level.json` at all - which is
            // exactly the state the restore used to walk straight past, overwriting the author's only
            // copy with nothing backed up.
            var live = Path.Combine(_levelDirectory.FullName, FileNames.LevelFileBaseName + ".json.gpg");
            await File.WriteAllTextAsync(live, "not really encrypted");

            await _backup.RestoreBackup(backup, _levelDirectory, _levelId, 25, Timestamp.AddMinutes(1));

            Assert.IsFalse(File.Exists(live), "The protected level file survived the restore.");
            Assert.IsTrue(File.Exists(Path.Combine(_levelDirectory.FullName,
                FileNames.LevelFileBaseName + ".json")), "The restored level file is missing.");

            var backups = LevelBackupService.GetBackups(_levelId);
            Assert.AreEqual(2, backups.Count, "The protected level file was not backed up.");
            Assert.AreEqual(".gpg", Path.GetExtension(backups[0].Name),
                "The copy of the replaced file lost its encrypted suffix.");
            Assert.AreEqual("not really encrypted", await File.ReadAllTextAsync(backups[0].FullName));
        }
    }
}