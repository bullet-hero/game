using System;
using BH.Core.Services;
using BH.GameEditor.Services;
using BH.SDK.Models;
using BH.SDK.Models.Primitives;
using BH.SDK.Serialization.Serializers;
using BH.Services.Root.Models;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.Progress;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using UniRx;
using UnityEngine;
using VContainer.Unity;

namespace BH.Services.GameEditor.Services
{
    // THE TIMER RUNS ONLY WHILE THERE IS SOMETHING TO SAVE. An author who leaves the editor open
    // overnight writes nothing; one who moves a single object gets a copy `AutosaveRate` seconds
    // later. Counting unconditionally and skipping the write when nothing changed would be the same
    // number of files but a worse promise - the delay between an edit and its copy would depend on
    // where in the cycle the edit landed, which is exactly what the author cannot see.
    //
    // WHAT MARKS IT DIRTY is `OperationBuffer.BufferUpdated`, the same signal the unsaved-changes
    // indicator is built on - so "the editor thinks there are unsaved edits" and "a backup is owed"
    // can never disagree. An edit that reaches the level without going through an operation is
    // therefore invisible here, and that is a bug in the edit rather than a case to special-case.
    //
    // AN AUTOSAVE IS A SAVE AND A COPY, in that order, reported as ONE line. It was a copy alone,
    // which is the shape the name never promised: an author who left the editor running had every
    // edit in `backups/` and none of them in the level's own folder - the file they open, the file
    // the browser lists, the file a crash leaves behind. The copy is still taken and is still the
    // point of the rotation; the save beside it is what makes the feature mean what it says.
    //
    // THE BACKUP DOES NOT TAKE THE BUSY SLOT AND THE SAVE DOES, and the split is what each one
    // touches: the copy goes to `backups/` and can collide with nothing, while the save writes the
    // level's own folder like `Ctrl+S` and must not race one. So this service still holds no slot of
    // its own - it only WAITS for a free one before starting, since a load or a delete repoints the
    // level underneath it - and `EditorService.SaveQuietly` takes the slot for the half that needs
    // it. Greying the toolbar for the ten seconds a large level takes to serialize, unasked and on a
    // timer, is what the waiting avoids; the save's own window is the same one a manual save has.
    //
    // The snapshot is taken the same way `EditorService.SaveInternal` takes one, and for the same
    // reason (operations mutate `Level` in place on the main thread while the serializer walks it on
    // a pool thread). What it deliberately does NOT do is refresh the capacity and font hints: those
    // are advisory, they cost ~34 ms on a large level, and a backup is read by a human deciding to
    // restore it, never by the loader's fast path.
    public class AutosaveService : IInitializable, ITickable, IDisposable
    {
        // Mirrors `[RuleMinValue(1f)]` on `AutosaveRate`. A settings file edited by hand can carry
        // anything, and a rate of zero would mean a copy per frame.
        private const float MinRate = 1f;

        private readonly GameData _gameData;
        private readonly PlayData _playData;
        private readonly OperationBuffer _operationBuffer;
        private readonly EditorService _editorService;
        private readonly LevelBackupService _backup;
        private readonly LevelProtectionService _protection;
        private readonly BusyGateService _busy;
        private readonly UserLogger _logger;

        private readonly Subject<Unit> _autosaved = new();

        // Fires only for a backup that actually reached the disk. A failed write is logged and
        // swallowed on purpose (a full disk must not take the session down), and counting one would
        // make the number a count of attempts rather than of copies the author actually has.

        /// <summary> Fires after an autosave has been written. </summary>
        public IObservable<Unit> Autosaved => _autosaved;

        private readonly CompositeDisposable _disposables = new(3);

        private float _elapsed;
        private bool _changed;
        private bool _writing;

        public AutosaveService(GameData gameData, PlayData playData, OperationBuffer operationBuffer,
            EditorService editorService, LevelBackupService backup, LevelProtectionService protection,
            BusyGateService busy, UserLogger logger)
        {
            _gameData = gameData;
            _playData = playData;
            _operationBuffer = operationBuffer;
            _editorService = editorService;
            _backup = backup;
            _protection = protection;
            _busy = busy;
            _logger = logger;
        }

