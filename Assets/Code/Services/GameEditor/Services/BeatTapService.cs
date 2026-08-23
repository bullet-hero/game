using System;
using System.Collections.Generic;
using BH.Services.GameEditor.Utils;
using BH.Services.Root.Models;
using BH.Services.Root.Services;
using BH.Services.Root.Utils;
using BH.Services.Shared;
using BH.Services.Shared.Keybindings;
using BH.Services.Shared.Utils;
using UniRx;

namespace BH.Services.GameEditor.Services
{
    // Session state, exactly like TimelineToolModeService and GizmosModeService: taps are a gesture
    // in progress, not authored data, and nothing about them survives a level load. They are cleared
    // on LevelInitialized for the reason ClipboardService clears its buffers - every frame number in
    // them is answered by the level that was open when they were taken.
    //
    // The history is deliberately shared rather than owned by whichever UI collected it: the author
    // taps in the left panel (where a new segment is committed) and may then want the same taps
    // applied to a segment already on the timeline (the inspector's own tapper). One list, two
    // consumers, no transfer.

    /// <summary> The tap-tempo history: frames the author tapped on, and what tempo they imply. </summary>
    public class BeatTapService : IDisposable
    {
        private readonly GameData _gameData;
        private readonly PlayData _playData;
        private readonly ScreenPanel _panel;

        private readonly List<float> _taps = new();
        private readonly Subject<Unit> _onChanged = new();
        private readonly CompositeDisposable _disposables = new();

        /// <summary> Fires on every tap and on every clear - one signal, since a readout showing the
        /// count and the tempo has to refresh for both. </summary>
        public IObservable<Unit> OnChanged => _onChanged;

        public int TapCount => _taps.Count;
        public IReadOnlyList<float> Taps => _taps;
        public bool CanCommit => _taps.Count >= BeatTapMath.MinTaps;

        public BeatTapService(GameData gameData, PlayData playData, PlayerService playerService,
            KeybindingsService keybindings, ScreenPanel panel)
        {
            _gameData = gameData;
            _playData = playData;
            _panel = panel;

            playerService.LevelInitialized.Subscribe(_ => Clear()).AddTo(_disposables);

            // The key is what makes tapping usable at all: the gesture is dozens of presses in time
            // with the music, and reaching for a button with the mouse each time is the thing being
            // measured. Guarded like every other polled shortcut here - without it, typing a 't'
            // into any name field would also record a tap (see DeleteSelectionService's Delete).
            keybindings.On(ShortcutId.EditorBeatTap).Subscribe(_ => OnTapKey()).AddTo(_disposables);
        }

        private void OnTapKey()
        {
            if (!EditorInputRoles.ResolveShortcut(EditorShortcut.BeatTap,
                    UIFocusUtils.IsEditingText(_panel.Root))) return;
            Tap();
        }

        public void Dispose()
        {
            _disposables.Dispose();
            _onChanged.Dispose();
        }

        /// <summary>
        /// Records the playhead's CURRENT position, fractional frame and all. The fraction is the
        /// whole point: a tap is a moment, and rounding it to the frame it landed in would throw away
        /// up to half a frame per tap before the fit ever sees them.
        /// </summary>
        public void Tap()
        {
            if (!_gameData.ValidLevel) return;

            var framerate = _gameData.Level.Settings.Framerate;
            if (framerate <= 0) return;

            _taps.Add(_playData.timeLevel * framerate);
            _onChanged.OnNext(Unit.Default);
        }

        public void Clear()
        {
            if (_taps.Count == 0) return;

            _taps.Clear();
            _onChanged.OnNext(Unit.Default);
        }

        /// <summary> Drops the last tap - a mis-hit costs one press to undo instead of the whole run. </summary>
        public void RemoveLast()
        {
            if (_taps.Count == 0) return;

            _taps.RemoveAt(_taps.Count - 1);
            _onChanged.OnNext(Unit.Default);
        }

        /// <summary> The live tempo readout while tapping. False until there is anything to say. </summary>
        public bool TryGetBpm(out float bpm)
        {
            bpm = 0f;
            if (!_gameData.ValidLevel) return false;

            return BeatTapMath.TryFitBpm(_taps, _gameData.Level.Settings.Framerate, out bpm);
        }

        /// <summary> The segment the current taps describe - what a commit turns into. </summary>
        public bool TryFit(out BeatTapFit fit)
        {
            fit = default;
            if (!_gameData.ValidLevel) return false;

            var settings = _gameData.Level.Settings;
            return BeatTapMath.TryFit(_taps, settings.Framerate, settings.FrameDuration, out fit);
        }

        /// <summary> The tempo and phase these taps imply for a span that already exists. </summary>
        public bool TryFitInto(in SDK.Models.Primitives.FrameSpan span, out float bpm, out float offset)
        {
            bpm = 0f;
            offset = 0f;
            if (!_gameData.ValidLevel) return false;

            return BeatTapMath.TryFitInto(_taps, _gameData.Level.Settings.Framerate, span, out bpm, out offset);
        }
    }
}
