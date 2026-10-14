using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BH.Core.Services;
using BH.SDK.Models;
using BH.SDK.Models.Achievements;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Profile;
using BH.SDK.Models.SettingGroups;
using BH.SDK.Models.Statistics;
using BH.SDK.Serialization;
using BH.SDK.Services.Profile;
using BH.SDK.Versions;
using BH.Services.Shared.Cloud;
using BH.Shared.Logging;
using Newtonsoft.Json;

namespace BH.Services.Root.Services.Cloud
{
    /// <summary> What one sync did, for the live half to apply. </summary>
    public sealed class CloudSyncReport
    {
        /// <summary> Settings that came from the cloud, this machine's Graphics and Controls already
        /// kept, or null when local settings did not change. </summary>
        public UserSettings PulledSettings;

        /// <summary> Whether any local statistics file changed. </summary>
        public bool StatisticsChanged;

        /// <summary> Whether a level folder was added, replaced or deleted here. </summary>
        public bool LevelsChanged;

        /// <summary> Whether a library file under <c>resources/</c> changed here. </summary>
        public bool LibraryChanged;

        /// <summary> Whether a skin file under <c>skins/</c> changed here. </summary>
        public bool SkinsChanged;

        public int Pushed;
        public int Pulled;
        public int Merged;
        public int Deleted;

        /// <summary> Names whose cloud copy is from a newer build, left alone on both sides. </summary>
        public readonly List<string> Refused = new();

        /// <summary> Names the mirror left for the next reconcile: the cloud changed under them. </summary>
        public readonly List<string> Deferred = new();

        /// <summary> Names a write failed for, on either side. </summary>
        public readonly List<string> Failed = new();

        /// <summary> Level folders too large for the cloud's remaining quota, kept on this device. </summary>
        public readonly List<string> OverQuota = new();

        /// <summary> Backups written of local levels a pull or a tombstone replaced. </summary>
        public readonly List<string> BackedUp = new();
    }

    // Everything decidable against a folder and an ICloudStore, so it runs in a test over a temp directory
    // and an in-memory store. Main thread only: the Steam calls are thread-bound. Where the live state
    // (GameData, the statistics store) is updated is CloudSyncService. Docs/Architecture/CLOUD_SAVES.md

    /// <summary> Reconciles the persistent-data folder with a cloud store, file by file,
    /// three-way. </summary>
    public sealed class CloudSyncEngine
    {
        private readonly string _root;
        private readonly ICloudStore _store;
        private readonly CloudLevelSync _levels;

        // Its own instance: the shared SerializationService is not safe across concurrent callers.
        private readonly SerializationService _serialization = new();

        /// <param name="isOpen"> Whether a level is open now: it is never replaced under the editor. </param>
        public CloudSyncEngine(string root, ICloudStore store, Func<LevelId, bool> isOpen = null)
        {
            _root = root;
            _store = store;
            _levels = new CloudLevelSync(root, store, _serialization, isOpen);
        }

        /// <summary> Lists both sides, plans every synced name and applies the plan. </summary>
        /// <param name="live"> This machine's settings, whose Graphics and Controls a pull keeps. </param>
        public CloudSyncReport Reconcile(CloudSyncState state, UserSettings live)
        {
            var report = new CloudSyncReport();
            var cloud = ListCloud();

            var names = new SortedSet<string>(cloud.Keys, CloudPaths.Comparer);
            foreach (var name in ListLocal()) names.Add(name);

            var merges = new List<(string Name, Side Local, Side Cloud)>();
            foreach (var name in names)
            {
                var local = ReadLocal(name);
                var remote = ReadCloud(name, cloud);
                var action = Plan(name, local, remote, state);

                if (action == CloudSyncAction.Merge) merges.Add((name, local, remote));
                else Apply(name, action, local, remote, state, live, report);
            }

            // Levels first: the device-wide file recounts its derived totals from them.
            foreach (var merge in merges.Where(m => CloudPaths.IsAchievements(m.Name)))
                MergeAchievements(merge.Name, merge.Local, merge.Cloud, state, report);
            foreach (var merge in merges.Where(m => !CloudPaths.IsGlobalStatistics(m.Name) &&
                                                    !CloudPaths.IsAchievements(m.Name)))
                MergeLevel(merge.Name, merge.Local, merge.Cloud, state, report);
            foreach (var merge in merges.Where(m => CloudPaths.IsGlobalStatistics(m.Name)))
                MergeGlobal(merge.Name, merge.Local, merge.Cloud, state, report);

            _levels.Sync(state, report, false);

            if (report.Failed.Count == 0) state.LastSyncUtc = DateTime.UtcNow;
            return report;
        }

