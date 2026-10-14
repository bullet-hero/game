using System;
using System.Collections.Generic;
using System.Threading;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Statistics;
using BH.SDK.Rules;
using BH.Services.Shared;
using BH.Services.Shared.Controls;
using BH.Services.Shared.Progress;
using BH.Services.Shared.Statistics;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using UniRx;
using UnityEngine;
using VContainer.Unity;

namespace BH.Services.Root.Services
{
    // StatisticsStore owns the files; this owns the clock, screen accounting and the one door screens
    // submit through (data flows UPWARDS: Services.Root cannot see Game or GameEditor). Time enters the
    // model once a second, disk every thirty (StatisticsRules); a run end flushes at once.

    /// <summary> Owns when the statistics change and when they are written. </summary>
    public class StatisticsService : ILevelProgressSource, IInitializable, ITickable, IDisposable
    {
        private readonly StatisticsStore _store;
        private readonly ScopeManager _scopes;
        private readonly LoadingScreenService _loading;
        private readonly ControlService _controls;

        private readonly Subject<LevelId> _badgeUpdated = new();
        private readonly Subject<LevelId> _runSubmitted = new();
        private readonly Subject<Unit> _reloaded = new();
        private readonly CompositeDisposable _disposables = new();
        private readonly CancellationTokenSource _lifetime = new();

        private float _modelTimer;
        private float _flushTimer;
        private float _lastSampleTime;

        private ScreenTimeKind _screen = ScreenTimeKind.Menu;
        private bool _runActive;
        private bool _quitting;

        /// <summary> Fires when one level badge changed, so a list on screen can redraw that row. </summary>
        public IObservable<LevelId> BadgeUpdated => _badgeUpdated;

        /// <summary> Fires once a finished run is folded into both files, with its level. </summary>
        public IObservable<LevelId> RunSubmitted => _runSubmitted;

        /// <summary> Fires after the statistics changed under the session - read back from disk, cleared or
        /// deleted - so whoever derives anything from them reads them again. </summary>
        public IObservable<Unit> Reloaded => _reloaded;

        /// <summary> The device-wide statistics. </summary>
        public GameStatistics Global => _store.Global;

        /// <summary> Fires after a flush wrote anything, with the levels it wrote. </summary>
        public IObservable<IReadOnlyList<LevelId>> Flushed => _store.Flushed;

        public StatisticsService(StatisticsStore store, ScopeManager scopes,
            LoadingScreenService loading, ControlService controls)
        {
            _store = store;
            _scopes = scopes;
            _loading = loading;
            _controls = controls;
        }

        public void Initialize()
        {
            _lastSampleTime = Time.realtimeSinceStartup;

            _scopes.OnLoad.Subscribe(OnScreenLoaded).AddTo(_disposables);

            // The last write of the session. Application.quitting fires before any OnDestroy, so the
            // numbers are still complete and the process is still alive - which is the only moment
            // a synchronous write is both possible and necessary.
            Application.quitting += OnQuitting;
        }

        public void Dispose()
        {
            Application.quitting -= OnQuitting;

            if (!_quitting) FlushBlocking();

            _lifetime.Cancel();
            _lifetime.Dispose();
            _disposables.Dispose();
            _badgeUpdated.Dispose();
            _runSubmitted.Dispose();
            _reloaded.Dispose();
        }

        /// <summary> Reads the device-wide file and counts this launch. </summary>
        public async UniTask LoadAsync(CancellationToken token = default)
        {
            await _store.LoadAsync(token);

            var profile = Global.Profile;
            profile.AppLaunches++;

            // FirstPlayedUtc is stamped by the first RUN rather than by the first launch, so the
            // profile screen says "playing since" rather than "installed on". LastPlayedUtc moves
            // with a run for the same reason.
            _store.MarkGlobalDirty();
        }

        #region Time

