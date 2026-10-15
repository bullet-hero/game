using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using BH.Core.Models;
using BH.Core.Services;
using BH.Core.Utils;
using BH.Shared.Utils;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Services;
using BH.GamePlayer;
using BH.GamePlayer.Models;
using BH.SDK.Generators;
using BH.SDK.Models;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.SDK.Services;
using BH.SDK.Utils;
using BH.SDK.Validations;
using BH.SDK.Serialization.Serializers;
using BH.Services.GameEditor.Utils;
using BH.Services.Root.Models;
using BH.Services.Root.Services;
using BH.Services.Root.Services.Cloud;
using BH.Services.Shared;
using BH.Services.Shared.Performance;
using BH.Services.Shared.Progress;
using BH.Shared.Logging;
using BH.Shared.Progress;
using Cysharp.Threading.Tasks;
using UniRx;
using VContainer.Unity;

namespace BH.Services.GameEditor.Services
{
    public class EditorService : IInitializable, IDisposable
    {
        private readonly GameData _gameData;
        private readonly LevelLoaderService _levelLoader;
        private readonly PlayData _playData;
        private readonly LevelEditor _editor;
        private readonly OperationBuffer _operationBuffer;
        private readonly PlayerService _playerService;
        private readonly UserLogger _logger;
        private readonly ValidationFacade _validation = new();
        private readonly EditorAvatarService _editorAvatar;
        private readonly LevelPlayer _levelPlayer;
        private readonly BusyGateService _busy;
        private readonly LoadingScreenService _loading;
        private readonly LevelBackupService _backups;

        private readonly CompositeDisposable _disposables;

        // "The file on disk and the model in memory just agreed": neither carries the level (every listener
        // has GameData). A fresh level and a manual save both reset AutosaveService's clock.
        private readonly Subject<Unit> _levelOpened = new();
        private readonly Subject<bool> _levelSaved = new();
        private readonly Subject<Unit> _levelCreated = new();
        private readonly Subject<Unit> _levelDeleted = new();

        /// <summary> Fires once a level has been loaded or created and is fully in memory. </summary>
        public IObservable<Unit> LevelOpened => _levelOpened;

        // The payload is whether the save announced itself: an autosave fires this like Ctrl+S, so a SOUND
        // listener must tell them apart. Pure reactors to "file and model agree" (dirty flag, autosave clock,
        // counter) ignore it.

        /// <summary> Fires once level.* and metadata.* on disk match the open level. True when the
        /// save announced itself, false for a quiet one (autosave). </summary>
        public IObservable<bool> LevelSaved => _levelSaved;

        // SEPARATE FROM LevelOpened, which fires for a created level too - so a listener that wanted
        // to tell the two apart could not. Creating and deleting are the two things a counter of
        // "levels made on this device" is actually about.

        /// <summary> Fires once a NEW level has been created and opened. </summary>
        public IObservable<Unit> LevelCreated => _levelCreated;

        /// <summary> Fires once the open level has been deleted from disk. </summary>
        public IObservable<Unit> LevelDeleted => _levelDeleted;

        public EditorService(GameData gameData, LevelLoaderService levelLoader, PlayData playData, LevelEditor editor,
            OperationBuffer operationBuffer, PlayerService playerService, UserLogger logger,
            EditorAvatarService editorAvatar, LevelPlayer levelPlayer,
            BusyGateService busy, LoadingScreenService loading, LevelBackupService backups,
            LevelProtectionService protection, LowMemoryService lowMemory, CloudSyncService cloud,
            LevelDemandAnalyzer demandAnalyzer)
        {
            _demandAnalyzer = demandAnalyzer;
            _cloud = cloud;
            _lowMemory = lowMemory;
            _protection = protection;
            _gameData = gameData;
            _levelLoader = levelLoader;
            _playData = playData;
            _editor = editor;
            _operationBuffer = operationBuffer;
            _playerService = playerService;
            _logger = logger;
            _editorAvatar = editorAvatar;
            _levelPlayer = levelPlayer;
            _busy = busy;
            _loading = loading;
            _backups = backups;

            _disposables = new CompositeDisposable(4) { _levelOpened, _levelSaved, _levelCreated, _levelDeleted };
        }

        private readonly LevelProtectionService _protection;
        private readonly LevelDemandAnalyzer _demandAnalyzer;

        // What the editor gives back when the OS asks (Root owns the warning):
        // OperationGraph.DropAbandonedBranches. The level model, the open LevelState and the live undo line
        // stay.
        private readonly LowMemoryService _lowMemory;
        private readonly CloudSyncService _cloud;

