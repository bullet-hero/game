using System;
using System.Collections.Generic;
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
using BH.Services.Shared;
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

        // WHAT THESE TWO SAY IS "the file on disk and the model in memory just agreed", and that is
        // the only thing a listener can act on - neither carries the level, since every listener
        // already has `GameData`. `AutosaveService` is the first one: a backup exists to cover edits
        // nothing else has, so both a fresh level and a manual save reset its clock.
        private readonly Subject<Unit> _levelOpened = new();
        private readonly Subject<bool> _levelSaved = new();
        private readonly Subject<Unit> _levelCreated = new();
        private readonly Subject<Unit> _levelDeleted = new();

        /// <summary> Fires once a level has been loaded or created and is fully in memory. </summary>
        public IObservable<Unit> LevelOpened => _levelOpened;

        // THE PAYLOAD IS WHETHER THE SAVE ANNOUNCED ITSELF, which is the one thing a quiet save and
        // a manual one differ in - and the only reason it is carried at all is that a listener may
        // be a SOUND. An autosave fires this channel exactly as `Ctrl+S` does, so a subscriber that
        // cannot tell them apart played the save clip every few minutes at a moment nobody asked
        // for anything. Everything that merely reacts to "the file and the model agree" (the dirty
        // flag, the autosave clock, the counter) ignores it and is right to.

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
            LevelProtectionService protection, LowMemoryService lowMemory)
        {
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

        // WHAT THE EDITOR GIVES BACK WHEN THE OS ASKS. Root owns the warning and the engine-level
        // sweep; what only this layer knows is which of the things it holds can go without the author
        // losing anything - see OperationGraph.DropAbandonedBranches. The level model, the open
        // LevelState and the live undo line are all work in progress and stay.
        private readonly LowMemoryService _lowMemory;

        /// <summary> Why the last level load ended the way it did. A view asks this to tell a
        /// declined passphrase apart from a damaged file. </summary>
        public ProtectedLoadResult LastLoadResult { get; private set; } = ProtectedLoadResult.Ok;

        // WHETHER A LEVEL IS OPEN IN THIS SESSION, which GameData cannot answer. Nothing clears
        // MetaInfo or Level on the way out of the editor, so both survive a scope switch: an author
        // who leaves to the menu and comes back finds the previous session's level still described
        // there, and every rule phrased as "is this the open one" answers yes for a level nothing
        // has loaded. This flag is the session's own answer instead - false until this session opens
        // or creates one, seeded true only for the Play round trip, which genuinely does come back
        // with the level still in memory.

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

        // ADDING, CHANGING AND REMOVING PROTECTION ARE ONE OPERATION, and it is a FILE operation:
        // the model in memory is already what gets written, so there is no reload, no resimulation
        // and no undo entry - exactly the reasoning SaveLevelAs/SaveMetaAs are built on. What makes
        // it more than a save is the two things that have to move with it: the session's cached
        // passphrase, or the next autosave writes a file nobody can open, and MetaInfo's own flag,
        // or the save after that writes the level back out in the clear.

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

                    // Prefab Mode is a SESSION, and the session ends here - its stack lives in
                    // PrefabModeService and comes back empty, while GameData's pair would go on
                    // naming a template nothing has open. Selection is a no-op while ActivePrefabId
                    // is set, so leaving it would hand the next session an editor that cannot select
                    // anything and says nothing about why.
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

        // Logged rather than announced, deliberately: a toast is an interruption, and the author has
        // lost nothing they could reach - the History tab already reports DroppedBranches, which this
        // feeds like any other eviction. Telling someone about it while the OS is about to kill the
        // process is noise at the worst possible moment.
        private void OnLowMemory()
        {
            var dropped = _operationBuffer.Graph.DropAbandonedBranches();
            BHLogger.Log<EditorService>($"Low memory: dropped {dropped} abandoned history branches");
        }

        public void Dispose()
        {
            _disposables.Dispose();
        }

        // WHAT HAPPENS AT THE END OF THE RANGE IS NOT DECIDED HERE, and this used to hold a second
        // answer to it. PlayerService.ApplyLoop runs immediately before the event this subscribes to
        // and already owns that edge: EditorPanelsService keeps a loop range live at all times - the
        // selected object's span on the Local timeline, the whole level otherwise - and ApplyLoop
        // either wraps inside it or parks on its last frame and pauses, following the author's own
        // GameEditorSettings.Timeline.GlobalLoop/LocalLoop. A branch here clamping the same edge to
        // zero could only ever disagree with that, and while the player is running it was already
        // unreachable, since both trigger on the same threshold and ApplyLoop gets there first.
        //
        // WHAT IS LEFT IS THE FLOOR, which nothing above owns: time can be driven below zero by a
        // scrub or by a negative speed, and no loop range starts before the timeline does.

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

        // A CANCEL WHERE ABANDONING IS SAFE, AND NOWHERE ELSE. Every entry point below already opens
        // a loading session and already takes a `CancellationToken` nobody ever passed - so what was
        // missing was a source to cancel and a way for the player to reach it. This pairs the two:
        // the session carries the offer, and the token it hands back is what the work runs under.
        //
        // ONLY THE READING PATHS GET ONE. Opening a level and restoring a backup both END in a load,
        // and a load abandoned half way leaves the editor with no level open - a state it already
        // has, and starts in. Creating a level and deleting one WRITE FILES: stopping either in the
        // middle leaves a folder that is neither the old thing nor the new one, which is worse than
        // the wait it would save. `Save` is not here at all for its own reason - it deliberately
        // raises no loading screen (see SaveInternal), so there is no surface to put a button on.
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

        // EVERY ENTRY POINT BELOW TAKES THE BUSY SLOT FIRST, and the gate has to be here rather than
        // only on the buttons that reach these: `ShortcutId.EditorSave` (Ctrl+S) and the command
        // palette both call straight through, and two concurrent `File.WriteAllBytesAsync` calls
        // against one path is what that used to mean. A refused call returns silently - the author
        // pressed the same thing twice, they did not ask for a second save.

        public async UniTask LoadLevelAsync(LevelMetaInfo info, CancellationToken token = new())
        {
            if (!_busy.TryEnter(out var slot)) return;
            using var _ = slot;

            // Loading covers the whole editor rather than greying one button: the screen behind it is
            // about to be pointed at a different level, so nothing on it is answerable meanwhile.
            using var session = BeginCancellable(LoadingStage.Reading, token);

            // Abandoning this leaves no level open, which is exactly where the editor starts - so
            // the cancel needs no unwinding, only the report that says what happened.
            var cancelled = await LoadLevelInternal(info, session.Token).SuppressCancellationThrow();
            if (cancelled) _logger.WarnKey("editor_level_load-cancelled");
        }

        // RESTORING IS A FILE OPERATION FOLLOWED BY AN ORDINARY LOAD, and the two have to happen
        // under ONE slot: between overwriting `level.*` and reading it back, the level in memory and
        // the level on disk are different documents, and a save landing in that window would write
        // the old one straight back over the restored file.
        //
        // The metadata is deliberately untouched - a backup carries the level alone (see
        // `LevelBackupService`), so the title, the logo and the audio the level references are the
        // ones it already had. `LoadLevelInternal` re-resolves the FORMAT from disk, which is what
        // makes restoring a bson backup into a json level correct without anything being told.
        //
        // The author's unsaved edits are lost, which is what the confirmation in front of this is
        // for; what was on DISK is not, since the restore backs it up first.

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
            if (_playData.levelInitialized)
                DisposeLevel();

            // Whatever this session was told, if anything. Asking is the level BROWSER's job and
            // happens before the scope switch, so by the time a load runs the answer is either
            // cached or the author declined - and a load that cannot open the file has to say so
            // rather than leave an empty editor looking like a corrupt level.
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
            ReportSubstitutions();
            ReportPlacements();

            _gameData.SetMeta(info.WithLevelFormat(loaded.Format).WithLevelProtection(loaded.WasProtected));
            _gameData.SetPlayerInfo(LevelPlayerInfo.Default);
            _gameData.SetLevel(loaded.Value);

            // Resources and Building are reported by InitLevel itself - see its header.
            await _playerService.InitLevel(token);

            HasOpenLevel = true;
            _levelOpened.OnNext(Unit.Default);
        }

        // THE AUTHOR IS TOLD IN THE CONSOLE THEY ALREADY HAVE OPEN. Core has logged the same
        // findings through BHLogger by now, capped the same way; this is the half a person reading
        // the editor sees, and it is deliberately ONE line rather than one per substitution - a
        // single unknown tag in a level is one finding per value that carried it.
        private void ReportSubstitutions()
        {
            var substitutions = _levelLoader.LastSubstitutions;

            _degraded.OnLevelOpened(substitutions.Count > 0);

            if (!_degraded.OpenedDegraded) return;
            _logger.WarnKey("editor_level_degraded", substitutions.Count);
        }

        // A SEPARATE LINE FROM THE DEGRADED ONE, because it is a separate cause with a separate fix.
        // A substitution means the file came from another build; a placement finding means this
        // build could not rebuild a prefab's content from what the file says - a template the level
        // no longer holds, a placement carrying no id table, a chain too deep to compose. Both end
        // in "part of the level is missing", and folding them together would tell an author to look
        // for a version problem that is not there.
        //
        // It does NOT feed DegradedSavePolicy: that policy backs the file up before overwriting a
        // level that lost something on the way IN, and a placement finding is authored data the
        // editor can see and repair rather than data the reader could not carry.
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

            if (_playData.levelInitialized)
                DisposeLevel();

            // A created level came from this build, so nothing was substituted reading it - and a
            // level created while a degraded one was open must not inherit its mark.
            _degraded.OnLevelCreated();

            var newDirectory = PathUtils.GetLevelDirectoryInfo(meta.LevelId);
            // Stamped as written NOW, since the two documents are about to be: a created level with
            // the default date would open the browser sorted to the very bottom of the newest-first
            // list, which is the one place it certainly does not belong.
            var metaInfo = new LevelMetaInfo(newDirectory, meta, levelFormat, metaFormat,
                modifiedUtc: DateTime.UtcNow);

            _gameData.SetMeta(metaInfo);
            _gameData.SetPlayerInfo(LevelPlayerInfo.Default);
            _gameData.SetLevel(level);

            await _playerService.InitLevel(token);

            // A CREATED LEVEL IS ON DISK BEFORE THE AUTHOR TOUCHES IT. Until it is, the level folder
            // is whatever the generator left there - for an import that is a song and a cover with no
            // level.* or meta.* beside them, which is exactly the shape the loader reads as an
            // invalid directory, and for a blank preset it is a folder that does not exist at all.
            // So the resources are already committed while the document that references them is not,
            // and anything short of a clean exit through Save (a crash, a scope switch, a close
            // without saving) leaves that half behind for the level browser to trip over.
            //
            // Save runs LAST rather than before InitLevel because it needs the built LevelState: the
            // capacity and font hints it refreshes are read off it, not off the model.
            //
            // The UNGATED half, because this call already holds the slot - the public `Save` would
            // refuse itself here, which is exactly the shape a re-entrancy guard has to avoid.
            HasOpenLevel = true;
            _levelCreated.OnNext(Unit.Default);
            _levelOpened.OnNext(Unit.Default);

            _loading.Report(LoadingStage.Saving);
            await SaveInternal(token);
        }

        // THE MANAGED HALF WAS MISSING, AND IT IS THE BIGGER ONE. PlayerService.DisposeLevel tears
        // down LevelState - the native side - while `GameData.Level` went on holding the whole SDK
        // model: every RectObject with its seven keyframe lists, which on a heavy level is the
        // largest single managed allocation in the process. Nothing read it afterwards (ValidLevel
        // is the guard every consumer already takes), so it was residue rather than state, and it
        // survived until the NEXT open happened to overwrite the reference.
        //
        // The Editor to Game round trip does NOT come through here - it calls
        // PlayerService.DisposeLevel directly and keeps the model on purpose, which is the whole
        // point of the fast path. See GameData.IsEditorRoundTrip.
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

        // THE AUTOSAVE'S HALF OF A SAVE, and the only thing it does differently is keep quiet:
        // AutosaveService reports the save and the backup it takes beside it as ONE console line, so
        // a second "Level saved" underneath would be one event announced twice - which is exactly
        // what the pair looked like before. Everything else is the ordinary save, slot included:
        // this one DOES write the level's own folder, unlike the backup, so it cannot skip the gate.
        //
        // IT TAKES A SNAPSHOT THE CALLER ALREADY HOLDS, which is what stopped an autosave from
        // costing two of them. AutosaveService needs its own copy for the backup it writes first; it
        // used to hand the LIVE level back to a save that copied it a second time, so a large level
        // paid ~120 ms twice in one frame for two copies of the same state. Now the capture happens
        // once (CaptureSave), and both halves read it.
        //
        // Reports whether it actually ran, because the caller has already cleared its "an edit is
        // owed a copy" flag by the time it gets here: a save the gate refused has to put that flag
        // back, or the edit waits for the next one instead of the next tick.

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

        // SAVING WRITES A SNAPSHOT, NOT THE LIVE LEVEL, and that is what shrinks the freeze from the
        // whole write to the snapshot itself. What actually forced a freeze was never the double press
        // - it was that operations mutate `Level` in place on the main thread while `SerializeEnvelope`
        // walks it on a pool thread, which is a `Collection was modified` or a torn file. Freeze,
        // snapshot, thaw, serialize the snapshot: the author edits through the write.
        //
        // MEASURED on this project's own levels (Core.Tests' SaveCostTests over TestLevels/BotCorpus,
        // Editor Mono, min of three passes), since the whole design rests on the ratio:
        //
        //            level.json     snapshot     serialize     hint sweeps
        //   small         0.9 MB        18 ms         88 ms         (noise)
        //   large        12.3 MB       121 ms        931 ms        8 + 16 ms
        //
        // So the blocked window is the snapshot and nothing else, and both halves scale linearly with
        // the level - the ratio does not move as levels grow.
        //
        // The hint sweeps stay on the LIVE level and inside the freeze, deliberately: computing them
        // on the snapshot instead would leave the model in memory disagreeing with the file it was
        // just written to (the Raw tab reads that model). Awaiting them would be worse still - an edit
        // landing between the sweep and the snapshot writes hints that describe a level that was
        // never saved. An AUTOSAVE skips them (`refreshHints: false`): they are advisory, and a level
        // that is only ever autosaved simply carries the ones its last explicit save computed.
        //
        // Saving does NOT raise the loading screen: the level stays open and unchanged, so covering the
        // editor would take a screen away for an operation that changes nothing on it. The busy slot
        // and the spinner on the button that started it are the whole feedback.
        private async UniTask SaveInternal(CancellationToken token, bool quiet = false)
        {
            if (!TryCaptureSave(refreshHints: true, out var request)) return;

            await WriteCaptured(request, payload: null, quiet, token);
        }

        // WHAT A SAVE FREEZES THE MAIN THREAD FOR, and nothing else may join it: this is the half
        // that reads the LIVE level, so an `await` anywhere in it is a bug - it is what lets an edit
        // land mid-snapshot. Split off `SaveInternal` so that a caller needing the snapshot for
        // something of its own (AutosaveService, which writes a backup out of it) takes ONE rather
        // than handing the live level back for a second one.

        // EVERYTHING A WRITE READS, TAKEN AT ONE INSTANT. It is a struct of values rather than a
        // reference to `GameData` on purpose: a load, a delete or a format change repoints that
        // underneath a write in flight, and the whole point of the capture is that the write reads
        // the frozen answer to every question, not just to "which level".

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
                // Refresh the advisory per-frame capacity measurement (see LevelHints.Limits). An
                // explicit save is the only place it's recomputed - it's a whole-level sweep, and a
                // stale hint costs nothing worse than one reallocation at load time. The Auto
                // verdicts come from LevelState rather than being re-derived, so the hint splits the
                // two shape pools the same way the running player does (see
                // PlayerService.EnsureLevelCapacity).
                var shaders = _gameData.LevelState.ShapeInstances.Shaders;
                var opaqueShapes = new HashSet<ObjectId>();
                foreach (var pair in shaders)
                    if (pair.Value)
                        opaqueShapes.Add(pair.Key);

                level.Hints.Limits = LevelCapacityUtils.GetPeakUsage(level,
                    shape => opaqueShapes.Contains(shape.ObjectId));

                // Same deal for the per-font character sets (see LevelHints.FontCharacters): also
                // advisory, also a whole-level sweep, and also pointless to recompute on every
                // keystroke - a set that lags the text by one save costs an unwarmed glyph, nothing
                // more. The gen_font_cache generator is the on-demand rebuild for a level that
                // arrived from elsewhere; this is what keeps the author's own levels current without
                // them asking.
                FontCharacterService.Apply(level.Hints, level.Game);
            }

            // A FRESH COPY PER SAVE, and the alternative was measured rather than assumed. Keeping
            // one snapshot for the session and refilling it with `Update`/`Pull` should allocate
            // less; measured over TestLevels/BotCorpus it does not. `GameLevel.Pull` DOES merge
            // `Objects` in place (ModelUtils.PullDictionary), but the collections under each object
            // are still copied wholesale, so `Pull` allocates 80-95 % of what `Copy` does (volcano:
            // 22.5 MB against 28.1) and is no faster. A retained buffer would hold a second full
            // level graph for the whole session - the very cost that ruled out keeping a live shadow
            // copy - and buy nothing back. A per-save copy is garbage the moment the write ends.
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

        // Everything below the frozen window, reading the snapshot alone. `payload` is the level
        // already serialized: null means "serialize it here", which is what every caller but the
        // autosave does - that one has written those same bytes into `backups/` first and must not
        // walk the model a second time to write them again.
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

            // RESET HERE RATHER THAN AT THE BUTTON, because six different presses reach a save and
            // only one of them used to do this. `LevelDirtyService` clears on `LevelSaved` while
            // `OperationBuffer` was cleared by `EditorView.OnSaveClicked` alone, so a save started
            // from Quit, Play, a format change or the unsaved-changes modal left the two flags
            // disagreeing - one saying the level is clean, the other still marking the node.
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

        // The backup is of the FILE, not of the snapshot about to be written - so it reads the
        // level back off disk rather than serializing what is in memory, which is the only copy that
        // still holds what this build could not understand. It is best effort: a backup that fails
        // must not take the save with it, because refusing to save is the one thing this policy does
        // not do. It fails loudly, though - a silent one would leave the author believing they have
        // a copy they do not.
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

        // VALIDATION ON AN EXPLICIT SAVE, AND NOWHERE ELSE ON THIS PATH. Until now nothing checked a
        // level on its way to disk: an author could open a level the Rules tab would light up over,
        // save it, ship it, and never be told. The tab is manual and nobody opens a tab to be told
        // there is nothing to see.
        //
        // Four things about the shape of this:
        //
        // - IT VALIDATES THE SNAPSHOT, not the live level. The snapshot is exactly what was written,
        //   and it is the one copy nothing can edit underneath the walk - which the live level
        //   emphatically is not, since the author keeps editing through the write.
        // - IT RUNS AFTER THE WRITE AND OFF THE MAIN THREAD. It costs ~850 ms on this project's
        //   largest level; the save is already finished and the file already on disk, so the only
        //   thing this delays is a line in the console.
        // - AUTOSAVE AND BACKUP DO NOT DO THIS, deliberately. They exist to be cheap and to happen
        //   without the author noticing, and a warning nobody asked for on a timer is noise -
        //   AutosaveService takes its own snapshot and never reaches here.
        // - LEVEL CREATION DOES, and that is worth having rather than an accident to gate off: the
        //   only save this path runs that nobody pressed is the one committing a freshly created
        //   level, and a created level is usually an IMPORTED one. An imported level arriving with
        //   findings is exactly the case where nobody would otherwise look.
        // - IT REPORTS AND NEVER REPAIRS. What to do about findings is the author's, exactly as
        //   ValidationFacade's own header says - and a save is the worst possible moment to change
        //   the thing being saved.
        // - THE AUTHOR HAS TO ASK FOR IT (GameEditor.Interface.LogRuleFindings, off by default), and
        //   the switch is checked BEFORE the walk rather than in front of the line it writes - that
        //   walk is ~850 ms of thread-pool time for a report nobody is going to read. One line is
        //   also the whole of what there is to gate: the console row, the notification over the
        //   screen and its sound are three readers of the same UserLogger entry.
        //
        // Both roots, because the Rules tab analyses both: reporting a count here that disagreed
        // with the count there would be worse than reporting nothing.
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

        // Converting an already-created level to another format is a FILE operation and nothing else:
        // the model in memory is already what has to be written, so there is no reload, no
        // resimulation, no selection or undo-stack reset - only which serializer writes it and the one
        // format field MetaInfo carries for the next ordinary Save. FileLoaderService.SaveEnvelope
        // removes the file the old format left behind, so the pair (directory, base name) still names
        // exactly one file afterwards. Don't "helpfully" reopen the level here for consistency.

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

        // THE BROWSER CANNOT MEASURE THIS ITSELF. It reads metadata for every level in a folder and
        // never opens level.json - reading a length from there would be hundreds of files parsed to
        // draw one filter chip. So the length is denormalised into metadata by every path that
        // writes one, which are the only moments both halves are in hand.
        //
        // It is a COUNT of frames, so it converts with ToSecondsCount and not with ToTime: a level
        // of 600 frames at 60 fps lasts ten seconds, while the frame->time function would answer
        // with the instant its LAST frame begins, one frame short.

        // PUBLIC because it is the one derivation and there are now two callers: this file, which
        // writes it into the copy a save serializes, and LevelDurationSyncService, which mirrors it
        // into the meta the session holds on every edit. Two spellings of one division is how the
        // file and memory disagreed in the first place.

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
            DisposeLevel();
            await _levelLoader.DeleteLevel(levelDirectory);

            HasOpenLevel = false;
            _levelDeleted.OnNext(Unit.Default);
            _logger.InfoKey("editor_level_deleted");
        }
    }
}