        public void Initialize()
        {
            _operationBuffer.BufferUpdated.Subscribe(OnBufferUpdated).AddTo(_disposables);

            // Both of these mean the file on disk now matches the model, so nothing is owed a copy -
            // and `LevelOpened` has to be one of them: opening a level clears the operation buffer,
            // which raises `BufferUpdated` like any other edit would.
            _editorService.LevelOpened.Subscribe(OnLevelSettled).AddTo(_disposables);
            _editorService.LevelSaved.Subscribe(OnLevelSettled).AddTo(_disposables);
        }

        public void Dispose()
        {
            _disposables.Dispose();
            _autosaved.Dispose();
        }

        private void OnBufferUpdated(Unit _)
        {
            _changed = true;
        }

        private void OnLevelSettled(Unit _)
        {
            _changed = false;
            _elapsed = 0f;
        }

        public void Tick()
        {
            var settings = _gameData.Settings.GameEditor.Savings;

            if (!settings.Autosave || !_changed || !_playData.levelInitialized)
            {
                _elapsed = 0f;
                return;
            }

            _elapsed += Time.unscaledDeltaTime;
            if (_elapsed < Mathf.Max(settings.AutosaveRate, MinRate)) return;

            // Neither of these resets the clock: the moment is still owed, it is only a bad moment.
            // The next frame that is not busy takes it.
            if (_writing || _busy.IsBusy) return;

            Write(settings.MaxAutosaveFiles);
        }

        private void Write(int maxFiles)
        {
            if (_gameData.MetaInfo.IsNotValid() || _gameData.Level == null) return;

            // ---- Main thread, nothing awaited. See the header: an `await` here is a torn copy.
            var snapshot = _gameData.Level.Copy();
            var levelId = _gameData.MetaInfo.Meta.LevelId;
            var format = _gameData.MetaInfo.LevelFormat;

            // A BACKUP OF A PROTECTED LEVEL IS PROTECTED. Read inside the frozen window like
            // everything else the write needs, so a level whose protection changes mid-write is
            // backed up as it was when the snapshot was taken rather than as a mixture. Null when the
            // level carries no password, which is what an ordinary level does.
            var passphrase = _gameData.MetaInfo.LevelProtected ? _protection.Get(levelId) : null;

            // Cleared at the SNAPSHOT rather than after the write, so an edit landing during the write
            // is owed a copy of its own instead of being swallowed by the one already in flight.
            _changed = false;
            _elapsed = 0f;
            _writing = true;
            // ---- End of the frozen window.

            WriteAsync(levelId, snapshot, format, maxFiles, passphrase).Forget();
        }

        // NO CANCELLATION TOKEN, deliberately: a half-written backup is worse than a late one, and
        // cancelling `File.WriteAllBytesAsync` is exactly how a truncated file happens. The work it
        // holds onto is a snapshot nothing else can reach, so letting it finish after the editor
        // closes costs one pool thread and nothing else.
        private async UniTaskVoid WriteAsync(LevelId levelId, Level snapshot, SerializationType format,
            int maxFiles, char[] passphrase)
        {
            try
            {
                var file = await _backup.SaveBackup(levelId, snapshot, format, maxFiles, DateTime.Now,
                    passphrase);

                // THE COPY FIRST, THE SAVE SECOND, and the order is the recovery story: the backup is
                // of the state BEFORE this save overwrote the file, which is the copy an author
                // reaches for when the save is what they regret.
                //
                // A refused slot puts the debt back rather than swallowing it. `Write` cleared
                // `_changed` at the snapshot so an edit landing mid-write is owed a copy of its own;
                // a save the gate turned away has to be owed one too, or the edit waits for the next
                // EDIT instead of the next tick.
                if (!await _editorService.SaveQuietly()) _changed = true;

                // ONE LINE FOR THE PAIR. Two - a "backed up" and a "saved" - said one thing twice
                // and, on a timer, filled the console with it; `SaveQuietly` is what keeps the
                // second one out.
                _logger.InfoKey("editor_level_autosaved", file.Name);
                _autosaved.OnNext(Unit.Default);
            }
            // A backup that cannot be written must never take the session with it - a full disk, a
            // read-only folder or a locked file are all ordinary, and the level in memory is fine.
            catch (Exception e)
            {
                BHLogger.LogError($"Autosave failed ({e})", null, nameof(AutosaveService));
                _logger.ErrorKey("editor_level_autosave-failed");
            }
            finally
            {
                _writing = false;
            }
        }
    }
}