        /// <summary> Pushes everything changed here since the last sync, every file and every level, and
        /// pulls nothing: the last write of a session. </summary>
        public CloudSyncReport PushAll(CloudSyncState state)
        {
            // The recorded names too: a file deleted here is in no listing of this folder.
            var names = new SortedSet<string>(ListLocal(), CloudPaths.Comparer);
            foreach (var name in state.Files.Keys)
                if (IsPerFile(name))
                    names.Add(name);

            var report = Push(names, state);
            _levels.Sync(state, report, true);

            if (report.Failed.Count == 0) state.LastSyncUtc = DateTime.UtcNow;
            return report;
        }

        /// <summary> Pushes the names written locally since the last sync. A name the cloud changed in
        /// the meantime is not overwritten; it waits for the next <see cref="Reconcile"/>. </summary>
        public CloudSyncReport Push(IEnumerable<string> names, CloudSyncState state)
        {
            var report = new CloudSyncReport();
            var cloud = ListCloud();

            foreach (var name in names)
            {
                var local = ReadLocal(name);
                var remote = ReadCloud(name, cloud);
                var action = Plan(name, local, remote, state);

                switch (action)
                {
                    case CloudSyncAction.Push:
                    case CloudSyncAction.Nothing:
                    case CloudSyncAction.DeleteCloud:
                        Apply(name, action, local, remote, state, null, report);
                        break;
                    case CloudSyncAction.Refuse:
                        report.Refused.Add(name);
                        break;
                    default:
                        report.Deferred.Add(name);
                        break;
                }
            }

            if (report.Failed.Count == 0 && report.Pushed + report.Deleted > 0) state.LastSyncUtc = DateTime.UtcNow;
            return report;
        }

        private CloudSyncAction Plan(string name, in Side local, in Side cloud, CloudSyncState state)
        {
            // Library and skin files resolve like settings: the newer side wins whole.
            var kind = CloudPaths.CategoryOf(name) == ProfileCategory.Statistics
                ? CloudFileKind.Statistics
                : CloudFileKind.Settings;

            var action = CloudSyncPlanner.Plan(new CloudSyncInput(kind, local.Hash, cloud.Hash, state.Get(name),
                local.ModifiedUtc, cloud.ModifiedUtc, cloud.IsNewer));

            // An empty file is a damaged one, never a delete: the cloud's copy repairs it.
            return action == CloudSyncAction.DeleteCloud && File.Exists(LocalPath(name))
                ? CloudSyncAction.Pull
                : action;
        }

        private void Apply(string name, CloudSyncAction action, in Side local, in Side cloud, CloudSyncState state,
            UserSettings live, CloudSyncReport report)
        {
            switch (action)
            {
                case CloudSyncAction.Nothing:
                    state.Set(name, local.Hash, cloud.Hash);
                    break;
                case CloudSyncAction.Push:
                    if (!_store.Write(name, local.Bytes))
                    {
                        Fail(report, name, "the cloud refused the write");
                        break;
                    }

                    state.Set(name, local.Hash, local.Hash);
                    report.Pushed++;
                    break;
                case CloudSyncAction.Pull:
                    Pull(name, cloud, state, live, report);
                    break;
                case CloudSyncAction.Refuse:
                    report.Refused.Add(name);
                    break;
                case CloudSyncAction.DeleteCloud:
                    if (!_store.Delete(name))
                    {
                        Fail(report, name, "the cloud refused the delete");
                        break;
                    }

                    state.Set(name, null, null);
                    report.Deleted++;
                    break;
                case CloudSyncAction.DeleteLocal:
                    if (!TryDeleteLocal(name, report)) break;

                    state.Set(name, null, null);
                    report.Deleted++;
                    report.StatisticsChanged = true;
                    if (CloudPaths.CategoryOf(name) == ProfileCategory.Skins) report.SkinsChanged = true;
                    break;
            }
        }