        public void Tick()
        {
            var now = Time.realtimeSinceStartup;
            var delta = now - _lastSampleTime;
            _lastSampleTime = now;

            // A negative or absurd delta is the editor coming back from a domain reload or the app
            // waking from the background; charging it would add hours nobody played.
            if (delta <= 0f || delta > 10f) return;

            _modelTimer += delta;
            if (_modelTimer < StatisticsRules.ModelTickSeconds) return;

            var seconds = (double)_modelTimer;
            _modelTimer = 0f;

            AccumulateTime(seconds);

            _flushTimer += (float)seconds;
            if (_flushTimer < StatisticsRules.FlushSeconds) return;

            _flushTimer = 0f;
            FlushAsync().Forget();
        }

        // Screen totals do not add up to the app total by design; loading is charged to loading.
        private void AccumulateTime(double seconds)
        {
            Global.Profile.TotalAppSeconds += seconds;

            var screen = _loading.IsActive ? ScreenTimeKind.Loading : _screen;
            Global.Screens.Add(screen, seconds);

            // Devices are charged only while a run is actually being played. Outside one the leading
            // device is whatever last touched a menu, and counting that would make this a measure of
            // idle time rather than of how the game is steered.
            if (_runActive)
            {
                var device = _controls.ActiveDevice();
                if (device.HasValue) Global.Devices.Add(device.Value, seconds);
            }

            _store.MarkGlobalDirty();
        }

        private void OnScreenLoaded(string key)
        {
            _screen = ScreenOf(key);

            // A screen swap is a natural place to write: the player is between things, the numbers
            // for what they just left are complete, and nothing is being simulated.
            FlushAsync().Forget();
        }

        // The scope keys are string literals throughout this project (ScopeManagerSettings binds
        // them to prefabs, and every caller of ScopeManager.Load writes one out), so this matches
        // them the same way rather than introducing a constants class only this file would use.
        private static ScreenTimeKind ScreenOf(string key) => key switch
        {
            "Game" => ScreenTimeKind.Game,
            "Editor" => ScreenTimeKind.Editor,
            _ => ScreenTimeKind.Menu,
        };

        /// <summary> Told by the game screen whether a run is in progress, which is what device time
        /// is charged against. </summary>
        public void SetRunActive(bool active) => _runActive = active;

        #endregion

        #region Submitting

        /// <summary> Records that a level was opened on the game screen. A visit, not an attempt. </summary>
        public void SubmitLevelSession(LevelId levelId, IString name, Version version)
        {
            var stats = _store.GetOrCreate(levelId, out var created);
            if (stats == null) return;

            if (created) Global.Totals.DistinctLevelsPlayed++;

            _store.RememberIdentity(stats, name, version);
            stats.SessionCount++;

            _store.MarkLevelDirty(levelId);
            _store.MarkGlobalDirty();
        }

        // RECORD IS THE EDITOR RULE, and it is passed in rather than decided here: whether a run may
        // set a record is a fact about how it was launched, which the screen that launched it knows
        // and this service does not.

        /// <summary> Folds a finished run into both files and writes them. </summary>
        public void SubmitRun(in RunSnapshot run, RunAccumulator accumulator, bool record,
            IString name, Version version)
        {
            var levelId = run.LevelId;
            var stats = _store.GetOrCreate(levelId, out var created);
            if (stats == null) return;

            if (created) Global.Totals.DistinctLevelsPlayed++;

            var wasCleared = stats.Cleared;
            var now = DateTime.UtcNow;

            _store.RememberIdentity(stats, name, version);
            StatisticsMath.MergeRun(stats, run, record, now, version);
            StatisticsMath.MergeDifficulty(stats.Difficulty, accumulator);
            StatisticsMath.MergeRun(Global, run, levelId, stats.Attempts, now);

            // Counted here rather than inside the merge, because "how many different levels have
            // been finished" is a fact about the collection of files and the merge only ever sees
            // one of them.
            if (!wasCleared && stats.Cleared) Global.Totals.DistinctLevelsCleared++;

            _store.MarkLevelDirty(levelId);
            _store.MarkGlobalDirty();
            _badgeUpdated.OnNext(levelId);

            // A finished run is written immediately rather than waiting for the thirty-second
            // timer: it is the one piece of state a player would actually notice losing.
            FlushAsync().Forget();
            _runSubmitted.OnNext(levelId);
        }

