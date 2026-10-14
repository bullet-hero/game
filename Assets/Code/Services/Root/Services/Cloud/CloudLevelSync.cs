using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Profile;
using BH.SDK.Serialization;
using BH.SDK.Serialization.Serializers;
using BH.SDK.Services.Profile;
using BH.SDK.Versions;
using BH.Services.Root.Services.ProfileTransfer;
using BH.Services.Shared.Cloud;
using BH.Shared.Logging;

namespace BH.Services.Root.Services.Cloud
{
    // A level is ONE unit, decided by LevelId and never file by file: half a level is worse than an old one.
    // Change is a fingerprint on each side (local: name, size, write time; cloud: the listing), since a
    // level folder can carry megabytes of audio. Docs/Architecture/CLOUD_SAVES.md

    /// <summary> Reconciles <c>levels/</c> with the cloud through its manifest
    /// (<c>cloud.json</c>). </summary>
    internal sealed class CloudLevelSync
    {
        private const string StagingDirectory = "cloud-staging";
        private const string TemporarySuffix = ".tmp";

        private readonly string _root;
        private readonly string _levels;
        private readonly ICloudStore _store;
        private readonly SerializationService _serialization;
        private readonly Func<LevelId, bool> _isOpen;
        private readonly HashSet<string> _quotaLogged = new(StringComparer.OrdinalIgnoreCase);

        public CloudLevelSync(string root, ICloudStore store, SerializationService serialization,
            Func<LevelId, bool> isOpen)
        {
            _root = root;
            _levels = Path.Combine(root, FileNames.LevelDirectory);
            _store = store;
            _serialization = serialization;
            _isOpen = isOpen ?? (_ => false);
        }

        /// <summary> Plans every level and applies the plan; <paramref name="pushOnly"/> leaves every
        /// pull and every local delete for the next full reconcile. </summary>
        public void Sync(CloudSyncState state, CloudSyncReport report, bool pushOnly)
        {
            var manifest = ReadManifest(report);
            if (manifest == null) return;

            if (!pushOnly) ClearStaging();

            var cloudFiles = ListCloudFolders();
            var locals = ScanLocal();
            var entries = new Dictionary<string, CloudLevelEntry>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in manifest.Levels)
                if (entry.LevelId.IsEnabled())
                    entries[Key(entry.LevelId)] = entry;

            var ids = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
            ids.UnionWith(locals.Keys);
            ids.UnionWith(entries.Keys);
            ids.UnionWith(state.PendingTombstones);

            var pushed = new List<string>();
            var changed = false;

            foreach (var id in ids)
            {
                locals.TryGetValue(id, out var local);
                entries.TryGetValue(id, out var entry);

                var localPath = local == null ? null : Path.Combine(_levels, local.Folder);
                var localPrint = localPath == null ? null : LocalFingerprint(localPath);
                var cloudPrint = entry == null || entry.Deleted ? null : CloudFingerprint(cloudFiles, entry.Folder);
                var deletedHere = state.PendingTombstones.Contains(id, StringComparer.OrdinalIgnoreCase);

                var action = CloudSyncPlanner.PlanLevel(new CloudLevelInput(localPrint, cloudPrint,
                    state.Levels.TryGetValue(id, out var recorded) ? recorded : null,
                    local?.ModifiedUtc ?? default, entry?.ModifiedUtc ?? default, entry?.Deleted ?? false,
                    deletedHere));

                var levelId = new LevelId(Guid.Parse(id));
                if (action is CloudLevelAction.Pull or CloudLevelAction.DeleteLocal &&
                    (pushOnly || _isOpen(levelId)))
                {
                    report.Deferred.Add(id);
                    continue;
                }

                switch (action)
                {
                    case CloudLevelAction.Nothing:
                        Record(state, id, localPrint, cloudPrint);
                        break;
                    case CloudLevelAction.Push:
                        if (Push(levelId, local, localPath, entry, manifest, cloudFiles, report))
                        {
                            pushed.Add(id);
                            changed = true;
                        }

                        break;
                    case CloudLevelAction.Pull:
                        Pull(levelId, local, entry, cloudFiles, state, report);
                        break;
                    case CloudLevelAction.DeleteLocal:
                        DeleteLocal(levelId, localPath, state, report);
                        break;
                    case CloudLevelAction.Tombstone:
                        changed |= Tombstone(id, entry, cloudFiles, state, report);
                        break;
                }
            }

            if (changed && !WriteManifest(manifest, report)) return;

            // The cloud's own listing after the writes is what the next sync compares against.
            if (pushed.Count == 0) return;