        private bool TryDeleteLocal(string name, CloudSyncReport report)
        {
            try
            {
                File.Delete(Path.Combine(_root, CloudPaths.ToRelativePath(name)));
                return true;
            }
            catch (Exception e)
            {
                Fail(report, name, $"the local delete failed ({e.Message})");
                return false;
            }
        }

        private void Pull(string name, in Side cloud, CloudSyncState state, UserSettings live,
            CloudSyncReport report)
        {
            var bytes = cloud.Bytes;
            UserSettings pulled = null;

            if (CloudPaths.CategoryOf(name) == ProfileCategory.Settings)
            {
                // Graphics and Controls describe THIS machine's screen and devices, never another's.
                pulled = Deserialize<UserSettings>(bytes);
                if (live != null)
                {
                    pulled.Graphics = live.Graphics.Copy();
                    pulled.Controls = live.Controls.Copy();
                }

                bytes = Utf8.GetBytes(_serialization.SerializeData(pulled));
            }

            if (!TryWriteLocal(name, bytes, report)) return;

            state.Set(name, HashOf(name, bytes), cloud.Hash);
            report.Pulled++;
            if (pulled != null) report.PulledSettings = pulled;
            else if (CloudPaths.CategoryOf(name) == ProfileCategory.Library) report.LibraryChanged = true;
            else if (CloudPaths.CategoryOf(name) == ProfileCategory.Skins) report.SkinsChanged = true;
            else report.StatisticsChanged = true;
        }

        private void MergeLevel(string name, in Side local, in Side cloud, CloudSyncState state,
            CloudSyncReport report)
        {
            var merged = TryDeserialize<LevelStatistics>(local.Bytes);
            if (merged == null)
            {
                // A local file this build cannot read is kept as it is, never overwritten.
                Fail(report, name, "the local copy is unreadable");
                return;
            }

            StatisticsMerge.Merge(merged, Deserialize<LevelStatistics>(cloud.Bytes));
            WriteMerged(name, _serialization.SerializeData(merged), state, report);
        }

        // Not a statistics file: a union of ids, the earlier date winning, never counter by counter.
        private void MergeAchievements(string name, in Side local, in Side cloud, CloudSyncState state,
            CloudSyncReport report)
        {
            var merged = TryDeserialize<AchievementsRecord>(local.Bytes);
            if (merged == null)
            {
                Fail(report, name, "the local copy is unreadable");
                return;
            }

            StatisticsMerge.Merge(merged, Deserialize<AchievementsRecord>(cloud.Bytes));
            WriteMerged(name, _serialization.SerializeData(merged), state, report);
        }

        private void MergeGlobal(string name, in Side local, in Side cloud, CloudSyncState state,
            CloudSyncReport report)
        {
            var merged = TryDeserialize<GameStatistics>(local.Bytes);
            if (merged == null)
            {
                Fail(report, name, "the local copy is unreadable");
                return;
            }

            StatisticsMerge.Merge(merged, Deserialize<GameStatistics>(cloud.Bytes), ReadLocalLevels());
            WriteMerged(name, _serialization.SerializeData(merged), state, report);
        }

