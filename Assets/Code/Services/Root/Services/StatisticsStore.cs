using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using BH.Core.Models;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Statistics;
using BH.SDK.Models.Values;
using BH.SDK.Serialization.Serializers;
using BH.SDK.Versions;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using UniRx;

namespace BH.Services.Root.Services
{
    // THE FILES, AND NOTHING ABOUT WHEN TO WRITE THEM. This owns stats/statistics.json, the cache of
    // per-level files, and what is dirty; StatisticsService owns the cadence and the policy. Same
    // split LevelBackupService and AutosaveService already have - one type owns files, the other
    // owns when.
    //
    // WHY NOT FileLoaderService.DebounceSave, which is what settings.json uses. That method holds
    // ONE process-wide CancellationTokenSource and cancels it before writing - so a debounced save
    // of one document aborts a File.WriteAllTextAsync of a DIFFERENT one that is already running.
    // With statistics writing every thirty seconds, that would eventually truncate settings.json in
    // the middle of a write. Every write here goes through SaveAtomic with its own token instead,
    // which the shared source cannot reach.
    //
    // ONE FILE PER LEVEL, rather than one document holding every level. The menu needs a handful of
    // levels to draw a list and the game needs exactly one, so a single document would be read and
    // rewritten whole for every run of every level - and would put the entire history of the player
    // at risk on each of those writes. It also makes "how many levels have been played" answerable
    // by listing a folder.

    /// <summary> Reads and writes the statistics files. </summary>
    public class StatisticsStore
    {
        private readonly FileLoaderService _fileLoader;

        private readonly Dictionary<LevelId, LevelStatistics> _levels = new();
        private readonly HashSet<LevelId> _dirtyLevels = new();
        private readonly HashSet<LevelId> _newerLevels = new();
        private readonly List<LevelId> _flushBuffer = new();

        private bool _dirtyGlobal;
        private bool _loaded;
        private int _writeSuspensions;

        /// <summary> The device-wide statistics. Never null - a missing file is a fresh one. </summary>
        public GameStatistics Global { get; private set; } = new();

        /// <summary> Whether the global file has been read yet. Until it has, nothing is written:
        /// saving before loading would overwrite a real history with an empty one. </summary>
        public bool IsLoaded => _loaded;

        /// <summary> Whether the device-wide file on disk is from a newer build. It was not read, so
        /// <see cref="Global"/> is a fresh one - and writing it would destroy the newer file. </summary>
        public bool GlobalNewerOnDisk { get; private set; }

        /// <summary> How many per-level files are held in memory. </summary>
        public int CachedLevelCount => _levels.Count;

        public StatisticsStore(FileLoaderService fileLoader)
        {
            _fileLoader = fileLoader;
        }

        /// <summary> Reads the device-wide file, or starts a fresh one. </summary>
        public async UniTask LoadAsync(CancellationToken token = default)
        {
            if (_loaded) return;

            GameStatistics loaded;
            try
            {
                loaded = await _fileLoader.Load<GameStatistics>(BasePathType.PersistentData,
                    PathUtils.GetStatisticsFilePath(), token);
            }
            catch (NewerGenerationException e)
            {
                // Refused rather than degraded: the caller turns SuppressGameSaves on, which is what
                // keeps the fresh object below from being flushed over the newer file.
                BHLogger.LogWarning($"Statistics are from a newer build - starting fresh ({e.Message})",
                    null, nameof(StatisticsStore));
                GlobalNewerOnDisk = true;
                loaded = null;
            }

            // Pull rather than assignment: everything downstream is handed the group instances of
            // the object built at construction, and replacing the root would leave every one of
            // them writing into an object nothing saves.
            if (loaded != null) Global.Pull(loaded);

            _loaded = true;
        }

