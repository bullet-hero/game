using System;
using System.Collections.Generic;
using BH.Core.Models;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.Services.Shared;
using BH.Services.Shared.Cloud;
using BH.Services.Shared.Progress;
using BH.Services.Shared.Storage;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using UniRx;
using UnityEngine;
using VContainer.Unity;

namespace BH.Services.Root.Services.Cloud
{
    // Registered in every build and idle without a store (CloudStoreProvider.Store == null), the way
    // DiscordPresenceService idles without its seam. What syncs and the three-way rule:
    // Docs/Architecture/CLOUD_SAVES.md

    /// <summary> Mirrors the player's saves into the build's cloud store: one reconcile per launch,
    /// every write pushed on the statistics cadence, a final push while the client is still up. </summary>
    public sealed class CloudSyncService : IInitializable, ITickable, IDisposable
    {
        private readonly FileLoaderService _fileLoader;
        private readonly GameData _gameData;
        private readonly StatisticsService _statistics;
        private readonly GameSavesService _saves;
        private readonly BusyGateService _busy;
        private readonly LocalSettingsService _local;
        private readonly LevelsCache _levelsCache;
        private readonly LevelsExplorer _levelsExplorer;
        private readonly CollectionsService _collections;
        private readonly ThemeLibraryService _themes;
        private readonly EffectLibraryService _effects;
        private readonly ShapeLibraryService _shapes;
        private readonly PrefabLibraryService _prefabs;
        private readonly AvatarSkinService _skins;

        private readonly object _gate = new();
        private readonly HashSet<string> _dirty = new(CloudPaths.Comparer);
        private readonly HashSet<string> _refusedLogged = new(CloudPaths.Comparer);
        private readonly Subject<Unit> _changed = new();

        private const string ReconcileReason = "reconcile";

        private ICloudStore _store;
        private CloudSyncEngine _engine;
        private CloudSyncState _state;
        private bool _reconcilePending;
        private bool _reconciled;
        private float _timer;

        public CloudSyncService(FileLoaderService fileLoader, GameData gameData, StatisticsService statistics,
            GameSavesService saves, BusyGateService busy, LocalSettingsService local, LevelsCache levelsCache,
            LevelsExplorer levelsExplorer, CollectionsService collections, ThemeLibraryService themes,
            EffectLibraryService effects, ShapeLibraryService shapes, PrefabLibraryService prefabs,
            AvatarSkinService skins)
        {
            _skins = skins;
            _levelsCache = levelsCache;
            _levelsExplorer = levelsExplorer;
            _collections = collections;
            _themes = themes;
            _effects = effects;
            _shapes = shapes;
            _prefabs = prefabs;
            _fileLoader = fileLoader;
            _gameData = gameData;
            _statistics = statistics;
            _saves = saves;
            _busy = busy;
            _local = local;
        }

        /// <summary> Whether this build has a cloud store at all. </summary>
        public bool IsSupported => _store != null;

        /// <summary> The store's state now; <see cref="CloudStoreState.Unavailable"/> without one. </summary>
        public CloudStoreState State => _store?.State ?? CloudStoreState.Unavailable;

        /// <summary> When a sync last completed on this machine, UTC. </summary>
        public DateTime? LastSyncUtc => _state?.LastSyncUtc;

        /// <summary> Fires after every sync that did something. </summary>
        public IObservable<Unit> Changed => _changed;

        public void Initialize() => Initialize(CloudStoreProvider.Store, Application.persistentDataPath);

        /// <summary> Binds the service to a store and a profile root; tests pass their own. </summary>
        internal void Initialize(ICloudStore store, string root)
        {
            _store = store;
            if (_store == null) return;

            _engine = new CloudSyncEngine(root, _store, IsOpen);
            _state = CloudSyncState.Read(_local);

            _fileLoader.DocumentWritten += OnDocumentWritten;
            _store.Closing += OnClosing;
        }

        public void Dispose()
        {
            _changed.Dispose();

            if (_store == null) return;
            _fileLoader.DocumentWritten -= OnDocumentWritten;
            _store.Closing -= OnClosing;
        }

        // After the settings and statistics are loaded: what a pull changes is applied over them, live,
        // the way a profile import is. The busy slot, so no other writer runs while files are swapped.