        /// <summary> Why the last level load ended the way it did. A view asks this to tell a
        /// declined passphrase apart from a damaged file. </summary>
        public ProtectedLoadResult LastLoadResult { get; private set; } = ProtectedLoadResult.Ok;

        // Whether a level is open IN THIS SESSION, which GameData cannot answer: MetaInfo and Level survive a
        // scope switch. False until this session opens or creates one; seeded true only for the Play round
        // trip.

        /// <summary> Whether this editor session has a level open. </summary>
        public bool HasOpenLevel { get; private set; }

        private static string MessageFor(ProtectedLoadResult result)
        {
            switch (result)
            {
                case ProtectedLoadResult.PassphraseRequired: return "editor_protection_needed";
                case ProtectedLoadResult.WrongPassphrase: return "editor_protection_wrong";
                case ProtectedLoadResult.NotFound: return "editor_protection_missing";
                default: return "editor_protection_damaged";
            }
        }

        // Adding, changing and removing protection are ONE file operation (no reload, resimulation or undo
        // entry). The session's cached passphrase and MetaInfo's flag must move with it, or the next save
        // writes a file nobody can open.

        /// <summary> Writes the level behind a new passphrase, or - given none - back in the clear. </summary>
        public async UniTask SetProtection(string passphrase, CancellationToken token = new())
        {
            if (!_gameData.ValidLevel) return;
            if (!_busy.TryEnter(out var slot)) return;
            using var _ = slot;

            var info = _gameData.MetaInfo;
            var levelId = info.Meta.LevelId;
            var wanted = string.IsNullOrEmpty(passphrase) ? null : passphrase.ToCharArray();

            _levelLoader.ValidateLevelDirectory(info.LevelDirectory);
            await _levelLoader.SaveLevelProtected(info.LevelDirectory, _gameData.Level, info.LevelFormat,
                wanted, token);

            _protection.Set(levelId, wanted);
            if (wanted != null) Array.Clear(wanted, 0, wanted.Length);

            _gameData.SetMeta(info.WithLevelProtection(!string.IsNullOrEmpty(passphrase)));

            _levelSaved.OnNext(true);
            _logger.InfoKey(string.IsNullOrEmpty(passphrase)
                ? "editor_protection_removed"
                : "editor_protection_set");
        }

        public void Initialize()
        {
            // The round trip is the one way a session starts with a level already loaded - the same
            // three facts EditorEntryPoint branches on, and Initializables run before Startables, so
            // this reads PlayerInfo before that one clears it.
            HasOpenLevel = _gameData.IsEditorRoundTrip && _gameData.ValidLevel && _gameData.MetaInfo.IsValid();

            // Objects are created by hand here, so outgrowing the per-frame buffers is routine
            // rather than an emergency - it only changes how the growth is reported. Reset on the
            // way out, same as EditorAudioMuteService/EditorPostProcessingService do with their flags.
            _levelPlayer.RoutineCapacityGrowth = true;
            _disposables.Add(Disposable.Create(() => _levelPlayer.RoutineCapacityGrowth = false));

            _playerService.LevelTimeSimulated.Subscribe(OnTimeSimulated).AddTo(_disposables);
            _disposables.Add(Disposable.Create(() =>
            {
                _editorAvatar.DestroyIfExists();

                if (_gameData.IsEditorRoundTrip)
                {
                    // WHAT THE EDITOR OWNS AND THE RUN DOES NOT, captured here because this is the
                    // last moment it still exists: the run overwrites both fields the moment
                    // PlayerService.ResumeExistingLevel applies the launch screen's own options.
                    _gameData.SetEditorPlayback(EditorPlaybackHandoff.Capture(
                        _playData.timeLevel, _playData.speedModifier));

                    // Prefab Mode is a SESSION and ends here: its stack lives in PrefabModeService, while
                    // GameData's pair would keep naming a template nothing has open (and selection is a no-op
                    // while ActivePrefabId is set).
                    _gameData.ResetActiveScope();

                    _playerService.ClearFrame();
                    return;
                }

                _playerService.DisposeLevel();
            }));

            // AnyApplied, not Undo/RedoApplied: a fresh edit is neither, and must re-simulate too.
            _editor.AnyApplied.Subscribe(EditorUpdated).AddTo(_disposables);

            _lowMemory.Triggered.Subscribe(_ => OnLowMemory()).AddTo(_disposables);
        }