        /// <summary> One level, read from disk if it is not already in memory. </summary>
        public async UniTask<LevelStatistics> GetOrLoadAsync(LevelId levelId,
            CancellationToken token = default)
        {
            if (!levelId.IsEnabled()) return null;
            if (_levels.TryGetValue(levelId, out var cached)) return cached;

            // The probe is what makes a browser cheap: most levels in a folder have never been
            // played, and this answers for them without opening anything.
            if (!PathUtils.GetLevelStatisticsFile(levelId).Exists)
            {
                var empty = new LevelStatistics(levelId);
                _levels[levelId] = empty;
                return empty;
            }

            LevelStatistics loaded;
            try
            {
                loaded = await _fileLoader.Load<LevelStatistics>(BasePathType.PersistentData,
                    PathUtils.GetLevelStatisticsFilePath(levelId), token);
            }
            catch (NewerGenerationException e)
            {
                // NOT a reason to suppress anything: a newer per-level file is overwritten by the next
                // flush of that level, as intended, and the level screen warns about exactly that.
                BHLogger.LogWarning($"Statistics for {levelId.value} are from a newer build ({e.Message})",
                    null, nameof(StatisticsStore));
                _newerLevels.Add(levelId);
                loaded = null;
            }

            // A file that will not parse is not a reason to lose the run about to be played: a
            // fresh object takes its place and the next write replaces the damaged one.
            if (loaded == null && !_newerLevels.Contains(levelId))
            {
                BHLogger.LogWarning($"Statistics for {levelId.value} could not be read - starting fresh",
                    null, nameof(StatisticsStore));
                loaded = new LevelStatistics(levelId);
            }

            loaded ??= new LevelStatistics(levelId);

            // The id in the file is not trusted over the id it was found under: a copied file would
            // otherwise make the cache disagree with the folder it came from.
            loaded.LevelId = levelId;

            _levels[levelId] = loaded;
            return loaded;
        }

        /// <summary> One level, from memory only. What a list may call per row, per keystroke. </summary>
        public bool TryGet(LevelId levelId, out LevelStatistics stats)
            => _levels.TryGetValue(levelId, out stats);

        /// <summary> One level, created if it has never been seen. Returns whether it was created,
        /// which is what the distinct-levels counter is stepped by. </summary>
        public LevelStatistics GetOrCreate(LevelId levelId, out bool created)
        {
            created = false;
            if (!levelId.IsEnabled()) return null;

            if (_levels.TryGetValue(levelId, out var cached)) return cached;

            created = !PathUtils.GetLevelStatisticsFile(levelId).Exists;
            var stats = new LevelStatistics(levelId);
            _levels[levelId] = stats;
            return stats;
        }

        // THE IDS ARE COPIED BEFORE THE FIRST await, and that one line is the whole of a crash that
        // had no visible symptom. This enumerated the caller's list while suspended inside a file
        // read, and the level browser hands it the SAME List field on every scan-progress tick:
        // clear, refill, fire and forget. So tick N+1 cleared the list tick N was still walking and
        // MoveNext threw `Collection was modified` into a forgotten task - five levels scanned,
        // four UnobservedTaskExceptions, nothing on screen.
        //
        // `IReadOnlyList<T>` is not a promise of stability. It says the callee may not WRITE the
        // collection, which is a different thing entirely from nobody else writing it - and any
        // method that both takes one and awaits has to decide which it meant. Copying says "the ids
        // as they were when you asked", which is what a prefetch means anyway.
        //
        // INDEXING INSTEAD OF COPYING would also stop the exception, and is worse: a list cleared
        // mid-loop would simply end the loop early, so the crash would become levels silently
        // missing their progress badge. Loud beats quiet; a copy is neither.

        /// <summary> Reads several levels, skipping the ones already in memory. Used by a browser
        /// before it draws. </summary>
        public async UniTask PrefetchAsync(IReadOnlyList<LevelId> levelIds,
            CancellationToken token = default)
        {
            if (levelIds == null) return;

            var ids = new List<LevelId>(levelIds);
            foreach (var levelId in ids)
            {
                token.ThrowIfCancellationRequested();
                if (_levels.ContainsKey(levelId)) continue;
                await GetOrLoadAsync(levelId, token);
            }
        }

        /// <summary> Refreshes the name and version a level file remembers. Kept current on every
        /// run so a profile screen can still name a level whose folder has since been deleted. </summary>
        public void RememberIdentity(LevelStatistics stats, IString name, Version version)
        {
            if (stats == null) return;

            if (name != null) stats.LevelName = name.Copy();
            if (version != null) stats.LevelVersion = (Version)version.Clone();
        }

