using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using BH.Core.Services;
using BH.SDK.Models;
using BH.SDK.Models.Meta;
using BH.SDK.Models.Primitives;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.Performance;
using BH.Services.Shared.Progress;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using UniRx;
using VContainer.Unity;

namespace BH.Services.GameEditor.Services
{
    // Why after the save and a slice per frame, and what an edit made meanwhile means:
    // Docs/Architecture/PERFORMANCE_RATING.md, "The level's half".

    /// <summary> Measures the open level's demand a slice per frame: after every explicit save, written into
    /// metadata.json; on open, when the file carries none current, kept for the session only. </summary>
    public sealed class LevelDemandMeasureService : IInitializable, IDisposable
    {
        private const double SliceBudgetMs = 4d;

        private readonly GameData _gameData;
        private readonly EditorService _editorService;
        private readonly LevelDirtyService _dirty;
        private readonly LevelDemandAnalyzer _analyzer;
        private readonly LevelLoaderService _levelLoader;
        private readonly BusyGateService _busy;
        private readonly PlayerService _playerService;

        private readonly Subject<Unit> _changed = new();
        private readonly CompositeDisposable _disposables = new();
        private readonly Dictionary<LevelId, LevelDemand> _session = new();

        private CancellationTokenSource _running;

        public LevelDemandMeasureService(GameData gameData, EditorService editorService, LevelDirtyService dirty,
            LevelDemandAnalyzer analyzer, LevelLoaderService levelLoader, BusyGateService busy,
            PlayerService playerService)
        {
            _gameData = gameData;
            _editorService = editorService;
            _dirty = dirty;
            _analyzer = analyzer;
            _levelLoader = levelLoader;
            _busy = busy;
            _playerService = playerService;
        }

        /// <summary> Fires when a measurement finished and <see cref="Resolve"/> may answer differently.
        /// </summary>
        public IObservable<Unit> Changed => _changed;

        /// <summary> Whether a measurement is running. </summary>
        public bool IsMeasuring => _running != null;

        /// <summary> The demand to score <paramref name="meta"/> with; null when it is unknown. </summary>
        public LevelDemand Resolve(LevelMeta meta)
        {
            if (meta == null) return null;
            if (LevelDemand.IsCurrent(meta.LevelDemand)) return meta.LevelDemand;
            return _session.TryGetValue(meta.LevelId, out var demand) ? demand : null;
        }

        public void Initialize()
        {
            _editorService.ExplicitlySaved.Subscribe(_ => Start(write: true)).AddTo(_disposables);
            _editorService.LevelOpened.Subscribe(_ => OnOpened()).AddTo(_disposables);
            _editorService.LevelDeleted.Subscribe(_ => Cancel()).AddTo(_disposables);
            _playerService.LevelDisposed.Subscribe(_ => Cancel()).AddTo(_disposables);
        }

        public void Dispose()
        {
            Cancel();
            _disposables.Dispose();
            _changed.Dispose();
        }

        private void OnOpened()
        {
            Cancel();
            var meta = _gameData.MetaInfo.Meta;
            if (meta == null || LevelDemand.IsCurrent(meta.LevelDemand) || _session.ContainsKey(meta.LevelId)) return;

            Start(write: false);
        }

        private void Start(bool write)
        {
            Cancel();
            var meta = _gameData.MetaInfo.Meta;
            if (meta == null) return;

            var measurement = _analyzer.Begin(_gameData.Level, ref _gameData.LevelState, _gameData.PlayerTime);
            if (measurement == null) return;

            _running = new CancellationTokenSource();
            Run(measurement, meta.LevelId, write, _running).Forget();
        }

        private void Cancel()
        {
            if (_running == null) return;

            _running.Cancel();
            _running.Dispose();
            _running = null;
        }

        private async UniTaskVoid Run(DemandMeasurement measurement, LevelId levelId, bool write,
            CancellationTokenSource source)
        {
            var token = source.Token;
            var watch = Stopwatch.StartNew();
            var frames = 0;

            while (true)
            {
                if (await UniTask.Yield(PlayerLoopTiming.Update, token).SuppressCancellationThrow()) return;
                if (!StillMeasurable(measurement, levelId))
                {
                    BHLogger.Log<LevelDemandMeasureService>("Level demand measurement abandoned: the level changed");
                    End(source);
                    return;
                }

                frames++;
                if (_analyzer.Step(measurement, ref _gameData.LevelState, SliceBudgetMs)) break;
            }

            var demand = LevelDemandAnalyzer.Reduce(measurement.Windows);
            var written = write && await TryWrite(demand, token);
            if (token.IsCancellationRequested) return;
            if (_gameData.MetaInfo.Meta?.LevelId != levelId)
            {
                End(source);
                return;
            }

            if (write) _gameData.MetaInfo.Meta.LevelDemand = demand;
            else _session[levelId] = demand;

            BHLogger.Log<LevelDemandMeasureService>(
                $"Level demand measured in {watch.Elapsed.TotalMilliseconds:F0} ms over {frames} frames " +
                $"({measurement.SampleCount} samples), " +
                (!write ? "kept for the session" : written ? "written" : "carried by the next save"));

            End(source);
            _changed.OnNext(Unit.Default);
        }

        // An edit made meanwhile is measured as it plays (the demand is advisory); a level whose timing or
        // state went away is another level.
        private bool StillMeasurable(DemandMeasurement measurement, LevelId levelId)
        {
            var level = _gameData.Level;
            return ReferenceEquals(level, measurement.Level) && _gameData.LevelState.Initialized
                                                            && _gameData.MetaInfo.Meta?.LevelId == levelId
                                                            && level.Settings.Fps == measurement.Fps
                                                            && level.Settings.FrameDuration == measurement.FrameDuration;
        }

        // Only while the file matches the model: the live meta is then what is on disk, plus the demand.
        // Unsaved edits keep it in the live meta, for the next save to write.
        private async UniTask<bool> TryWrite(LevelDemand demand, CancellationToken token)
        {
            IDisposable slot;
            while (!_busy.TryEnter(out slot))
                if (await UniTask.Yield(PlayerLoopTiming.Update, token).SuppressCancellationThrow()) return false;

            using (slot)
            {
                var info = _gameData.MetaInfo;
                if (_dirty.IsDirty || info.Meta == null || info.LevelDirectory == null || !info.LevelDirectory.Exists)
                    return false;

                var meta = info.Meta.Copy();
                meta.LevelDemand = demand;
                try
                {
                    await _levelLoader.SaveMetaInfo(info.LevelDirectory, meta, info.MetaFormat, token);
                    return true;
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    BHLogger.LogException<LevelDemandMeasureService>(exception);
                    return false;
                }
            }
        }

        private void End(CancellationTokenSource source)
        {
            if (!ReferenceEquals(_running, source)) return;

            _running.Dispose();
            _running = null;
        }
    }
}