        private void WriteMerged(string name, string text, CloudSyncState state, CloudSyncReport report)
        {
            var bytes = Utf8.GetBytes(text);
            if (!TryWriteLocal(name, bytes, report)) return;

            report.StatisticsChanged = true;
            if (!_store.Write(name, bytes))
            {
                // Local holds the merge; the cloud still differs from its record, so the next sync merges.
                state.Set(name, CloudSyncState.Hash(bytes), state.Get(name)?.Cloud);
                Fail(report, name, "the cloud refused the write");
                return;
            }

            var hash = CloudSyncState.Hash(bytes);
            state.Set(name, hash, hash);
            report.Merged++;
        }

        private List<LevelStatistics> ReadLocalLevels()
        {
            var levels = new List<LevelStatistics>();
            var directory = Path.Combine(_root, FileNames.StatisticsDirectory);
            if (!Directory.Exists(directory)) return levels;

            foreach (var file in Directory.GetFiles(directory))
            {
                var name = CloudPaths.ToCloudName(FileNames.StatisticsDirectory + CloudPaths.Separator +
                                                  Path.GetFileName(file));
                if (name == null || CloudPaths.IsGlobalStatistics(name) || CloudPaths.IsAchievements(name)) continue;

                var level = TryDeserialize<LevelStatistics>(File.ReadAllBytes(file));
                if (level != null) levels.Add(level);
            }

            return levels;
        }

        #region Reading the two sides

        private static readonly System.Text.Encoding Utf8 = new System.Text.UTF8Encoding(false);

        private readonly struct Side
        {
            public readonly byte[] Bytes;
            public readonly string Hash;
            public readonly DateTime ModifiedUtc;
            public readonly bool IsNewer;

            public Side(byte[] bytes, string hash, DateTime modifiedUtc, bool isNewer)
            {
                Bytes = bytes;
                Hash = hash;
                ModifiedUtc = modifiedUtc;
                IsNewer = isNewer;
            }
        }

        private Dictionary<string, CloudFileInfo> ListCloud()
        {
            var files = new Dictionary<string, CloudFileInfo>(CloudPaths.Comparer);
            foreach (var file in _store.List())
                if (IsPerFile(file.Name))
                    files[file.Name] = file;
            return files;
        }

        private IEnumerable<string> ListLocal()
        {
            foreach (var category in ProfileLayout.PackOrder)
            {
                if ((CloudPaths.SyncedCategories & category) == 0) continue;

                var root = ProfileLayout.RootOf(category);
                var path = Path.Combine(_root, root);

                if (ProfileLayout.IsFile(category))
                {
                    if (File.Exists(path)) yield return CloudPaths.ToCloudName(root);
                    continue;
                }

                if (!Directory.Exists(path)) continue;

                // Steam refuses a zero-byte write, so an empty file never leaves the machine.
                foreach (var file in new DirectoryInfo(path).EnumerateFiles("*", SearchOption.AllDirectories))
                {
                    var name = CloudPaths.ToCloudName(Path.GetRelativePath(_root, file.FullName));
                    if (name != null && file.Length > 0 && IsPerFile(name)) yield return name;
                }
            }
        }

        // Levels go through CloudLevelSync, a whole folder at a time.
        private static bool IsPerFile(string name) =>
            CloudPaths.ToRelativePath(name) != null && CloudPaths.CategoryOf(name) != ProfileCategory.Levels;

        private string LocalPath(string name) => Path.Combine(_root, CloudPaths.ToRelativePath(name));

        private Side ReadLocal(string name)
        {
            var path = LocalPath(name);
            if (!File.Exists(path)) return default;

            try
            {
                var bytes = File.ReadAllBytes(path);
                if (bytes.Length == 0) return default;

                return new Side(bytes, HashOf(name, bytes), File.GetLastWriteTimeUtc(path), false);
            }
            catch (Exception e)
            {
                BHLogger.LogWarning($"{name}: the local copy cannot be read ({e.Message})", null,
                    nameof(CloudSyncEngine));
                return default;
            }
        }