        public void MarkGlobalDirty() => _dirtyGlobal = true;

        public void MarkLevelDirty(LevelId levelId)
        {
            if (!levelId.IsEnabled()) return;
            _dirtyLevels.Add(levelId);
        }

        public bool HasPendingWrites => _dirtyGlobal || _dirtyLevels.Count > 0;

        /// <summary> Whether this level's file on disk is from a newer build and was not read. It is
        /// overwritten by the next flush of the level, unless game saves are suppressed. </summary>
        public bool IsNewerOnDisk(LevelId levelId) => _newerLevels.Contains(levelId);

        // THE WRITES ARE SKIPPED, NOT DROPPED, while game saves are suppressed - the dirty marks stay,
        // since a flush is not the moment that decides whether they are kept. Turning the mode off
        // is, and it throws them away (DiscardPendingAsync): what was played anonymously never
        // reaches the disk.
        //
        // A PROFILE IMPORT suspends them the same way, for the length of its swap: stats/ is being
        // replaced underneath this cache, and the thirty-second flush - or FlushBlocking on quit -
        // landing in the middle would write the old numbers into the new folder.
        private bool Suppressed => _fileLoader.GameSavesSuppressed || _writeSuspensions > 0;

        /// <summary> Skips every flush until the handle is disposed, keeping the dirty marks. Nests. </summary>
        public IDisposable SuspendWrites()
        {
            _writeSuspensions++;
            return Disposable.Create(() => _writeSuspensions--);
        }

        /// <summary> Throws away everything not yet written and reads the files back, so the session
        /// continues from what is on disk. What turning SuppressGameSaves off does. </summary>
        public async UniTask DiscardPendingAsync(CancellationToken token = default)
        {
            _dirtyGlobal = false;
            _dirtyLevels.Clear();
            _levels.Clear();
            _newerLevels.Clear();

            Global.Reset();
            GlobalNewerOnDisk = false;
            _loaded = false;
            await LoadAsync(token);
        }

        /// <summary> Writes a fresh device-wide file over whatever is on disk, a newer one included, and
        /// keeps the session on it. Per-level files are left alone. </summary>
        public async UniTask OverwriteGlobalAsync(CancellationToken token = default)
        {
            _dirtyGlobal = false;
            Global.Reset();

            await _fileLoader.SaveAtomic(BasePathType.PersistentData,
                PathUtils.GetStatisticsFilePath(), Global, token);

            GlobalNewerOnDisk = false;
            _loaded = true;
        }

        /// <summary> Writes whatever is dirty, and only that. </summary>
        public async UniTask FlushAsync(CancellationToken token = default)
        {
            if (!_loaded || Suppressed) return;

            if (_dirtyGlobal)
            {
                _dirtyGlobal = false;
                await _fileLoader.SaveAtomic(BasePathType.PersistentData,
                    PathUtils.GetStatisticsFilePath(), Global, token);
            }

            if (_dirtyLevels.Count == 0) return;

            // Copied out first: the write awaits, and a run finishing in the middle of it would
            // otherwise mutate the set being enumerated.
            _flushBuffer.Clear();
            _flushBuffer.AddRange(_dirtyLevels);
            _dirtyLevels.Clear();

            foreach (var levelId in _flushBuffer)
            {
                if (!_levels.TryGetValue(levelId, out var stats)) continue;
                await _fileLoader.SaveAtomic(BasePathType.PersistentData,
                    PathUtils.GetLevelStatisticsFilePath(levelId), stats, token);
            }
        }

        // THE LAST WRITE OF THE SESSION, and it has to be synchronous. Application.quitting is the
        // only moment left where the numbers are still complete and the process is still alive; an
        // awaited write started here never resumes, because nothing schedules another frame.

        /// <summary> Writes everything dirty, immediately, on the calling thread. </summary>
        public void FlushBlocking()
        {
            if (!_loaded || Suppressed) return;

            if (_dirtyGlobal)
            {
                _dirtyGlobal = false;
                _fileLoader.SaveBlocking(BasePathType.PersistentData,
                    PathUtils.GetStatisticsFilePath(), Global);
            }

            foreach (var levelId in _dirtyLevels)
            {
                if (!_levels.TryGetValue(levelId, out var stats)) continue;
                _fileLoader.SaveBlocking(BasePathType.PersistentData,
                    PathUtils.GetLevelStatisticsFilePath(levelId), stats);
            }

            _dirtyLevels.Clear();
        }

