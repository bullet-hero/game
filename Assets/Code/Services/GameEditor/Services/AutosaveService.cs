using System;
using BH.Core.Services;
using BH.GameEditor.Services;
using BH.SDK.Models;
using BH.SDK.Models.Primitives;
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
    // Policy only: the timer runs only while dirty (BufferUpdated); ONE capture and ONE serialization serve
    // the backup and the save. The backup takes no busy slot, the save does: SAVING_AND_DIRTY_STATE.md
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
        private readonly BusyGateService _busy;
        private readonly LaunchArgsService _launchArgs;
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
            EditorService editorService, LevelBackupService backup,
            BusyGateService busy, LaunchArgsService launchArgs, UserLogger logger)
        {
            _gameData = gameData;
            _playData = playData;
            _operationBuffer = operationBuffer;
            _editorService = editorService;
            _backup = backup;
            _busy = busy;
            _launchArgs = launchArgs;
            _logger = logger;
        }

        public void Initialize()
        {
            _operationBuffer.BufferUpdated.Subscribe(OnBufferUpdated).AddTo(_disposables);

            // Both of these mean the file on disk now matches the model, so nothing is owed a copy -
            // and `LevelOpened` has to be one of them: opening a level clears the operation buffer,
            // which raises `BufferUpdated` like any other edit would.
            _editorService.LevelOpened.Subscribe(OnLevelSettled).AddTo(_disposables);
            // The payload says whether that save announced itself, which only a sound cares about -
            // a copy is owed by the same amount either way, including for the one this service
            // started itself.
            _editorService.LevelSaved.Subscribe(_ => OnLevelSettled(Unit.Default)).AddTo(_disposables);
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

            // `--autosave on|off` overrides the setting and never writes it back: it holds for this process
            // only.
            if (!(_launchArgs.Args.Autosave ?? settings.Autosave) ||
                !_changed || !_playData.levelInitialized)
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

            // Main thread, nothing awaited: an `await` before the capture is a torn copy.
            // `refreshHints: false`: the capacity and glyph sweeps are advisory, the next explicit save runs
            // them.
            if (!_editorService.TryCaptureSave(refreshHints: false, out var request)) return;

            var levelId = _gameData.MetaInfo.Meta.LevelId;

            // Cleared at the SNAPSHOT rather than after the write, so an edit landing during the write
            // is owed a copy of its own instead of being swallowed by the one already in flight.
            _changed = false;
            _elapsed = 0f;
            _writing = true;
            // ---- End of the frozen window.

            WriteAsync(levelId, request, maxFiles).Forget();
        }

        // No cancellation token: cancelling File.WriteAllBytesAsync is how a truncated backup happens.
        private async UniTaskVoid WriteAsync(LevelId levelId, EditorService.SaveRequest request, int maxFiles)
        {
            try
            {
                // Encryption stays per file: a passphrase binds the plaintext to the name it is written
                // under.
                var payload = await _editorService.SerializeCaptured(request);

                var file = await _backup.SaveBackup(levelId, payload, request.LevelFormat, maxFiles,
                    DateTime.Now, request.Passphrase);

                // Copy first, save second: the backup holds the state BEFORE this save overwrote the file.
                // A refused slot puts the debt back (_changed), or the edit waits for the next edit, not the
                // tick.
                if (!await _editorService.SaveCaptured(request, payload)) _changed = true;

                // ONE LINE FOR THE PAIR. Two - a "backed up" and a "saved" - said one thing twice
                // and, on a timer, filled the console with it; the save's own quiet flag is what
                // keeps the second one out.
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