        private Side ReadCloud(string name, Dictionary<string, CloudFileInfo> listed)
        {
            if (!listed.TryGetValue(name, out var info)) return default;

            var bytes = _store.Read(info.Name);
            if (bytes == null) return default;

            if (PeekGeneration(bytes) > ModelGenerations.Current)
                return new Side(bytes, CloudSyncState.Hash(bytes), info.ModifiedUtc, true);

            // A cloud copy this build cannot parse is treated as absent, so the local one replaces it.
            if (!IsReadable(name, bytes))
            {
                BHLogger.LogWarning($"{name}: the cloud copy is unreadable and will be replaced", null,
                    nameof(CloudSyncEngine));
                return default;
            }

            return new Side(bytes, HashOf(name, bytes), info.ModifiedUtc, false);
        }

        // Settings are compared WITHOUT Graphics and Controls: a change to this machine's screen or
        // devices is not a change the cloud carries, so it can never outrank another machine's language.
        private string HashOf(string name, byte[] bytes)
        {
            if (CloudPaths.CategoryOf(name) != ProfileCategory.Settings) return CloudSyncState.Hash(bytes);

            var settings = TryDeserialize<UserSettings>(bytes);
            if (settings == null) return CloudSyncState.Hash(bytes);

            settings.Graphics = new GraphicsSettings();
            settings.Controls = new ControlsSettings();
            return CloudSyncState.Hash(Utf8.GetBytes(_serialization.SerializeData(settings)));
        }

        private bool IsReadable(string name, byte[] bytes)
        {
            if (CloudPaths.CategoryOf(name) == ProfileCategory.Settings)
                return TryDeserialize<UserSettings>(bytes) != null;
            if (CloudPaths.IsGlobalStatistics(name)) return TryDeserialize<GameStatistics>(bytes) != null;
            if (CloudPaths.IsAchievements(name)) return TryDeserialize<AchievementsRecord>(bytes) != null;
            if (CloudPaths.CategoryOf(name) == ProfileCategory.Statistics)
                return TryDeserialize<LevelStatistics>(bytes) != null;
            return true;
        }

        /// <summary> The envelope's <c>g</c>, read without materializing the document;
        /// <see cref="ModelGenerations.Invalid"/> when there is none. </summary>
        public static int PeekGeneration(byte[] bytes)
        {
            try
            {
                using var reader = new JsonTextReader(new StreamReader(new MemoryStream(bytes), Utf8));
                if (!reader.Read() || reader.TokenType != JsonToken.StartObject) return ModelGenerations.Invalid;

                while (reader.Read() && reader.TokenType == JsonToken.PropertyName)
                {
                    var isGeneration = (string)reader.Value == Names.Generation;
                    if (!reader.Read()) break;
                    if (isGeneration)
                        return reader.TokenType == JsonToken.Integer
                            ? Convert.ToInt32(reader.Value)
                            : ModelGenerations.Invalid;
                    reader.Skip();
                }
            }
            catch (JsonException)
            {
            }

            return ModelGenerations.Invalid;
        }

        private T Deserialize<T>(byte[] bytes) => _serialization.DeserializeData<T>(Utf8.GetString(bytes));

        private T TryDeserialize<T>(byte[] bytes) where T : class
        {
            if (bytes == null) return null;

            try
            {
                return Deserialize<T>(bytes);
            }
            catch (Exception)
            {
                return null;
            }
        }

        #endregion

        private bool TryWriteLocal(string name, byte[] bytes, CloudSyncReport report)
        {
            try
            {
                FileLoaderService.WriteTextAtomic(Path.Combine(_root, CloudPaths.ToRelativePath(name)),
                    Utf8.GetString(bytes));
                return true;
            }
            catch (Exception e)
            {
                Fail(report, name, $"the local write failed ({e.Message})");
                return false;
            }
        }

        private static void Fail(CloudSyncReport report, string name, string reason)
        {
            report.Failed.Add(name);
            BHLogger.LogWarning($"Cloud sync skipped {name}: {reason}", null, nameof(CloudSyncEngine));
        }
    }
}