        // WHAT THE FOLDER HOLDS, which is the answer this file's own header promised and nothing
        // implemented: one file per level makes "which levels have ever been played" a directory
        // listing rather than a document to parse. It is what a cleanup needs, and it deliberately
        // reads NAMES only - a file whose stem is not a Guid belongs to something else and is left
        // exactly where it is, which is also what protects statistics.json from every caller here.

        /// <summary> Every level that has a statistics file on disk. Empty when the folder is absent,
        /// which is what a device that has played nothing looks like. </summary>
        public static IReadOnlyList<LevelId> ListStoredLevels()
        {
            var result = new List<LevelId>();
            var directory = PathUtils.GetStatisticsDirectoryInfo();
            if (!directory.Exists) return result;

            foreach (var file in directory.GetFiles("*" + SerializationType.Json.ToFileExtension()))
            {
                if (string.Equals(file.Name, FileNames.StatisticsFileName,
                        StringComparison.OrdinalIgnoreCase)) continue;

                if (Guid.TryParse(Path.GetFileNameWithoutExtension(file.Name), out var guid))
                    result.Add(new LevelId(guid));
            }

            return result;
        }

        // DROPPING THE CACHE IS NOT TIDINESS, it is the whole of the operation. The file is one of
        // two copies: _levels holds the other, TryGet answers a browser badge out of it, and
        // FlushAsync writes it straight back over the file that was just removed. Deleting only the
        // file leaves a level that still shows progress and grows its file again thirty seconds
        // later, which looks exactly like the delete having silently failed.

        /// <summary> Removes one level's statistics, from disk and from memory. False when there was
        /// no file - the level had never been played. </summary>
        public async UniTask<bool> DeleteLevelAsync(LevelId levelId)
        {
            _levels.Remove(levelId);
            _dirtyLevels.Remove(levelId);
            _newerLevels.Remove(levelId);

            var file = PathUtils.GetLevelStatisticsFile(levelId);
            if (!file.Exists) return false;

            return await UniTask.RunOnThreadPool(() => TryDeleteFile(file));
        }

        /// <summary> Removes several levels' statistics. Returns how many files actually went. </summary>
        public async UniTask<int> DeleteLevelsAsync(IReadOnlyList<LevelId> levelIds)
        {
            if (levelIds == null) return 0;

            var deleted = 0;
            for (var i = 0; i < levelIds.Count; i++)
            {
                if (await DeleteLevelAsync(levelIds[i])) deleted++;
            }

            return deleted;
        }

        // Global is RESET, never reassigned, and that is the same rule LoadAsync records: everything
        // downstream holds references to its group instances, so a new GameStatistics would leave the
        // Profile screen and every collector pointing at the old one for the rest of the session.

        /// <summary> Removes every statistics file, per level and device-wide, and empties the memory
        /// that mirrors them. Returns how many files went. </summary>
        public async UniTask<int> ClearAllAsync()
        {
            _levels.Clear();
            _dirtyLevels.Clear();
            _newerLevels.Clear();
            _dirtyGlobal = false;
            Global.Reset();
            GlobalNewerOnDisk = false;

            var directory = PathUtils.GetStatisticsDirectoryInfo();
            if (!directory.Exists) return 0;

            return await UniTask.RunOnThreadPool(() =>
            {
                var deleted = 0;
                foreach (var file in directory.GetFiles())
                {
                    if (TryDeleteFile(file)) deleted++;
                }

                return deleted;
            });
        }

        // Best-effort with a log, exactly like LevelBackupService's own pruning: a file held open by
        // something else must not take a whole cleanup down with it, and the count reported to the
        // author is then honest about what actually went.
        private static bool TryDeleteFile(FileInfo file)
        {
            try
            {
                file.Delete();
                return true;
            }
            catch (Exception exception)
            {
                BHLogger.LogError<StatisticsStore>(
                    $"Could not delete the statistics file {file.Name}: {exception.Message}");
                return false;
            }
        }
    }
}