            var after = ListCloudFolders();
            foreach (var id in pushed)
            {
                var folder = manifest.Levels.First(e => string.Equals(Key(e.LevelId), id,
                    StringComparison.OrdinalIgnoreCase)).Folder;
                Record(state, id, LocalFingerprint(Path.Combine(_levels, locals[id].Folder)),
                    CloudFingerprint(after, folder));
            }
        }

        #region Actions

        private bool Push(LevelId id, ProfileLevelEntry local, string localPath, CloudLevelEntry entry,
            CloudManifest manifest, Dictionary<string, List<CloudFileInfo>> cloudFiles, CloudSyncReport report)
        {
            var folder = entry != null && !entry.Deleted ? entry.Folder : FreeCloudFolder(local.Folder, id, manifest);
            var files = LocalFiles(localPath);

            var bytes = files.Sum(f => f.Length);
            var replaced = cloudFiles.TryGetValue(folder, out var old) ? old.Sum(f => f.Size) : 0;
            if (bytes - replaced > _store.QuotaRemainingBytes)
            {
                if (_quotaLogged.Add(Key(id)))
                    BHLogger.LogWarning($"Level folder {local.Folder} ({bytes} bytes) does not fit the cloud quota " +
                                        "and stays on this device only", null, nameof(CloudLevelSync));
                report.OverQuota.Add(local.Folder);
                return false;
            }

            var prefix = CloudPaths.LevelPrefix(folder);
            var tooLong = files.FirstOrDefault(f =>
                (prefix + RelativeName(localPath, f.FullName)).Length > CloudPaths.MaxNameLength);
            if (tooLong != null)
            {
                if (_quotaLogged.Add(Key(id)))
                    BHLogger.LogWarning($"Level folder {local.Folder} stays on this device only: the path of " +
                                        $"{tooLong.Name} is longer than the cloud keeps", null, nameof(CloudLevelSync));
                report.OverQuota.Add(local.Folder);
                return false;
            }

            var written = new HashSet<string>(CloudPaths.Comparer);
            foreach (var file in files)
            {
                var name = prefix + RelativeName(localPath, file.FullName);
                if (!_store.Write(name, File.ReadAllBytes(file.FullName)))
                {
                    Fail(report, local.Folder, "the cloud refused a file of it");
                    return false;
                }

                written.Add(name);
            }

            if (old != null)
                foreach (var stale in old.Where(f => !written.Contains(f.Name)))
                    _store.Delete(stale.Name);

            if (entry == null)
            {
                entry = new CloudLevelEntry();
                manifest.Levels.Add(entry);
            }

            entry.LevelId = id;
            entry.Folder = folder;
            entry.ModifiedUtc = local.ModifiedUtc;
            entry.Deleted = false;
            report.Pushed++;
            return true;
        }

        private void Pull(LevelId id, ProfileLevelEntry local, CloudLevelEntry entry,
            Dictionary<string, List<CloudFileInfo>> cloudFiles, CloudSyncState state, CloudSyncReport report)
        {
            if (!cloudFiles.TryGetValue(entry.Folder, out var files) || files.Count == 0) return;

            var prefix = CloudPaths.LevelPrefix(entry.Folder);
            var staging = Path.Combine(_root, StagingDirectory, Guid.NewGuid().ToString("N"));

            try
            {
                foreach (var file in files)
                {
                    var bytes = _store.Read(file.Name);
                    var relative = file.Name.Substring(prefix.Length);
                    if (bytes == null || CloudPaths.ToRelativePath(file.Name) == null)
                    {
                        Fail(report, entry.Folder, $"{relative} could not be read from the cloud");
                        return;
                    }

                    var path = Path.Combine(staging, relative.Replace(CloudPaths.Separator, Path.DirectorySeparatorChar));
                    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                    File.WriteAllBytes(path, bytes);
                }

                var target = Path.Combine(_levels, local?.Folder ?? FreeLocalFolder(entry.Folder, id));
                if (Directory.Exists(target))
                {
                    BackUp(id, target, report);
                    Directory.Delete(target, true);
                }

                Directory.CreateDirectory(_levels);
                Directory.Move(staging, target);
                SetLevelDocumentTime(target, entry.ModifiedUtc);

                Record(state, Key(id), LocalFingerprint(target), CloudFingerprint(cloudFiles, entry.Folder));
                report.Pulled++;
                report.LevelsChanged = true;
            }
            catch (Exception e)
            {
                Fail(report, entry.Folder, $"the pull failed ({e.Message})");
            }
            finally
            {
                if (Directory.Exists(staging)) TryDeleteDirectory(staging);
            }
        }