        // Logged, not announced: a toast is noise when the OS is about to kill the process (the History tab
        // reports it).
        private void OnLowMemory()
        {
            var dropped = _operationBuffer.Graph.DropAbandonedBranches();
            BHLogger.Log<EditorService>($"Low memory: dropped {dropped} abandoned history branches");
        }

        public void Dispose()
        {
            _disposed = true;
            _disposables.Dispose();
        }

        // A load outlives its screen when the scope is swapped mid-await (an MCP navigation): its subjects are
        // disposed by then, so it ends silently instead of throwing into whoever awaited it.
        private bool _disposed;

        // The end of the range is PlayerService.ApplyLoop's (it runs just before this event). What is left is
        // the FLOOR, which no loop range owns: a scrub or a negative speed can drive time below zero.

        private void OnTimeSimulated(PlayData playData)
        {
            if (playData.timeLevel >= FrameRules.MinTime) return;

            playData.timeLevel = FrameRules.MinTime;
            _playerService.Stop();
        }

        private void EditorUpdated(LevelEditorOperation operation)
        {
            _playerService.ForceUpdate();
        }

        // A cancel only where abandoning is safe: the READING paths (open, restore). Cancelled while reading,
        // the open level stays; while building, no level is open - a state the editor starts in. Create and
        // Delete write files; Save raises no loading screen.
        private CancellableStage BeginCancellable(LoadingStage stage, CancellationToken outer)
        {
            var cancellation = CancellationTokenSource.CreateLinkedTokenSource(outer);
            return new CancellableStage(_loading.Begin(stage, cancellation.Cancel), cancellation);
        }

        /// <summary> A loading session plus the source its Cancel button fires. </summary>
        private readonly struct CancellableStage : IDisposable
        {
            private readonly IDisposable _session;
            private readonly CancellationTokenSource _cancellation;

            /// <summary> What the work runs under. </summary>
            public CancellationToken Token => _cancellation.Token;

            public CancellableStage(IDisposable session, CancellationTokenSource cancellation)
            {
                _session = session;
                _cancellation = cancellation;
            }

            // The session first, so the button is gone before the source it fires is.
            public void Dispose()
            {
                _session.Dispose();
                _cancellation.Dispose();
            }
        }

        // EVERY entry point takes the busy slot first: Ctrl+S and the command palette call straight through,
        // and two concurrent File.WriteAllBytesAsync calls against one path is what that meant. A refused
        // call returns silently.

        public async UniTask LoadLevelAsync(LevelMetaInfo info, CancellationToken token = new())
        {
            // A stub opens only through RepairLevelAsync: an ordinary save would write its placeholder.
            if (info.MetaMissing || info.LevelMissing)
            {
                LastLoadResult = ProtectedLoadResult.NotFound;
                _logger.WarnKey("editor_level_needs-repair");
                return;
            }

            if (!_busy.TryEnter(out var slot)) return;
            using var _ = slot;

            // Loading covers the whole editor rather than greying one button: the screen behind it is
            // about to be pointed at a different level, so nothing on it is answerable meanwhile.
            using var session = BeginCancellable(LoadingStage.Reading, token);

            // Abandoning this leaves either the open level or none, both states the editor knows - so the
            // cancel needs no unwinding, only the report that says which.
            var cancelled = await LoadLevelInternal(info, session.Token).SuppressCancellationThrow();
            if (cancelled)
                _logger.WarnKey(HasOpenLevel
                    ? "editor_level_load-cancelled-kept"
                    : "editor_level_load-cancelled");
        }

        // Restoring is a file operation FOLLOWED by an ordinary load under ONE slot: a save landing between
        // overwriting level.* and reading it back would write the old level over the restored file. Metadata
        // is untouched and the FORMAT is re-resolved from disk; the file on DISK is backed up first.

        /// <summary> Replaces the open level's file with one of its backups and reloads it. </summary>
        public async UniTask RestoreBackupAsync(FileInfo backup, CancellationToken token = new())
        {
            if (!_busy.TryEnter(out var slot)) return;
            using var _ = slot;

            if (!_playData.levelInitialized) return;
            _gameData.AssertMeta();

            using var session = BeginCancellable(LoadingStage.Reading, token);

            var info = _gameData.MetaInfo;
            var maxFiles = _gameData.Settings.GameEditor.Savings.MaxAutosaveFiles;

            try
            {
                await _backups.RestoreBackup(backup, info.LevelDirectory, info.Meta.LevelId, maxFiles,
                    DateTime.Now, session.Token);
            }
            // Nothing has been overwritten if this threw before the write, and the level in memory is
            // untouched either way - so the level stays open and the author is told, rather than the
            // editor being left pointed at a level it did not manage to replace.
            catch (Exception e)
            {
                BHLogger.LogError($"Restore failed ({e})", null, nameof(EditorService));
                _logger.ErrorKey("editor_level_backup-failed");
                return;
            }

            await LoadLevelInternal(info, token);
            _logger.InfoKey("editor_level_backup-restored", backup.Name);
        }

