using BH.GameEditor;
using BH.GameEditor.Operations.Beat;
using BH.GameEditor.Services;
using BH.GameEditor.Utils;
using BH.SDK.Models.Events;
using BH.SDK.Rules;
using BH.SDK.Utils;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Timelines;
using BH.Services.GameEditor.Utils;
using BH.Services.Root.Models;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Shared.Extensions;
using SimpleUITK;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    // The tap-tempo half lives in the LEFT panel rather than in the inspector, and the reason is the
    // gesture itself: tapping means watching the playhead and hitting a button in time with the
    // music, over and over, while nothing is selected yet - so it cannot depend on a selection, and
    // it cannot be a modal that has to be dismissed before the result can be looked at. The
    // inspector's own tapper (InspectorBeatView) is the other half of the same history: it re-phases
    // a segment that already exists instead of creating one.
    //
    // Every button here goes through an operation, so a mis-tapped segment is one Ctrl+Z away.

    /// <summary>
    /// The level's beat grid: tap a tempo in, turn the taps into a segment, and list what the level
    /// already has.
    /// </summary>
    public class BeatPanelView : View
    {
        private readonly GameData _gameData;
        private readonly PlayData _playData;
        private readonly BeatTapService _tap;
        private readonly BeatSelectionService _beatSelection;
        private readonly LevelEditor _levelEditor;
        private readonly OperationPool _operationPool;
        private readonly EventsTimelineView _eventsTimeline;
        private readonly PlayerService _playerService;
        private readonly UserLogger _logger;

        private readonly Button _tapButton;
        private readonly Button _commit;
        private readonly Button _undoTap;
        private readonly Button _cancel;
        private readonly Label _tapStatus;

        private readonly Button _create;
        private readonly Button _clear;

        private readonly VisualElement _list;
        private readonly Label _listPlaceholder;

        private readonly CompositeDisposable _disposables = new(8);

        public BeatPanelView(GameData gameData, PlayData playData, BeatTapService tap,
            BeatSelectionService beatSelection, LevelEditor levelEditor, OperationPool operationPool,
            PlayerService playerService, EventsTimelineView eventsTimeline, UserLogger logger,
            VisualElement root)
            : base(root)
        {
            _gameData = gameData;
            _playData = playData;
            _tap = tap;
            _beatSelection = beatSelection;
            _levelEditor = levelEditor;
            _operationPool = operationPool;
            _eventsTimeline = eventsTimeline;
            _playerService = playerService;
            _logger = logger;

            _tapButton = Root.Q<Button>("beat-tap");
            _commit = Root.Q<Button>("beat-tap-commit");
            _undoTap = Root.Q<Button>("beat-tap-undo");
            _cancel = Root.Q<Button>("beat-tap-cancel");
            _tapStatus = Root.Q<Label>("beat-tap-status");

            _create = Root.Q<Button>("beat-create");
            _clear = Root.Q<Button>("beat-clear");

            _list = Root.Q<VisualElement>("beat-list");
            _listPlaceholder = Root.Q<Label>("beat-list-placeholder");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            _tapButton.SubscribeCallback<ClickEvent>(_ => OnTap()).AddTo(_disposables);
            _commit.SubscribeCallback<ClickEvent>(_ => OnCommit()).AddTo(_disposables);
            _undoTap.SubscribeCallback<ClickEvent>(_ => _tap.RemoveLast()).AddTo(_disposables);
            _cancel.SubscribeCallback<ClickEvent>(_ => _tap.Clear()).AddTo(_disposables);

            _create.SubscribeCallback<ClickEvent>(_ => OnCreateAtPlayhead()).AddTo(_disposables);
            _clear.SubscribeCallback<ClickEvent>(_ => OnClearAll()).AddTo(_disposables);

            _tap.OnChanged.Subscribe(_ => RefreshTapStatus()).AddTo(_disposables);
            _beatSelection.OnChanged.Subscribe(_ => RefreshList()).AddTo(_disposables);

            // The list is what the level holds, so it follows every edit and every load - the same
            // two channels every other view here rebuilds off.
            _levelEditor.AnyApplied.Subscribe(_ => RefreshList()).AddTo(_disposables);
            _playerService.LevelInitialized.Subscribe(_ => Refresh()).AddTo(_disposables);

            Refresh();
        }

        protected override void DisposeImpl()
        {
            _disposables.Dispose();
            base.DisposeImpl();
        }

        private void Refresh()
        {
            RefreshTapStatus();
            RefreshList();
        }

        private void OnTap()
        {
            _tap.Tap();
        }

        // Commit turns the whole run of taps into ONE segment: the fit says what tempo and phase they
        // describe, the first and last tap say where it goes. What the taps cannot say is what the
        // section is called or what colour it is - those are edits made afterwards, on a segment that
        // exists, not questions asked mid-gesture.
        //
        // Every refusal says so out loud. A tapper that silently does nothing is indistinguishable
        // from a broken button, and both ordinary reasons - too few taps, and taps taken while the
        // track was not playing (so they all landed on one frame and describe no tempo at all) - are
        // things the author can act on.
        private void OnCommit()
        {
            if (!_gameData.ValidLevel) return;

            if (_tap.TapCount < BeatTapMath.MinTaps)
            {
                _logger.Warn($"Tap at least {BeatTapMath.MinTaps} times before committing.");
                return;
            }
            if (!_tap.TryFit(out var fit))
            {
                _logger.Warn("These taps describe no tempo - play the track and tap along with it, " +
                             "so the taps land on different frames.");
                return;
            }

            var operation = _operationPool.Get<OpLevelBeatAdd>();
            operation.Init(fit.Span, fit.Bpm, fit.Offset, LevelRules.DefaultBeatsPerBar);
            _levelEditor.Execute(operation, _gameData);

            // The operation refuses an overlap and logs its own reason; nothing more to say here, and
            // the taps stay so the author can move the playhead and commit them somewhere free.
            if (!BeatSegmentUtils.TryFind(_gameData.Level.Game.Events.Beats, fit.Span.StartFrame, out _))
                return;

            _logger.Info($"Beat segment created at {fit.Span.StartFrame}: {fit.Bpm:0.##} BPM " +
                         $"({fit.MeanErrorFrames:0.#} frames off per tap on average).");

            _tap.Clear();

            _beatSelection.DeselectAll();
            _beatSelection.Select(fit.Span.StartFrame);
        }

        // A segment created from the playhead runs to whatever is free ahead of it - a fixed default
        // length would land inside a neighbour half the time, and the operation would then refuse it.
        //
        // The playhead sitting INSIDE an existing segment is the ordinary case once a level has a few
        // of them, and it used to make this button do nothing whatsoever. It now starts at the first
        // free frame past whatever covers the playhead, and says where that turned out to be.
        private void OnCreateAtPlayhead()
        {
            if (!_gameData.ValidLevel) return;

            var settings = _gameData.Level.Settings;
            var beats = _gameData.Level.Game.Events.Beats;

            var playhead = Mathf.Clamp(Mathf.RoundToInt(_playData.timeLevel * settings.Framerate),
                FrameRules.MinFrame, settings.FrameDuration - 1);

            var startFrame = BeatSegmentUtils.FindFreeStart(beats, playhead, settings.FrameDuration);
            if (startFrame < 0)
            {
                _logger.Warn("No room for another beat segment - everything from the playhead to the " +
                             "end of the level is covered already.");
                return;
            }

            var defaultDuration = Mathf.Max(1, Mathf.RoundToInt(
                BeatMath.FramesPerBeat(LevelRules.DefaultBpm, settings.Framerate) *
                LevelRules.DefaultBeatsPerBar * 4));

            if (!BeatSegmentUtils.TryBuildFreeSpan(beats, startFrame, defaultDuration,
                    settings.FrameDuration, out var span))
            {
                _logger.Warn($"No room for a beat segment at frame {startFrame}.");
                return;
            }

            var operation = _operationPool.Get<OpLevelBeatAdd>();
            operation.Init(span);
            _levelEditor.Execute(operation, _gameData);

            if (startFrame != playhead)
                _logger.Info($"Frame {playhead} is inside another segment - created at {startFrame} instead.");

            _beatSelection.DeselectAll();
            _beatSelection.Select(span.StartFrame);
        }

        // One undo step for the whole wipe - the same shape DeleteSelectionService uses, and for the
        // same reason: this is one decision, however many segments it removes.
        private void OnClearAll()
        {
            if (!_gameData.ValidLevel) return;

            var beats = _gameData.Level.Game.Events.Beats;
            if (beats.Count == 0) return;

            var startFrames = new int[beats.Count];
            for (var i = 0; i < beats.Count; i++) startFrames[i] = beats[i].Span.StartFrame;

            _beatSelection.DeselectAll();

            using var group = _levelEditor.BeginGroup(_operationPool, _gameData, "op_level_beat_remove");
            foreach (var startFrame in startFrames)
                group.Add<OpLevelBeatRemove>().Init(startFrame);
            group.Commit();
        }

        private void RefreshTapStatus()
        {
            var count = _tap.TapCount;
            var canCommit = _tap.CanCommit;

            _commit.SetEnabled(canCommit);
            _undoTap.SetEnabled(count > 0);
            _cancel.SetEnabled(count > 0);

            if (count == 0)
            {
                _tapStatus.text = "No taps yet";
                return;
            }

            // One tap says nothing about tempo, and taps that never advanced say nothing either -
            // both read as "no tempo yet" rather than as a number that would be invented.
            var taps = $"{count} tap{(count == 1 ? string.Empty : "s")}";
            _tapStatus.text = _tap.TryGetBpm(out var bpm)
                ? $"{taps}, ~{bpm:0.##} BPM"
                : $"{taps}, no tempo yet";
        }

        private void RefreshList()
        {
            _list.Clear();

            var hasLevel = _gameData.ValidLevel;
            var beats = hasLevel ? _gameData.Level.Game.Events.Beats : null;
            var count = beats?.Count ?? 0;

            _listPlaceholder.style.display = count == 0 ? DisplayStyle.Flex : DisplayStyle.None;
            _clear.SetEnabled(count > 0);
            if (count == 0) return;

            for (var i = 0; i < count; i++)
            {
                var segment = beats[i];
                if (segment == null) continue;
                _list.Add(CreateRow(segment));
            }
        }

        private VisualElement CreateRow(BeatSegment segment)
        {
            var startFrame = segment.Span.StartFrame;

            var row = new Button
            {
                text = string.IsNullOrEmpty(segment.Name)
                    ? $"{startFrame} - {segment.Span.EndFrame}   {segment.Bpm:0.##} BPM"
                    : $"{segment.Name}   {segment.Bpm:0.##} BPM",
            };
            row.AddToClassList("btn1");
            row.style.fontSize = 20f;

            var color4 = segment.Color4;
            if (color4 != null)
                row.style.borderLeftColor = new Color(color4.R, color4.G, color4.B, color4.A);
            row.style.borderLeftWidth = 4f;

            if (_beatSelection.IsSelected(startFrame)) row.SetCheckedPseudoState(true);

            // Selecting from here also focuses the timeline on it: the list is a way to FIND a
            // segment, and finding one you then have to hunt for on the timeline is half a feature.
            row.clicked += () =>
            {
                _beatSelection.DeselectAll();
                _beatSelection.Select(startFrame);
                _eventsTimeline.Focus(startFrame);
            };
            return row;
        }
    }
}
