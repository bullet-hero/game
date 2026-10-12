using System;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.ViewsUnmanaged;
using BH.Services.Root.Models;
using BH.Services.Root.Utils;
using BH.Services.Shared.Progress;
using BH.Services.Shared.Utils;
using UniRx;
using VContainer.Unity;

namespace BH.Services.GameEditor.Agent
{
    /// <summary> Whether the author is busy, so an AI client waits instead of fighting them. Polled once
    /// a tick for the transition into busy; playhead moves arrive through the scrub tracker. </summary>
    public sealed class UserActivityMonitor : IInitializable, ITickable, IDisposable, IAgentWriteGate
    {
        private readonly PlayData _playData;
        private readonly GizmosInputService _gizmos;
        private readonly PlayheadScrubTracker _scrub;
        private readonly EditorInputCameraView _inputCamera;
        private readonly ScreenPanel _panel;
        private readonly EditorReadOnlyService _readOnly;
        private readonly BusyGateService _busyGate;

        private readonly Subject<Unit> _interrupted = new();
        private readonly CompositeDisposable _disposables = new();

        private bool _wasBusy;
        private int _playbackHolds;

        /// <summary> Fires on every transition into busy and on every author playhead move. </summary>
        public IObservable<Unit> Interrupted => _interrupted;

        public UserActivityMonitor(PlayData playData, GizmosInputService gizmos, PlayheadScrubTracker scrub,
            EditorInputCameraView inputCamera, ScreenPanel panel, EditorReadOnlyService readOnly,
            BusyGateService busyGate)
        {
            _playData = playData;
            _gizmos = gizmos;
            _scrub = scrub;
            _inputCamera = inputCamera;
            _panel = panel;
            _readOnly = readOnly;
            _busyGate = busyGate;
        }

        /// <summary> A write must not land under the author's hand: a gizmo drag or a scrub. </summary>
        public bool IsWriteBlocked => _gizmos.IsDragging || _scrub.IsScrubbing;

        /// <summary> True while the author plays, drags, scrubs or types, or a write holds the editor.
        /// Playback the AI started (<see cref="HoldPlayback"/>) is not the author's. </summary>
        public bool IsAuthorBusy => (_playData.playLevel && _playbackHolds == 0) || IsHandsBusy;

        /// <summary> <see cref="IsAuthorBusy"/> minus playback: what a pause or a play must still wait for.
        /// </summary>
        public bool IsHandsBusy => IsWriteBlocked
                                   || _inputCamera.AnyPointerDown
                                   || UIFocusUtils.IsEditingText(_panel.Root)
                                   || _readOnly.IsReadOnly
                                   || _busyGate.IsBusy;

        public const string Playing = "playing";
        public const string Dragging = "dragging";
        public const string Scrubbing = "scrubbing";
        public const string Pointer = "pointer";
        public const string Typing = "typing";
        public const string HistoryWalk = "history_walk";
        public const string Writing = "writing";

        /// <summary> Why <see cref="IsAuthorBusy"/> holds, hands first (a pause cannot clear those); null when
        /// it does not. </summary>
        public string BusyReason
        {
            get
            {
                if (_gizmos.IsDragging) return Dragging;
                if (_scrub.IsScrubbing) return Scrubbing;
                if (_inputCamera.AnyPointerDown) return Pointer;
                if (UIFocusUtils.IsEditingText(_panel.Root)) return Typing;
                if (_readOnly.IsReadOnly) return HistoryWalk;
                if (_busyGate.IsBusy) return Writing;
                return _playData.playLevel && _playbackHolds == 0 ? Playing : null;
            }
        }

        /// <summary> While held, playback is the AI's own (<c>music.play</c>) and does not make the author
        /// busy. Release it only once that playback has stopped. </summary>
        public IDisposable HoldPlayback()
        {
            _playbackHolds++;
            return Disposable.Create(() => _playbackHolds--);
        }

        public void Initialize()
        {
            _scrub.FrameScrubbed.Subscribe(_ => _interrupted.OnNext(Unit.Default)).AddTo(_disposables);
            _interrupted.AddTo(_disposables);
        }

        public void Tick()
        {
            var busy = IsAuthorBusy;
            if (busy && !_wasBusy) _interrupted.OnNext(Unit.Default);
            _wasBusy = busy;
        }

        public void Dispose() => _disposables.Dispose();
    }
}