        // The ungated half, for the same reason `SaveInternal` is one: `RestoreBackupAsync` already
        // holds the slot, and the public `LoadLevelAsync` would refuse itself here.
        private async UniTask LoadLevelInternal(LevelMetaInfo info, CancellationToken token)
        {
            // Asking is the level BROWSER's job before the scope switch; a load that cannot open the file
            // must say so, not leave an empty editor looking like a corrupt level.
            var passphrase = _protection.Get(info.Meta.LevelId);
            var loaded = await _levelLoader.LoadLevelProtected(info.LevelDirectory, passphrase, token);

            if (!loaded.IsOk)
            {
                LastLoadResult = loaded.Result;

                // A newer level is told through the update window by whoever asked for the load,
                // which is the one surface that can offer the download; a console line would be a
                // second, weaker answer to the same thing.
                if (loaded.Result != ProtectedLoadResult.Newer) _logger.WarnKey(MessageFor(loaded.Result));
                return;
            }

            LastLoadResult = ProtectedLoadResult.Ok;

            // Disposed only once there is a level to replace it: a file that will not open leaves the open
            // level open rather than an empty editor.
            if (_playData.levelInitialized)
                DisposeLevel();
            HasOpenLevel = false;

            ReportSubstitutions();
            ReportPlacements();

            _gameData.SetMeta(info.WithLevelFormat(loaded.Format).WithLevelProtection(loaded.WasProtected));
            _gameData.SetPlayerInfo(LevelPlayerInfo.Default);
            _gameData.SetLevel(loaded.Value);

            // Resources and Building are reported by InitLevel itself - see its header.
            await _playerService.InitLevel(token);
            if (_disposed) return;

            HasOpenLevel = true;
            _levelOpened.OnNext(Unit.Default);
        }

        // ONE console line, not one per substitution (a single unknown tag is one finding per value that
        // carried it).
        private void ReportSubstitutions()
        {
            var substitutions = _levelLoader.LastSubstitutions;

            _degraded.OnLevelOpened(substitutions.Count > 0);

            if (!_degraded.OpenedDegraded) return;
            _logger.WarnKey("editor_level_degraded", substitutions.Count);
        }

        // A separate line from the degraded one: a substitution means another build wrote the file, a
        // placement finding means this build could not rebuild a prefab's content. It does NOT feed
        // DegradedSavePolicy (repairable authored data).
        private void ReportPlacements()
        {
            var expansion = _levelLoader.LastExpansion;
            if (expansion.IsEmpty) return;

            _logger.WarnKey("editor_level_placements-incomplete", expansion.Count);
        }

        public async UniTask CreateLevelAsync(Level level, LevelMeta meta,
            SerializationType levelFormat = SerializationType.Json,
            SerializationType metaFormat = SerializationType.Json,
            CancellationToken token = new())
        {
            if (!_busy.TryEnter(out var slot)) return;
            using var _ = slot;

            using var session = _loading.Begin(LoadingStage.Creating);

            var newDirectory = PathUtils.GetLevelDirectoryInfo(meta.LevelId);
            // Stamped as written NOW, since the two documents are about to be: a created level with
            // the default date would open the browser sorted to the very bottom of the newest-first
            // list, which is the one place it certainly does not belong.
            var metaInfo = new LevelMetaInfo(newDirectory, meta, levelFormat, metaFormat,
                modifiedUtc: DateTime.UtcNow);

            await OpenInMemoryAndSave(metaInfo, level, created: true, token);
        }

        // A level built in memory is on disk before the author touches it (an import leaves a song and a
        // cover with no level.*). Save runs LAST (its hints read the built LevelState) and is the UNGATED
        // half: every caller already holds the slot.
        private async UniTask OpenInMemoryAndSave(LevelMetaInfo metaInfo, Level level, bool created,
            CancellationToken token)
        {
            if (_playData.levelInitialized)
                DisposeLevel();

            // A level built here came from this build, so nothing was substituted reading it - and one
            // built while a degraded level was open must not inherit its mark.
            _degraded.OnLevelCreated();

            _gameData.SetMeta(metaInfo);
            _gameData.SetPlayerInfo(LevelPlayerInfo.Default);
            _gameData.SetLevel(level);

            await _playerService.InitLevel(token);
            if (_disposed) return;

            HasOpenLevel = true;
            if (created) _levelCreated.OnNext(Unit.Default);
            _levelOpened.OnNext(Unit.Default);

            _loading.Report(LoadingStage.Saving);
            await SaveInternal(token);
        }