        /// <summary> Reconciles once per session. A busy slot defers it to the next tick. </summary>
        public async UniTask ReconcileAsync()
        {
            if (_store == null || _reconciled) return;

            if (!CanSync(ReconcileReason)) return;

            // IsBusy first: TryEnter on a busy slot plays the error sound, and nothing here was asked for.
            if (_busy.IsBusy || !_busy.TryEnter(out var slot))
            {
                _reconcilePending = true;
                return;
            }

            _reconcilePending = false;
            _reconciled = true;

            using (slot)
            using (_statistics.SuspendWrites())
            {
                _fileLoader.FlushPendingBlocking();

                var report = _engine.Reconcile(_state, _gameData.Settings);
                Finish(report, ReconcileReason);

                if (report.PulledSettings != null) _gameData.PullSettings(report.PulledSettings);

                // Inside the suspension: the reload drops every dirty mark, so nothing stale is flushed
                // over the merged files between the two.
                if (report.StatisticsChanged) await _statistics.DiscardPendingAsync();

                // CLEAR THEN FETCH, as a delete does: Fetch only adds, so a level gone would keep its row.
                if (report.LevelsChanged)
                {
                    _levelsCache.Clear();
                    await _levelsExplorer.Fetch();
                }

                if (report.LibraryChanged)
                {
                    await _collections.Fetch();
                    await UniTask.WhenAll(_themes.Fetch(), _effects.Fetch(), _shapes.Fetch(), _prefabs.Fetch());
                }

                if (report.SkinsChanged && _skins != null) await _skins.Reload();
            }
        }

        // The tombstone outlives the session: a level deleted offline is deleted everywhere once it syncs.

        /// <summary> Records that the player deleted a level of their own here. </summary>
        public void RecordDeletion(LevelId levelId)
        {
            if (_store == null || !levelId.IsEnabled()) return;

            var key = levelId.value.ToString("N");
            if (!_state.PendingTombstones.Contains(key)) _state.PendingTombstones.Add(key);
            _state.Write(_local);
        }

        public void Tick()
        {
            if (_store == null) return;

            _timer += Time.unscaledDeltaTime;
            if (_timer < StatisticsRules.FlushSeconds) return;
            _timer = 0f;

            if (_reconcilePending) ReconcileAsync().Forget();
            else Mirror("mirror");
        }

        private void OnDocumentWritten(BasePathType pathType, string path)
        {
            if (pathType != BasePathType.PersistentData) return;

            var name = CloudPaths.ToCloudName(path);
            if (name == null) return;

            lock (_gate) _dirty.Add(name);
        }

        // The last moment the client is up; Application.quitting's own flushes run after and find
        // nothing left to write. Synchronous: nothing awaited on the quit path ever resumes.
        private void OnClosing()
        {
            if (!_reconciled || !CanSync("final push")) return;

            _statistics.FlushBlocking();
            _fileLoader.FlushPendingBlocking();

            // Everything, not only the dirty set: level and library writes raise no DocumentWritten.
            lock (_gate) _dirty.Clear();
            Finish(_engine.PushAll(_state), "final push");
        }

        private bool IsOpen(LevelId levelId)
        {
            var info = _gameData.MetaInfo;
            return !info.IsNotValid() && info.Meta.LevelId == levelId;
        }

        private void Mirror(string reason)
        {
            // Before the first reconcile the record is stale, and a push would overwrite another
            // machine's newer progress instead of merging it.
            if (!_reconciled) return;

            string[] names;
            lock (_gate)
            {
                if (_dirty.Count == 0) return;
                names = new string[_dirty.Count];
                _dirty.CopyTo(names);
                _dirty.Clear();
            }

            if (!CanSync(reason))
            {
                lock (_gate) _dirty.UnionWith(names);
                return;
            }

            var report = _engine.Push(names, _state);

            // A failed write is retried next tick; a deferred one waits for the next launch's reconcile.
            lock (_gate) _dirty.UnionWith(report.Failed);
            Finish(report, reason);
        }

        private bool CanSync(string reason)
        {
            if (_saves.Suppressed)
            {
                BHLogger.Log($"Cloud {reason} skipped: game saves are suppressed", null, nameof(CloudSyncService));
                return false;
            }

            return _store.IsAvailable;
        }

        private void Finish(CloudSyncReport report, string reason)
        {
            foreach (var name in report.Refused)
                if (_refusedLogged.Add(name))
                    BHLogger.LogWarning($"The cloud copy of {name} was saved by a newer version of the game " +
                                        "and is left untouched; update the game to sync it.", null,
                        nameof(CloudSyncService));

            var acted = report.Pushed + report.Pulled + report.Merged + report.Deleted + report.Failed.Count > 0;

            // A reconcile always records: LastSyncUtc moved, and so may the hashes of files it left alone.
            if (!acted && reason != ReconcileReason) return;

            _state.Write(_local);
            _changed.OnNext(Unit.Default);
            if (!acted) return;

            BHLogger.Log($"Cloud {reason}: {report.Pushed} pushed, {report.Pulled} pulled, " +
                         $"{report.Merged} merged, {report.Deleted} deleted, {report.Failed.Count} failed, " +
                         $"{report.Deferred.Count} deferred",
                null, nameof(CloudSyncService));
        }
    }
}