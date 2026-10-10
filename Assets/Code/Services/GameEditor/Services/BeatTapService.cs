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
    // Session state: taps are a gesture in progress, cleared on LevelInitialized (their frames belong to that
    // level).
    // One list serves both destinations of the Beat window; it has a level lifetime, not a window one.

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

            // Guarded like every polled shortcut: typing a 't' in a name field must not record a tap.
            keybindings.On(ShortcutId.EditorBeatTap).Subscribe(_ => OnTapKey()).AddTo(_disposables);
        }

        // The flag lives here, not the subscription in the Beat window: the text-field guard needs the panel
        // root.

        /// <summary> True while the Beat window is showing. Set by BeatWindowView on show/hide. </summary>
        public bool IsCapturing { get; set; }

        private void OnTapKey()
        {
            if (!IsCapturing) return;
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
        /// Records the playhead's CURRENT position, fractional frame included: rounding loses up to half a
        /// frame per tap.
        /// </summary>
        public void Tap()
        {
            if (!_gameData.ValidLevel) return;

            var framerate = _gameData.Level.Settings.Fps;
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

            return BeatTapMath.TryFitBpm(_taps, _gameData.Level.Settings.Fps, out bpm);
        }

        /// <summary> The segment the current taps describe - what a commit turns into. </summary>
        public bool TryFit(out BeatTapFit fit)
        {
            fit = default;
            if (!_gameData.ValidLevel) return false;

            var settings = _gameData.Level.Settings;
            return BeatTapMath.TryFit(_taps, settings.Fps, settings.FrameDuration, out fit);
        }

        /// <summary> The tempo and phase these taps imply for a span that already exists. </summary>
        public bool TryFitInto(in SDK.Models.Primitives.FrameSpan span, out float bpm, out float offset)
        {
            bpm = 0f;
            offset = 0f;
            if (!_gameData.ValidLevel) return false;

            return BeatTapMath.TryFitInto(_taps, _gameData.Level.Settings.Fps, span, out bpm, out offset);
        }
    }
}