        // Read BEFORE anything is written: a level that turns out newer, damaged or behind a wrong
        // passphrase must not leave a fresh metadata file behind. One slot covers the whole repair.

        /// <summary> Recreates the missing document of a listed stub on disk, opens the level and saves
        /// it. `backup` is the level file to restore, or null for an empty level; unused for
        /// metadata. </summary>
        public async UniTask RepairLevelAsync(LevelMetaInfo info, FileInfo backup,
            CancellationToken token = new())
        {
            if (!info.MetaMissing && !info.LevelMissing) return;
            if (!_busy.TryEnter(out var slot)) return;
            using var _ = slot;

            using var session = BeginCancellable(LoadingStage.Reading, token);

            if (info.MetaMissing)
            {
                if (!await RepairMeta(info, session.Token, token)) return;
            }
            else if (backup != null)
            {
                if (!await RestoreMissingLevel(info, backup, session.Token, token)) return;
            }
            else
            {
                // The generated metadata is discarded: the folder's own stays.
                var level = new EmptyLevelGenerator().Create(new EmptyLevelGenerator.Parameters()).Level;
                var metaInfo = info.WithLevelMissing(false).WithLevelProtection(false)
                    .WithLevelFormat(_gameData.Settings.GameEditor.Serialization.LevelMode);

                await OpenInMemoryAndSave(metaInfo, level, created: false, token);
            }

            _logger.InfoKey("editor_level_repaired");
        }

        private async UniTask<bool> RepairMeta(LevelMetaInfo info, CancellationToken readToken,
            CancellationToken writeToken)
        {
            await LoadLevelInternal(info, readToken);
            if (LastLoadResult != ProtectedLoadResult.Ok) return false;

            var meta = LevelMetaRepair.CreateRepaired(info.Meta);

            // A minted id must carry the session's passphrase, or the save writes the level in the clear.
            if (!meta.LevelId.Equals(info.Meta.LevelId) && _protection.Has(info.Meta.LevelId))
            {
                _protection.Set(meta.LevelId, _protection.Get(info.Meta.LevelId));
                _protection.Forget(info.Meta.LevelId);
            }

            try
            {
                LevelMetaRepair.MoveDamagedAside(info.LevelDirectory);
            }
            catch (Exception e)
            {
                BHLogger.LogError($"Can't move the damaged metadata aside ({e})", null, nameof(EditorService));
                _logger.ErrorKey("editor_level_repair-failed");
                return false;
            }

            _gameData.SetMeta(_gameData.MetaInfo.WithRepairedMeta(meta,
                _gameData.Settings.GameEditor.Serialization.LevelMode));

            _loading.Report(LoadingStage.Saving);
            await SaveInternal(writeToken);
            return true;
        }

        // The restored file stays on disk even if it then fails to open: it is a real copy of the level.
        private async UniTask<bool> RestoreMissingLevel(LevelMetaInfo info, FileInfo backup,
            CancellationToken readToken, CancellationToken token)
        {
            try
            {
                await _backups.RestoreBackup(backup, info.LevelDirectory, info.Meta.LevelId,
                    _gameData.Settings.GameEditor.Savings.MaxAutosaveFiles, DateTime.Now, readToken);
            }
            catch (Exception e)
            {
                BHLogger.LogError($"Restore failed ({e})", null, nameof(EditorService));
                _logger.ErrorKey("editor_level_backup-failed");
                return false;
            }

            var restored = info.WithLevelMissing(false).WithLevelProtection(
                backup.Name.EndsWith(FileNames.EncryptedExtension, StringComparison.Ordinal));

            await LoadLevelInternal(restored, token);
            return LastLoadResult == ProtectedLoadResult.Ok;
        }

        // Releases the managed half too: GameData.Level held the whole SDK model after LevelState died. The
        // Editor to Game round trip skips this on purpose (GameData.IsEditorRoundTrip).
        private void DisposeLevel()
        {
            _operationBuffer.Clear();
            _playerService.DisposeLevel();
            _gameData.ClearLevel();
        }