        private void DeleteLocal(LevelId id, string localPath, CloudSyncState state, CloudSyncReport report)
        {
            try
            {
                BackUp(id, localPath, report);
                Directory.Delete(localPath, true);
                state.Levels.Remove(Key(id));
                report.LevelsChanged = true;
                BHLogger.Log($"Level {Path.GetFileName(localPath)} was deleted on another device; its last state " +
                             "is kept in the editor's backups", null, nameof(CloudLevelSync));
            }
            catch (Exception e)
            {
                Fail(report, Path.GetFileName(localPath), $"the delete failed ({e.Message})");
            }
        }

        private bool Tombstone(string id, CloudLevelEntry entry, Dictionary<string, List<CloudFileInfo>> cloudFiles,
            CloudSyncState state, CloudSyncReport report)
        {
            var changed = false;
            if (entry is { Deleted: false })
            {
                if (cloudFiles.TryGetValue(entry.Folder, out var files))
                    foreach (var file in files)
                        _store.Delete(file.Name);

                entry.Deleted = true;
                entry.ModifiedUtc = DateTime.UtcNow;
                changed = true;
            }

            state.PendingTombstones.RemoveAll(p => string.Equals(p, id, StringComparison.OrdinalIgnoreCase));
            state.Levels.Remove(id);
            report.Pushed++;
            return changed;
        }

        // The loser of a level conflict is kept as an ordinary editor backup of its level document. A
        // protected level is not: its encryption is bound to the name it was written under.
        private void BackUp(LevelId id, string levelPath, CloudSyncReport report)
        {
            var document = PathUtils.FindDataFile(new DirectoryInfo(levelPath), FileNames.LevelFileBaseName);
            if (document == null)
            {
                BHLogger.LogWarning($"Level {Path.GetFileName(levelPath)} is replaced without a backup: " +
                                    "it has no readable level document", null, nameof(CloudLevelSync));
                return;
            }

            var directory = Path.Combine(_root, FileNames.BackupsDirectory, id.value.ToString());
            Directory.CreateDirectory(directory);

            var extension = document.Value.Format.ToFileExtension();
            var baseName = LevelBackupService.GetBaseName(DateTime.Now);
            var path = Path.Combine(directory, baseName + extension);
            for (var attempt = 2; File.Exists(path); attempt++)
                path = Path.Combine(directory, baseName + "_" + attempt.ToString(CultureInfo.InvariantCulture) +
                                               extension);

            FileLoaderService.WriteBytesAtomic(path, File.ReadAllBytes(document.Value.File.FullName));
            report.BackedUp.Add(path);
        }

        #endregion

        #region Manifest

        private CloudManifest ReadManifest(CloudSyncReport report)
        {
            var bytes = _store.Read(FileNames.CloudManifestFileName);
            if (bytes == null) return new CloudManifest();

            if (CloudSyncEngine.PeekGeneration(bytes) > ModelGenerations.Current)
            {
                report.Refused.Add(FileNames.CloudManifestFileName);
                return null;
            }

            try
            {
                return _serialization.DeserializeData<CloudManifest>(Encoding.UTF8.GetString(bytes)) ??
                       new CloudManifest();
            }
            catch (Exception e)
            {
                // Never treated as empty: an empty index would read every tombstone as a level to restore.
                Fail(report, FileNames.CloudManifestFileName, $"it is unreadable, levels are not synced ({e.Message})");
                return null;
            }
        }

        private bool WriteManifest(CloudManifest manifest, CloudSyncReport report)
        {
            var bytes = new UTF8Encoding(false).GetBytes(_serialization.SerializeData(manifest));
            if (_store.Write(FileNames.CloudManifestFileName, bytes)) return true;

            Fail(report, FileNames.CloudManifestFileName, "the cloud refused the write");
            return false;
        }

        #endregion

        #region Scanning

        private Dictionary<string, ProfileLevelEntry> ScanLocal()
        {
            var result = new Dictionary<string, ProfileLevelEntry>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in ProfileLocalIndex.Scan(_levels, _serialization))
            {
                // A damaged or newer metadata file has no id to sync by. A second folder with one id is
                // a copy and stays local.
                if (!entry.LevelId.IsEnabled()) continue;
                result.TryAdd(Key(entry.LevelId), entry);
            }

