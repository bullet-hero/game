using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using BH.Core.Models;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models.Achievements;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Statistics;
using BH.SDK.Serialization;
using BH.SDK.Versions;
using BH.Services.Shared;
using BH.Services.Shared.Achievements;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using UniRx;
using UnityEngine;
using VContainer.Unity;

namespace BH.Services.Root.Services
{
    // Derived, never stored: stats/achievements.json only remembers WHEN. Evaluated at start (the retroactive
    // pass), after every run and every statistics flush. On a platform mirror the platform's record wins.
    // Why, and the fairness rule: Docs/Architecture/ACHIEVEMENTS.md

    /// <summary> Unlocks achievements from the player's statistics, keeps their dates and mirrors them
    /// into the build's platform. </summary>
    public sealed class AchievementsService : IInitializable, IDisposable
    {
        private readonly FileLoaderService _fileLoader;
        private readonly StatisticsService _statistics;
        private readonly StatisticsStore _store;
        private readonly GameSavesService _saves;

        private readonly Subject<AchievementDefinition> _unlocked = new();
        private readonly Subject<Unit> _changed = new();
        private readonly CompositeDisposable _disposables = new();
        private readonly CancellationTokenSource _lifetime = new();

        private readonly IReadOnlyList<AchievementDefinition> _catalog = AchievementCatalogFilter.ForThisBuild();
        private readonly HashSet<string> _absentLogged = new(StringComparer.Ordinal);

        private AchievementsRecord _record = new();
        private AchievementFacts _facts;
        private IAchievementPlatform _platform;

        private bool _started;
        private bool _loaded;
        private bool _newerOnDisk;
        private bool _dirty;
        private bool _saving;
        private bool _saveAgain;
        private bool _reloading;
        private bool _reloadAgain;

        public AchievementsService(FileLoaderService fileLoader, StatisticsService statistics, StatisticsStore store,
            GameSavesService saves)
        {
            _fileLoader = fileLoader;
            _statistics = statistics;
            _store = store;
            _saves = saves;
        }

        /// <summary> Fires once per achievement as it unlocks, on the main thread. </summary>
        public IObservable<AchievementDefinition> Unlocked => _unlocked;

        /// <summary> Fires whenever an unlock or a progress may have changed. </summary>
        public IObservable<Unit> Changed => _changed;

        /// <summary> This build's catalog. </summary>
        public IReadOnlyList<AchievementDefinition> Catalog => _catalog;

        /// <summary> Whether the record and the facts are read. Until then nothing is unlocked. </summary>
        public bool IsReady => _loaded;

        /// <summary> Whether a platform mirror is active, and so shows its own unlock banner. </summary>
        public bool MirrorActive => _platform is { IsAvailable: true };

        public bool IsUnlocked(string id) => _record.IsUnlocked(id);

        /// <summary> When <paramref name="id"/> unlocked, UTC; null while it is locked. </summary>
        public DateTime? UnlockedUtc(string id) => _record.Find(id)?.UnlockedUtc;

        public AchievementProgress Progress(AchievementDefinition definition) =>
            _facts == null ? new AchievementProgress(0, definition.Threshold)
                : AchievementEvaluator.Progress(definition, _facts);

        public void Initialize()
        {
            _statistics.RunSubmitted.Subscribe(OnRunSubmitted).AddTo(_disposables);
            _statistics.Flushed.Subscribe(OnFlushed).AddTo(_disposables);
            _statistics.Reloaded.Subscribe(_ => ReloadAsync().Forget()).AddTo(_disposables);

            Application.quitting += OnQuitting;
        }

        public void Dispose()
        {
            Application.quitting -= OnQuitting;

            _lifetime.Cancel();
            _lifetime.Dispose();
            _disposables.Dispose();
            _unlocked.Dispose();
            _changed.Dispose();
        }

        // After the statistics, Steam and the cloud reconcile: the facts are what the cloud left, and the
        // platform is known before the first evaluation, so a mirrored unlock never also shows our toast.

        /// <summary> Reads everything, reconciles with the platform and runs the retroactive pass. Once. </summary>
        public async UniTask StartAsync()
        {
            if (_started) return;
            _started = true;

            try
            {
                await LoadAsync(true);
                var remote = await ConnectPlatformAsync();

                Evaluate(push: false);
                if (remote != null) PushMissing(remote);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception e)
            {
                BHLogger.LogError($"Achievements did not start ({e})", null, nameof(AchievementsService));
            }
        }

        #region Reading

        private async UniTask LoadAsync(bool measure)
        {
            var token = _lifetime.Token;
            _record = await ReadRecordAsync(token);

            var watch = Stopwatch.StartNew();
            _facts = new AchievementFacts(_statistics.Global);

            var ids = StatisticsStore.ListStoredLevels();
            var paths = new string[ids.Count];
            for (var i = 0; i < ids.Count; i++) paths[i] = PathUtils.GetLevelStatisticsFile(ids[i]).FullName;

            var levels = await UniTask.RunOnThreadPool(() => ScanLevels(ids, paths), cancellationToken: token);
            foreach (var level in levels) _facts.Set(level);

            // What the store holds in memory is at least as new as the file it came from.
            foreach (var id in ids)
                if (_store.TryGet(id, out var stats))
                    _facts.Set(LevelFacts.From(stats));

            _loaded = true;

            if (measure)
                BHLogger.Log($"Achievements: {levels.Count} level files scanned in {watch.ElapsedMilliseconds} ms",
                    null, nameof(AchievementsService));
        }