        /// <summary> The line an author sees when a save wrote a level validation is unhappy with. </summary>
        private const string SaveFindingsKey = "editor_rules_save-findings";

        // The rule itself lives in DegradedSavePolicy, which says what it decides and why; this
        // service owns only the one instance and the IO around it.
        private readonly DegradedSavePolicy _degraded = new();

        /// <summary> Whether the open level lost something on the way in. </summary>
        public bool OpenedDegraded => _degraded.OpenedDegraded;

        public async UniTask Save(CancellationToken token = new())
        {
            if (!_busy.TryEnter(out var slot)) return;
            using var _ = slot;

            await SaveInternal(token);
        }

        // The autosave's half of a save: it only keeps quiet (AutosaveService reports save + backup as ONE
        // line). It takes a capture the caller holds and reports whether it ran: a refused slot must put the
        // caller's "owed a copy" flag back.

        /// <summary> Saves a captured snapshot without announcing it. False when the busy slot was
        /// taken. </summary>
        public async UniTask<bool> SaveCaptured(SaveRequest request, byte[] payload,
            CancellationToken token = new())
        {
            if (!_busy.TryEnter(out var slot)) return false;
            using var _ = slot;

            await WriteCaptured(request, payload, quiet: true, token);
            return true;
        }

        /// <summary> Serializes a captured snapshot off the main thread, for a caller writing those
        /// bytes somewhere of its own first. </summary>
        public async UniTask<byte[]> SerializeCaptured(SaveRequest request, CancellationToken token = new())
        {
            return await _levelLoader.SerializeLevel(request.Snapshot, request.LevelFormat, token);
        }

        // Saves a SNAPSHOT: operations mutate Level in place on the main thread while SerializeEnvelope walks
        // it on a pool thread. Hint sweeps stay on the LIVE level inside the freeze (the Raw tab reads it).
        // No loading screen. Costs and the validation pass: Docs/Editor/SAVING_AND_DIRTY_STATE.md
        private async UniTask SaveInternal(CancellationToken token, bool quiet = false)
        {
            if (!TryCaptureSave(refreshHints: true, out var request)) return;

            await WriteCaptured(request, payload: null, quiet, token);
        }

        // The main-thread freeze reads the LIVE level, so an `await` anywhere in it is a bug: an edit would
        // land mid-snapshot.

        // Everything a write reads, taken at one instant as VALUES: a load, delete or format change repoints
        // GameData.

        /// <summary> One save's frozen input: the snapshot, its metadata and where they go. </summary>
        public readonly struct SaveRequest
        {
            public readonly Level Snapshot;
            public readonly LevelMeta Meta;
            public readonly DirectoryInfo LevelDirectory;
            public readonly SerializationType LevelFormat;
            public readonly SerializationType MetaFormat;

            /// <summary> The level's own passphrase, null when it carries none. </summary>
            public readonly char[] Passphrase;

            public SaveRequest(Level snapshot, LevelMeta meta, DirectoryInfo levelDirectory,
                SerializationType levelFormat, SerializationType metaFormat, char[] passphrase)
            {
                Snapshot = snapshot;
                Meta = meta;
                LevelDirectory = levelDirectory;
                LevelFormat = levelFormat;
                MetaFormat = metaFormat;
                Passphrase = passphrase;
            }
        }

        /// <summary> Freezes what a save will write. False when there is no open level. </summary>
        public bool TryCaptureSave(bool refreshHints, out SaveRequest request)
        {
            request = default;
            if (!_playData.levelInitialized) return false;

            _gameData.AssertLevel();
            _gameData.AssertMeta();

            var level = _gameData.Level;

            if (refreshHints)
            {
                // Advisory capacity hint, recomputed on explicit saves only (a whole-level sweep). The Auto
                // verdicts come from LevelState, so the two shape pools split as
                // PlayerService.EnsureLevelCapacity does.
                var shaders = _gameData.LevelState.ShapeInstances.Shaders;
                var opaqueShapes = new HashSet<ObjectId>();
                foreach (var pair in shaders)
                    if (pair.Value)
                        opaqueShapes.Add(pair.Key);

                level.Hints.Limits = LevelCapacityUtils.GetPeakUsage(level,
                    shape => opaqueShapes.Contains(shape.ObjectId));

                // Per-font character sets: advisory and a whole-level sweep like the above; gen_font_cache
                // rebuilds on demand.
                FontCharacterService.Apply(level.Hints, level.Game);

                // Into the LIVE meta, so autosave and SaveMetaAs carry the last measurement forward.
                var watch = Stopwatch.StartNew();
                _gameData.MetaInfo.Meta.LevelDemand =
                    _demandAnalyzer.Analyze(level, ref _gameData.LevelState, _gameData.PlayerTime);
                BHLogger.Log<EditorService>($"Level demand measured in {watch.Elapsed.TotalMilliseconds:F1} ms");
            }

            // A fresh copy per save: refilling a retained snapshot with Pull allocates 80-95 % of Copy and is
            // no faster, and it would hold a second level graph for the session
            // (Docs/Issues/LOADING_HISTORY.md).
            var snapshot = level.Copy();
            var meta = _gameData.MetaInfo.Meta.Copy();

            // A protected level is written back protected, from the passphrase this session already
            // holds - which is the whole reason the cache exists: without it autosave would stop
            // being something that happens on its own.
            var passphrase = _gameData.MetaInfo.LevelProtected
                ? _protection.Get(_gameData.MetaInfo.Meta.LevelId)
                : null;

            request = new SaveRequest(snapshot, meta, _gameData.MetaInfo.LevelDirectory,
                _gameData.MetaInfo.LevelFormat, _gameData.MetaInfo.MetaFormat, passphrase);
            return true;
        }

