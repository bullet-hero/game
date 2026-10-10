using System;
using System.Threading;
using BH.GameEditor;
using BH.GameEditor.Services;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using BH.Services.Shared.Progress;
using BH.Shared.Localization;
using BH.Services.Root.Services;
using Cysharp.Threading.Tasks;
using UniRx;
using UnityEngine;

namespace BH.Services.GameEditor.Services
{
    // The loop lives here, not in LevelEditor: applying an operation takes `ref LevelState`, which cannot
    // cross an await. ONE operation per frame is the point (each step fires AnyApplied, so a jump reads as a
    // rewind). Cancelling is safe: every step lands on a real node.

    /// <summary> Walks the level to another node of the operation history, one step per frame, with
    /// the editor read-only for the duration. </summary>
    public class OperationHistoryJumpService : IDisposable
    {
        // true trades watchability for wall clock (one rebuild per frame). static readonly, not const: a
        // const makes the untaken branch unreachable (CS0162).
        private static readonly bool UseFrameBudget = false;
        private const float FrameBudgetMs = 8f;

        private readonly LevelEditor _editor;
        private readonly OperationBuffer _buffer;
        private readonly GameData _gameData;
        private readonly SelectionService _selection;
        private readonly KeySelectionService _keySelection;
        private readonly EditorReadOnlyService _readOnly;
        private readonly BusyGateService _busy;
        private readonly UserLogger _logger;
        private readonly ILocalizedText _text;

        private readonly Subject<Unit> _progressChanged = new();

        private CancellationTokenSource _cancellation;

        /// <summary> True while a jump is walking. </summary>
        public bool IsRunning { get; private set; }

        /// <summary> How many steps have been applied out of <see cref="TotalSteps"/>. </summary>
        public int AppliedSteps { get; private set; }

        /// <summary> How many the jump set out to apply. </summary>
        public int TotalSteps { get; private set; }

        /// <summary> Fires when the jump starts, on every step, and when it ends. </summary>
        public IObservable<Unit> ProgressChanged => _progressChanged;

        public OperationHistoryJumpService(LevelEditor editor, OperationBuffer buffer, GameData gameData,
            SelectionService selection, KeySelectionService keySelection, EditorReadOnlyService readOnly,
            BusyGateService busy, UserLogger logger, ILocalizedText text)
        {
            _editor = editor;
            _buffer = buffer;
            _gameData = gameData;
            _selection = selection;
            _keySelection = keySelection;
            _readOnly = readOnly;
            _busy = busy;
            _logger = logger;
            _text = text;
        }

        /// <summary> True when <paramref name="target"/> is somewhere else in the live history. </summary>
        public bool CanJumpTo(OperationNode target)
        {
            return !IsRunning
                   && target != null
                   && target != _buffer.Current
                   && _buffer.Graph.Contains(target);
        }

        /// <summary> Stops after the step currently being applied. </summary>
        public void Cancel() => _cancellation?.Cancel();

        /// <summary> Walks the level to <paramref name="target"/>. Silently refused while something
        /// else holds the busy slot - the author pressed a row, they did not ask to interrupt a save. </summary>
        public async void Jump(OperationNode target)
        {
            if (!CanJumpTo(target)) return;
            if (!_busy.TryEnter(out var slot)) return;

            using var busySlot = slot;
            using var readOnlySession = _readOnly.Enter();
            using var cancellation = new CancellationTokenSource();

            _cancellation = cancellation;
            IsRunning = true;
            AppliedSteps = 0;
            TotalSteps = _buffer.Graph.CountStepsTo(target);
            _progressChanged.OnNext(Unit.Default);

            try
            {
                await WalkAsync(target, cancellation.Token);
            }
            catch (OperationCanceledException)
            {
                // The author pressed Cancel, or the screen went down mid-walk. Both leave the level
                // on a real node, so there is nothing to report and nothing to undo.
            }
            finally
            {
                IsRunning = false;
                _cancellation = null;
                _progressChanged.OnNext(Unit.Default);
            }

            EditorExtensions.ApplySelectionAfter(_buffer.Current.Operation, _selection, _keySelection);
            _logger.Info(_text.Get("editor_history_jumped", AppliedSteps));
        }

        public void Dispose()
        {
            _cancellation?.Cancel();
            _cancellation = null;
            _progressChanged.Dispose();
        }

        private async UniTask WalkAsync(OperationNode target, CancellationToken token)
        {
            while (true)
            {
                token.ThrowIfCancellationRequested();

                if (!StepOnce(target)) return;

                _progressChanged.OnNext(Unit.Default);
                await UniTask.Yield(PlayerLoopTiming.Update, token);
            }
        }

        // Returns false once the target is reached - or once it stops being reachable at all, which a
        // jump has to survive rather than assert on: the walk spans frames, and an eviction between
        // two of them can take the node out from under it.
        private bool StepOnce(OperationNode target)
        {
            if (!UseFrameBudget)
            {
                if (!_editor.TryStepJump(target, _gameData)) return false;
                AppliedSteps++;
                return true;
            }

            var started = Time.realtimeSinceStartupAsDouble;
            var applied = false;

            while (true)
            {
                // Notification is decided BEFORE the step, off whether one more would still fit: the
                // last operation of a batch is the one that has to tell the UI, and after the step
                // there is no way to ask that question without applying another.
                var last = (Time.realtimeSinceStartupAsDouble - started) * 1000d >= FrameBudgetMs
                           || _buffer.Graph.CountStepsTo(target) <= 1;

                if (!_editor.TryStepJump(target, _gameData, last)) return applied;

                AppliedSteps++;
                applied = true;
                if (last) return true;
            }
        }
    }
}