            return result;
        }

        private Dictionary<string, List<CloudFileInfo>> ListCloudFolders()
        {
            var result = new Dictionary<string, List<CloudFileInfo>>(StringComparer.OrdinalIgnoreCase);
            foreach (var file in _store.List())
            {
                var folder = CloudPaths.LevelFolderOf(file.Name);
                if (folder == null) continue;

                if (!result.TryGetValue(folder, out var files)) result[folder] = files = new List<CloudFileInfo>();
                files.Add(file);
            }

            return result;
        }

        // An atomic write's temporary is never part of a level; an empty file cannot be (Steam refuses it).
        private static List<FileInfo> LocalFiles(string levelPath) =>
            new DirectoryInfo(levelPath).EnumerateFiles("*", SearchOption.AllDirectories)
                .Where(f => f.Length > 0 && !f.Name.EndsWith(TemporarySuffix, StringComparison.OrdinalIgnoreCase))
                .OrderBy(f => f.FullName, StringComparer.Ordinal)
                .ToList();

        private static string LocalFingerprint(string levelPath)
        {
            if (!Directory.Exists(levelPath)) return null;

            var text = new StringBuilder();
            foreach (var file in LocalFiles(levelPath))
                text.Append(RelativeName(levelPath, file.FullName)).Append('|').Append(file.Length).Append('|')
                    .Append(file.LastWriteTimeUtc.Ticks).Append('\n');
            return CloudSyncState.Hash(Encoding.UTF8.GetBytes(text.ToString()));
        }

        private static string CloudFingerprint(Dictionary<string, List<CloudFileInfo>> cloudFiles, string folder)
        {
            if (!cloudFiles.TryGetValue(folder, out var files) || files.Count == 0) return null;

            var text = new StringBuilder();
            foreach (var file in files.OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase))
                text.Append(file.Name.ToLowerInvariant()).Append('|').Append(file.Size).Append('|')
                    .Append(file.ModifiedUtc.Ticks).Append('\n');
            return CloudSyncState.Hash(Encoding.UTF8.GetBytes(text.ToString()));
        }

        #endregion

        #region Helpers

        private static string Key(LevelId id) => id.value.ToString("N");

        private static void Record(CloudSyncState state, string id, string local, string cloud)
        {
            if (local == null && cloud == null) state.Levels.Remove(id);
            else state.Levels[id] = new CloudFileHashes { Local = local, Cloud = cloud };
        }

        private static string RelativeName(string root, string path) =>
            Path.GetRelativePath(root, path).Replace(Path.DirectorySeparatorChar, CloudPaths.Separator);

        // Each device names its own folder. The cloud keeps the first one it saw unless another level
        // already holds it.
        private static string FreeCloudFolder(string folder, LevelId id, CloudManifest manifest) =>
            manifest.Levels.Any(e => e.LevelId != id && string.Equals(e.Folder, folder,
                StringComparison.OrdinalIgnoreCase))
                ? ProfileMergePlanner.FolderOf(id)
                : folder;

        private string FreeLocalFolder(string folder, LevelId id)
        {
            if (!Directory.Exists(Path.Combine(_levels, folder))) return folder;

            var byId = ProfileMergePlanner.FolderOf(id);
            if (!Directory.Exists(Path.Combine(_levels, byId))) return byId;
            return byId + "-" + Guid.NewGuid().ToString("N").Substring(0, 8);
        }

        // The level document carries the time a later sync compares, exactly as a profile import restores it.
        private static void SetLevelDocumentTime(string levelPath, DateTime modifiedUtc)
        {
            if (modifiedUtc == default) return;

            var folder = new DirectoryInfo(levelPath);
            var file = PathUtils.FindDataFile(folder, FileNames.LevelFileBaseName)
                       ?? PathUtils.FindProtectedDataFile(folder, FileNames.LevelFileBaseName);
            if (file != null) File.SetLastWriteTimeUtc(file.Value.File.FullName, modifiedUtc);
        }

        private void ClearStaging()
        {
            var staging = Path.Combine(_root, StagingDirectory);
            if (Directory.Exists(staging)) TryDeleteDirectory(staging);
        }

        private static void TryDeleteDirectory(string path)
        {
            try
            {
                Directory.Delete(path, true);
            }
            catch (Exception e)
            {
                BHLogger.LogWarning($"Could not remove {path} ({e.Message})", null, nameof(CloudLevelSync));
            }
        }

        private static void Fail(CloudSyncReport report, string what, string reason)
        {
            report.Failed.Add(what);
            BHLogger.LogWarning($"Cloud sync skipped level {what}: {reason}", null, nameof(CloudLevelSync));
        }

        #endregion
    }
}