        // Off the main thread, with its own SerializationService: the shared one is not safe across callers.
        private static List<LevelFacts> ScanLevels(IReadOnlyList<LevelId> ids, string[] paths)
        {
            var serialization = new SerializationService();
            var result = new List<LevelFacts>(ids.Count);

            for (var i = 0; i < ids.Count; i++)
            {
                try
                {
                    var stats = serialization.DeserializeData<LevelStatistics>(File.ReadAllText(paths[i]));
                    if (stats == null) continue;

                    stats.LevelId = ids[i];
                    result.Add(LevelFacts.From(stats));
                }
                catch (Exception)
                {
                    // Unreadable or from a newer build: it counts for nothing until the store rewrites it.
                }
            }

            return result;
        }

        private async UniTask<AchievementsRecord> ReadRecordAsync(CancellationToken token)
        {
            _newerOnDisk = false;
            var path = PathUtils.GetAchievementsFilePath();
            if (!File.Exists(PathUtils.GetPath(BasePathType.PersistentData, path))) return new AchievementsRecord();

            try
            {
                return await _fileLoader.Load<AchievementsRecord>(BasePathType.PersistentData, path, token) ??
                       new AchievementsRecord();
            }
            catch (NewerGenerationException e)
            {
                // Refused, never overwritten: this session derives into memory and writes nothing.
                BHLogger.LogWarning($"Achievements are from a newer build ({e.Message})", null,
                    nameof(AchievementsService));
                _newerOnDisk = true;
                return new AchievementsRecord();
            }
        }

        private async UniTaskVoid ReloadAsync()
        {
            if (!_loaded) return;
            if (_reloading)
            {
                _reloadAgain = true;
                return;
            }

            _reloading = true;
            try
            {
                do
                {
                    _reloadAgain = false;
                    await LoadAsync(false);
                } while (_reloadAgain);

                _reloading = false;
                Evaluate(push: true);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception e)
            {
                BHLogger.LogError($"Achievements did not reload ({e})", null, nameof(AchievementsService));
            }
            finally
            {
                _reloading = false;
            }
        }

        private void OnRunSubmitted(LevelId levelId)
        {
            if (!_loaded) return;

            if (_store.TryGet(levelId, out var stats)) _facts.Set(LevelFacts.From(stats));
            Evaluate(push: true);
        }

        // Every flush, the global-only ones included: time and dash counters reach the facts there.
        private void OnFlushed(IReadOnlyList<LevelId> levelIds)
        {
            if (!_loaded) return;

            foreach (var levelId in levelIds)
                if (_store.TryGet(levelId, out var stats))
                    _facts.Set(LevelFacts.From(stats));

            Evaluate(push: true);
        }

        #endregion

        #region Unlocking

        private void Evaluate(bool push)
        {
            if (!_loaded || _reloading) return;

            var unlocked = AchievementEvaluator.Evaluate(_catalog, _facts, _record, DateTime.UtcNow);
            if (unlocked.Count > 0) _dirty = true;
            if (_dirty) SaveAsync().Forget();

            foreach (var id in unlocked)
            {
                var definition = AchievementCatalog.Find(id);
                if (push && MirrorActive) _platform.Unlock(definition);
                _unlocked.OnNext(definition);
            }

            _changed.OnNext(Unit.Default);
        }

        private async UniTask<IReadOnlyList<RemoteAchievement>> ConnectPlatformAsync()
        {
            var platform = AchievementPlatformProvider.Platform;
            if (platform == null || !platform.IsAvailable) return null;

            IReadOnlyList<RemoteAchievement> remote;
            try
            {
                remote = await platform.LoadAsync(_catalog, _lifetime.Token);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception e)
            {
                // Unreachable this session: the build behaves as one without a mirror until the next launch.
                BHLogger.LogWarning($"Platform achievements did not load ({e.Message})", null,
                    nameof(AchievementsService));
                return null;
            }

            var result = AchievementReconcile.Reconcile(_catalog, _record, remote);
            if (result.Dropped.Count + result.Taken.Count > 0) _dirty = true;

            var absent = new List<string>();
            foreach (var id in result.Absent)
                if (_absentLogged.Add(id))
                    absent.Add(id);
            if (absent.Count > 0)
                BHLogger.LogWarning($"{absent.Count} achievement(s) not created on the platform stay local: " +
                                    string.Join(", ", absent), null, nameof(AchievementsService));

            _platform = platform;
            return remote;
        }

        private void PushMissing(IReadOnlyList<RemoteAchievement> remote)
        {
            if (!MirrorActive) return;

            foreach (var id in AchievementReconcile.ToPush(_catalog, _record, remote))
                _platform.Unlock(AchievementCatalog.Find(id));
        }

        #endregion

        #region Writing

        private bool MayWrite => !_saves.Suppressed && !_newerOnDisk;

        // One writer at a time; a change during a write is written right after it.
        private async UniTaskVoid SaveAsync()
        {
            if (_saving)
            {
                _saveAgain = true;
                return;
            }

            _saving = true;
            try
            {
                do
                {
                    _saveAgain = false;
                    if (!MayWrite) break;

                    _dirty = false;
                    await _fileLoader.SaveAtomic(BasePathType.PersistentData, PathUtils.GetAchievementsFilePath(),
                        _record, _lifetime.Token);
                } while (_saveAgain);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception e)
            {
                _dirty = true;
                BHLogger.LogError($"Failed to write achievements ({e})", null, nameof(AchievementsService));
            }
            finally
            {
                _saving = false;
            }
        }

        private void OnQuitting()
        {
            if (!_dirty || !MayWrite) return;

            _dirty = false;
            _fileLoader.SaveBlocking(BasePathType.PersistentData, PathUtils.GetAchievementsFilePath(), _record);
        }

        #endregion
    }
}