        // Below the frozen window, reading the snapshot alone. A null payload means "serialize here";
        // autosave passes its own.
        private async UniTask WriteCaptured(SaveRequest request, byte[] payload, bool quiet,
            CancellationToken token)
        {
            var snapshot = request.Snapshot;
            var meta = request.Meta;
            var levelDirectory = request.LevelDirectory;
            var levelFormat = request.LevelFormat;
            var passphrase = request.Passphrase;

            DenormaliseDuration(meta, snapshot.Settings.FrameDuration, snapshot.Settings.Fps);

            _levelLoader.ValidateLevelDirectory(levelDirectory);
            await BackupBeforeOverwritingADegradedLevel(levelDirectory, levelFormat, passphrase, token);
            await _levelLoader.SaveMetaInfo(levelDirectory, meta, request.MetaFormat, token);

            if (payload == null)
                await _levelLoader.SaveLevelProtected(levelDirectory, snapshot, levelFormat, passphrase,
                    token);
            else
                await _levelLoader.SaveLevelPayload(levelDirectory, payload, levelFormat, passphrase,
                    token);

            // Reset HERE, not at the button: six different presses reach a save, and LevelDirtyService
            // (cleared on LevelSaved) must not disagree with OperationBuffer about which one was used.
            _operationBuffer.ResetDirty();

            // What the level browser orders by is level.json's own write time, and the open level is
            // served out of LevelsCache rather than re-scanned - so the one place that writes the
            // file is the one place that can move the number describing it.
            _gameData.SetMeta(_gameData.MetaInfo.WithModifiedUtc(DateTime.UtcNow));

            _levelSaved.OnNext(!quiet);
            // Quiet only silences THIS line. The findings report below still speaks: it is about the
            // level's own validation rather than about the save, and an autosave is exactly when an
            // author is not looking for it and most needs it said.
            if (!quiet) _logger.InfoKey("editor_level_saved");

            await ReportFindings(snapshot, meta, token);
        }

        // Backup of the FILE, read back off disk: the only copy still holding what this build could not
        // understand. Best effort (never blocks the save) but LOUD: a silent failure leaves a believed copy
        // that does not exist.
        private async UniTask BackupBeforeOverwritingADegradedLevel(DirectoryInfo levelDirectory,
            SerializationType levelFormat, char[] passphrase, CancellationToken token)
        {
            if (!_degraded.TryTakeBackupDebt()) return;

            try
            {
                var maxFiles = _gameData.Settings.GameEditor.Savings.MaxAutosaveFiles;
                var onDisk = await _levelLoader.LoadLevelProtected(levelDirectory, passphrase, token,
                    LevelValidation.Skip);

                if (!onDisk.IsOk) return;

                var file = await _backups.SaveBackup(_gameData.MetaInfo.Meta.LevelId, onDisk.Value,
                    levelFormat, maxFiles, DateTime.Now, passphrase, token);

                _logger.InfoKey("editor_level_degraded-backup", file.Name);
            }
            catch (Exception exception)
            {
                BHLogger.LogError<EditorService>(exception.ToString());
                _logger.ErrorKey("editor_level_backup-failed");
            }
        }