        /// <summary> Folds an editing session into a level file. </summary>
        public void SubmitEditorSession(LevelId levelId, IString name, Version version,
            double seconds, int saves, int autosaves, int operations)
        {
            var stats = _store.GetOrCreate(levelId, out var created);
            if (stats == null) return;

            if (created) Global.Totals.DistinctLevelsPlayed++;

            _store.RememberIdentity(stats, name, version);

            var editor = stats.Editor;
            editor.EditorOpens++;
            editor.TotalEditSeconds += seconds;
            editor.LastEditedUtc = DateTime.UtcNow;
            editor.Saves += saves;
            editor.Autosaves += autosaves;
            editor.Operations += operations;

            Global.Editor.OperationsExecuted += operations;

            _store.MarkLevelDirty(levelId);
            _store.MarkGlobalDirty();
            FlushAsync().Forget();
        }

        /// <summary> Steps one of the device-wide authoring counters. </summary>
        public void AddEditorTotal(EditorTotalKind kind, int delta = 1)
        {
            if (delta == 0) return;

            var editor = Global.Editor;
            switch (kind)
            {
                case EditorTotalKind.LevelsCreated: editor.LevelsCreated += delta; break;
                case EditorTotalKind.LevelsDeleted: editor.LevelsDeleted += delta; break;
                case EditorTotalKind.ObjectsCreated: editor.ObjectsCreated += delta; break;
                case EditorTotalKind.GeneratorsRun: editor.GeneratorsRun += delta; break;
                case EditorTotalKind.Resources: editor.TotalResources += delta; break;
                default: return;
            }

            _store.MarkGlobalDirty();
        }

        /// <summary> Records that every step of the tutorial was passed. Written at once, like a
        /// finished run - it is a moment the player would notice losing. </summary>
        public void AddTutorialCompletion()
        {
            var tutorial = Global.Tutorial;
            var now = DateTime.UtcNow;

            tutorial.Completions++;
            if (tutorial.FirstCompletedUtc == default) tutorial.FirstCompletedUtc = now;
            tutorial.LastCompletedUtc = now;

            _store.MarkGlobalDirty();
            FlushAsync().Forget();
        }

        #endregion

        #region Reading

        /// <summary> One level, from memory only - a list calls this per row, per keystroke. </summary>
        public bool TryGetBadge(LevelId levelId, out LevelProgressBadge badge)
        {
            badge = default;
            if (!_store.TryGet(levelId, out var stats)) return false;

            badge = StatisticsMath.BadgeOf(stats);
            return badge.HasValue;
        }

        /// <summary> One level, from memory only. </summary>
        public bool TryGetLevel(LevelId levelId, out LevelStatistics stats)
            => _store.TryGet(levelId, out stats);

        /// <summary> Whether the device-wide file on disk is from a newer build and was not read. </summary>
        public bool GlobalNewerOnDisk => _store.GlobalNewerOnDisk;

        /// <summary> Whether one level's file on disk is from a newer build and was not read. </summary>
        public bool IsLevelNewerOnDisk(LevelId levelId) => _store.IsNewerOnDisk(levelId);

        /// <summary> Throws away every statistic not yet written and reads the files back - what
        /// turning SuppressGameSaves off does to the session played while it was on. </summary>
        public async UniTask DiscardPendingAsync()
        {
            await _store.DiscardPendingAsync(_lifetime.Token);
            _badgeUpdated.OnNext(default);
            _reloaded.OnNext(Unit.Default);
        }