        // Explicit save and level creation only (autosave and backup never): validates the SNAPSHOT, after
        // the write, off the main thread. Reports, never repairs; behind LogRuleFindings, checked BEFORE the
        // walk; both roots, as the Rules tab does. Why each: Docs/Editor/SAVING_AND_DIRTY_STATE.md
        private async UniTask ReportFindings(Level snapshot, LevelMeta meta, CancellationToken token)
        {
            if (!_gameData.Settings.GameEditor.Interface.LogRuleFindings) return;

            var report = await UniTask.RunOnThreadPool(() =>
            {
                var level = _validation.Validate(snapshot);
                var metaReport = _validation.Validate(meta);
                return (count: level.Count + metaReport.Count,
                    errors: level.HasErrors || metaReport.HasErrors);
            }, cancellationToken: token);

            if (report.count == 0) return;

            // Severity decides the line's own colour, which is only worth anything now that rules
            // actually differ: 36 of them are Error, 8 Warning, 1 Advice.
            if (report.errors) _logger.WarnKey(SaveFindingsKey, report.count);
            else _logger.InfoKey(SaveFindingsKey, report.count);
        }

        // A format change is a FILE operation only: the model in memory is already what is written. Don't
        // reopen the level here.

        /// <summary> Rewrites level.* in another format and points MetaInfo at it. </summary>
        public async UniTask SaveLevelAs(SerializationType format, CancellationToken token = new())
        {
            if (!_busy.TryEnter(out var slot)) return;
            using var _ = slot;

            if (!_playData.levelInitialized) return;

            _gameData.AssertLevel();
            _gameData.AssertMeta();

            var levelDirectory = _gameData.MetaInfo.LevelDirectory;
            _levelLoader.ValidateLevelDirectory(levelDirectory);
            await _levelLoader.SaveLevel(levelDirectory, _gameData.Level, format, token);
            _gameData.SetMeta(_gameData.MetaInfo.WithLevelFormat(format));

            _logger.InfoKey("editor_level_file-saved", SerializationModeUtils.GetDisplayName(format));
        }

        // The browser reads metadata only, so every path that writes one denormalises the length in. A COUNT
        // of frames: ToSecondsCount, not ToTime (the instant the LAST frame begins, one frame short).

        // PUBLIC: the one derivation (this file and LevelDurationSyncService); two spellings of one division
        // made file and memory disagree.

        /// <summary> Writes the level's measured length into the metadata about to be saved. </summary>
        public static void DenormaliseDuration(LevelMeta meta, int frameDuration, int framerate)
        {
            meta.LevelDuration = FrameUtils.ToSecondsCount(frameDuration, framerate);
        }

        /// <summary> Rewrites metadata.* in another format and points MetaInfo at it. </summary>
        public async UniTask SaveMetaAs(SerializationType format, CancellationToken token = new())
        {
            if (!_busy.TryEnter(out var slot)) return;
            using var _ = slot;

            if (!_playData.levelInitialized) return;

            _gameData.AssertMeta();

            var levelDirectory = _gameData.MetaInfo.LevelDirectory;
            _levelLoader.ValidateLevelDirectory(levelDirectory);

            // Re-measured here too, not only in Save: this path writes whatever the in-memory meta
            // happens to hold, and the length in it was last measured by some earlier save. A meta
            // rewritten on its own would otherwise carry a stale one forward forever.
            var settings = _gameData.Level.Settings;
            DenormaliseDuration(_gameData.MetaInfo.Meta, settings.FrameDuration, settings.Fps);

            await _levelLoader.SaveMetaInfo(levelDirectory, _gameData.MetaInfo.Meta, format, token);
            _gameData.SetMeta(_gameData.MetaInfo.WithMetaFormat(format));

            _logger.InfoKey("editor_level_meta-saved", SerializationModeUtils.GetDisplayName(format));
        }

        public async UniTask Delete()
        {
            if (!_busy.TryEnter(out var slot)) return;
            using var _ = slot;

            // Unlike a save, this DOES cover the screen: the level behind it is being disposed, so
            // every panel is about to be pointed at nothing.
            using var session = _loading.Begin(LoadingStage.Deleting);

            _gameData.AssertLevel();
            _gameData.AssertMeta();

            var levelDirectory = _gameData.MetaInfo.LevelDirectory;
            var levelId = _gameData.MetaInfo.Meta.LevelId;
            DisposeLevel();
            await _levelLoader.DeleteLevel(levelDirectory);
            _cloud.RecordDeletion(levelId);

            HasOpenLevel = false;
            _levelDeleted.OnNext(Unit.Default);
            _logger.InfoKey("editor_level_deleted");
        }
    }
}