        /// <summary> Writes a fresh device-wide file over the one on disk, a newer one included. </summary>
        public UniTask OverwriteGlobalAsync() => _store.OverwriteGlobalAsync(_lifetime.Token);

        /// <summary> Skips every flush until the handle is disposed - a profile import holds it while
        /// stats/ is replaced. </summary>
        public IDisposable SuspendWrites() => _store.SuspendWrites();

        /// <summary> Drops the cache and reads stats/ back after a profile import replaced it. Whatever
        /// was not flushed before the import began is gone, which is why the import flushes first. </summary>
        public async UniTask ReloadAfterImportAsync()
        {
            await _store.DiscardPendingAsync(_lifetime.Token);
            _badgeUpdated.OnNext(default);
            _reloaded.OnNext(Unit.Default);
        }

        /// <summary> Reads several levels so a list can draw them. </summary>
        public async UniTask PrefetchAsync(IReadOnlyList<LevelId> levelIds,
            CancellationToken token = default)
        {
            try
            {
                await _store.PrefetchAsync(levelIds, token);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            if (levelIds == null) return;
            foreach (var levelId in levelIds) _badgeUpdated.OnNext(levelId);
        }

        #endregion

        #region Writing

        /// <summary> Writes whatever is dirty. </summary>
        public async UniTask FlushAsync()
        {
            if (_lifetime.IsCancellationRequested) return;

            try
            {
                await _store.FlushAsync(_lifetime.Token);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception e)
            {
                BHLogger.LogError($"Failed to write statistics ({e})", null, nameof(StatisticsService));
            }
        }

        /// <summary> Writes whatever is dirty, immediately, on this thread. </summary>
        public void FlushBlocking() => _store.FlushBlocking();

        #endregion

        #region Removing

        // THE ANNOUNCEMENT IS WHY THESE ARE HERE and not called straight on the store: a badge is
        // drawn from memory, so whoever is showing one has to be told the answer changed. The store
        // owns the files and the cache; this owns who finds out.

        /// <summary> Removes one level's statistics. False when it had none. </summary>
        public async UniTask<bool> DeleteLevelAsync(LevelId levelId)
        {
            var deleted = await _store.DeleteLevelAsync(levelId);
            _badgeUpdated.OnNext(levelId);
            if (deleted) _reloaded.OnNext(Unit.Default);
            return deleted;
        }

        /// <summary> Removes several levels' statistics. Returns how many files went. </summary>
        public async UniTask<int> DeleteLevelsAsync(IReadOnlyList<LevelId> levelIds)
        {
            if (levelIds == null) return 0;

            var deleted = await _store.DeleteLevelsAsync(levelIds);
            foreach (var levelId in levelIds) _badgeUpdated.OnNext(levelId);
            if (deleted > 0) _reloaded.OnNext(Unit.Default);
            return deleted;
        }

        // Every id that HAD a file is announced, not only the ones still listed: a browser drawing a
        // badge for a level whose file has just gone would otherwise keep drawing it until something
        // else happened to refresh it.

        /// <summary> Removes every statistics file, per level and device-wide. Returns how many
        /// files went. </summary>
        public async UniTask<int> ClearAllAsync()
        {
            var known = StatisticsStore.ListStoredLevels();
            var deleted = await _store.ClearAllAsync();

            for (var i = 0; i < known.Count; i++) _badgeUpdated.OnNext(known[i]);
            _reloaded.OnNext(Unit.Default);
            return deleted;
        }

        private void OnQuitting()
        {
            _quitting = true;
            FlushBlocking();
        }

        #endregion
    }

    /// <summary> The device-wide authoring counters that belong to no single level. </summary>
    public enum EditorTotalKind : byte
    {
        LevelsCreated = 0,
        LevelsDeleted = 1,
        ObjectsCreated = 2,
        GeneratorsRun = 3,
        Resources = 4,
    }
}