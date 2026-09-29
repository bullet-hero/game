using System;
using System.Threading;
using BH.GameEditor;
using BH.GameEditor.Composites.Fields;
using BH.GameEditor.Composites.Values;
using BH.GameEditor.Operations.Beat;
using BH.GameEditor.Services;
using BH.GameEditor.Utils;
using BH.SDK.Models.Events;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.SDK.Utils;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Timelines;
using BH.Services.GameEditor.Utils;
using BH.Services.GameEditor.Views.Brief;
using BH.Services.GameEditor.Views.Values;
using BH.Services.Root.Models;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.UI;
using BH.Shared.Async;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using BH.Shared.UI;
using BH.Shared.Utils;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    // THE WHOLE BEAT-GRID WORKFLOW, in one place, because it used to be in four and none of them
    // showed the whole of it: a tapper and a segment list in the left panel, the segment's own
    // fields plus a SECOND tapper in the right inspector, the segments themselves on a lane of the
    // Events timeline, and the snap toggles on four timelines. The two tappers drew on one shared
    // history and were never on screen together, so which of them a given moment allowed - and that
    // they were the same taps at all - was not discoverable from anywhere.
    //
    // IT IS FULL SCREEN, AND THAT IS WHAT LIFTS THE CONSTRAINT THE LEFT PANEL WAS BUILT AROUND.
    // That panel argued the tapper could not be a modal at all: tapping means watching the playhead
    // with nothing selected, and the result must not be hidden behind a window that has to be
    // dismissed before it can be looked at. Every one of those things is INSIDE this window now -
    // the playhead, the waveform, the grid, the segments and a live readout of the take in progress -
    // so there is nothing left behind it to look at. The level goes on playing while it is open: the
    // picture is covered, the sound is not, and rhythm work needs the second one. Pausing on open
    // would break tapping outright, since taps taken on a stopped clock all land on one frame and
    // describe no tempo at all.
    //
    // ONE TAPPER, BOTH DESTINATIONS. "Create from taps" and "Apply to selected" sit side by side and
    // BeatCommitPolicy decides which are live, so the choice the two panels hid is now the visible
    // shape of the thing.
    //
    // The Events timeline's beat lane STAYS. This window is not the only way to edit a segment, and
    // it should not be: nudging one clip while looking at the camera keys it lines up with is what
    // that lane is for. Both surfaces drive the same OpLevelBeat* operations, so an edit made on
    // either is one entry in history and the other simply shows it.

    /// <summary> The level's beat grid: tap a tempo, see what it implies, commit it, and correct the
    /// segments it produced - without leaving the window. </summary>
    public class BeatWindowView : View
    {
        private readonly GameData _gameData;
        private readonly PlayData _playData;
        private readonly BeatTapService _tap;
        private readonly BeatSelectionService _beatSelection;
        private readonly LevelEditor _levelEditor;
        private readonly OperationPool _operationPool;
        private readonly PlayerService _playerService;
        private readonly EditorReadOnlyService _readOnly;
        private readonly BeatTimelineView _strip;
        private readonly KeybindingsService _keybindings;
        private readonly UserLogger _logger;
        private readonly ILocalizedText _text;

        private readonly Button _close;

        private readonly ToggleImageButtonWrapper _playButton;
        private readonly Label _timeLabel;
        private readonly Slider _progress;

        private readonly Button _tapButton;
        private readonly Label _tapPreview;
        private readonly Button _commit;
        private readonly Button _apply;
        private readonly Button _undoTap;
        private readonly Button _cancelTaps;

        private readonly Button _create;
        private readonly Button _clear;
        private readonly VisualElement _list;
        private readonly Label _listPlaceholder;

        private readonly VisualElement _fields;
        private readonly Label _fieldsPlaceholder;
        private readonly BriefInfoView _brief;
        private readonly TextField _name;
        private readonly FrameSpanView _span;
        private readonly FloatField _bpm;
        private readonly FloatField _offset;
        private readonly IntegerField _perBar;
        private readonly ColorWheelView _color;

        private readonly AsyncRunner<ChangeEvent<string>> _nameRunner;
        private readonly ValueRange _bpmRange;
        private readonly ValueRange _perBarRange;

        private readonly CompositeDisposable _disposables = new(24);
        private IDisposable _cancelDisposable;
        private IDisposable _tickDisposable;

        // Bound by START FRAME, re-resolved on every read - a segment IS its start frame, and an edit
        // that moves it hands it a new one. Holding the instance would go stale on the first span
        // edit, the same trap BaseInspectorObjectView documents for ObjectId.
        private int _boundStartFrame = FrameRules.NoFrame;
        private bool _refreshing;

        private float _lastShownProgress = float.NaN;
        private int _lastShownFrame = FrameRules.NoFrame;

        public BeatWindowView(GameData gameData, PlayData playData, BeatTapService tap,
            BeatSelectionService beatSelection, LevelEditor levelEditor, OperationPool operationPool,
            PlayerService playerService, EditorReadOnlyService readOnly, BeatTimelineView strip,
            KeybindingsService keybindings, EditorSettings settings, UserLogger logger,
            ILocalizedText text, VisualElement root) : base(root)
        {
            _gameData = gameData;
            _playData = playData;
            _tap = tap;
            _beatSelection = beatSelection;
            _levelEditor = levelEditor;
            _operationPool = operationPool;
            _playerService = playerService;
            _readOnly = readOnly;
            _strip = strip;
            _keybindings = keybindings;
            _logger = logger;
            _text = text;

            _close = Root.Q<Button>("close");

            _playButton = new ToggleImageButtonWrapper(Root.Q<Button>("beat-toggle-play"),
                settings.Icons.PlayEnable, settings.Icons.PlayDisable);
            _timeLabel = Root.Q<Label>("beat-time-label");
            _progress = Root.Q<Slider>("beat-progress");

            _tapButton = Root.Q<Button>("beat-tap");
            _tapPreview = Root.Q<Label>("beat-tap-preview");
            _commit = Root.Q<Button>("beat-tap-commit");
            _apply = Root.Q<Button>("beat-tap-apply");
            _undoTap = Root.Q<Button>("beat-tap-undo");
            _cancelTaps = Root.Q<Button>("beat-tap-cancel");

            _create = Root.Q<Button>("beat-create");
            _clear = Root.Q<Button>("beat-clear");
            _list = Root.Q<VisualElement>("beat-list");
            _listPlaceholder = Root.Q<Label>("beat-list-placeholder");

            _fields = Root.Q<VisualElement>("beat-fields");
            _fieldsPlaceholder = Root.Q<Label>("beat-fields-placeholder");
            _brief = new BriefInfoView(Root, text);

            _name = Root.Q<TextField>("beat-name");
            _bpm = Root.Q<FloatField>("beat-bpm");
            _offset = Root.Q<FloatField>("beat-offset");
            _perBar = Root.Q<IntegerField>("beat-per-bar");

            // The same lifetime editor every other span uses, so Start/End/Duration behave here
            // exactly as they do on an object or an audio track. Without the anchors (a segment has
            // no parent to follow) and without an override slot: a beat segment is level data, never
            // part of a prefab, so there is nothing to override per instance.
            _span = new FrameSpanView(settings.Templates.FrameSpanView,
                gameData.Settings.GameEditor.Interface.DirtyFieldDelay, showAnchors: false)
            {
                FramerateSource = () => _gameData.ValidLevel ? _gameData.Level.Settings.Fps : 0,
            };
            Root.Q<VisualElement>("beat-span").Add(_span);

            _color = new ColorWheelView(settings.Templates.ColorWheelView, includeAlpha: true);
            Root.Q<VisualElement>("beat-color").Add(_color);

            _nameRunner = new AsyncRunner<ChangeEvent<string>>(OnNameChanged,
                gameData.Settings.GameEditor.Interface.DirtyFieldDelay);

            // Built from the SDK's own constants rather than from literals, so what the field allows
            // is what validation enforces.
            _bpmRange = ValueRange.Of(LevelRules.MinBpm, LevelRules.MaxBpm);
            _perBarRange = ValueRange.Of(LevelRules.MinBeatsPerBar, LevelRules.MaxBeatsPerBar);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            _close.SubscribeCallback<ClickEvent>(_ => Hide()).AddTo(_disposables);
            Root.SubscribeBackdropClose(Hide).AddTo(_disposables);

            _playButton.Register().AddTo(_disposables);
            _playButton.Value.Subscribe(value => _playData.playLevel = value).AddTo(_disposables);
            _progress.SubscribeCallbackValue(OnProgressChanged).AddTo(_disposables);

            _tapButton.SubscribeCallback<ClickEvent>(_ => _tap.Tap()).AddTo(_disposables);
            _commit.SubscribeCallback<ClickEvent>(_ => CreateFromTaps()).AddTo(_disposables);
            _apply.SubscribeCallback<ClickEvent>(_ => ApplyTaps()).AddTo(_disposables);
            _undoTap.SubscribeCallback<ClickEvent>(_ => _tap.RemoveLast()).AddTo(_disposables);
            _cancelTaps.SubscribeCallback<ClickEvent>(_ => _tap.Clear()).AddTo(_disposables);

            _create.SubscribeCallback<ClickEvent>(_ => CreateAtPlayhead()).AddTo(_disposables);
            _clear.SubscribeCallback<ClickEvent>(_ => ClearAll()).AddTo(_disposables);

            _name.SubscribeCallbackValue(_nameRunner.CallAsync).AddTo(_disposables);
            _span.ValueChanged.Subscribe(CommitSpan).AddTo(_disposables);
            _bpm.SubscribeCallbackValue(_ => CommitBpm()).AddTo(_disposables);
            _offset.SubscribeCallbackValue(_ => CommitOffset()).AddTo(_disposables);
            _perBar.SubscribeCallbackValue(_ => CommitPerBar()).AddTo(_disposables);
            // Committed rather than live: this writes an operation (see ColorWheelView).
            _color.ColorCommitted.Subscribe(OnColorChanged).AddTo(_disposables);

            _tap.OnChanged.Subscribe(_ => OnTapsChanged()).AddTo(_disposables);
            _beatSelection.OnChanged.Subscribe(_ => Rebind()).AddTo(_disposables);
            var refreshGate = new HiddenRefreshGate(Root, RefreshAll).AddTo(_disposables);
            _levelEditor.AnyApplied.Subscribe(_ => refreshGate.Request()).AddTo(_disposables);
            _readOnly.Changed.Subscribe(_ => RefreshButtons()).AddTo(_disposables);
            _playerService.LevelInitialized.Subscribe(_ => RefreshAll()).AddTo(_disposables);
        }

        protected override void DisposeImpl()
        {
            _cancelDisposable?.Dispose();
            _tickDisposable?.Dispose();
            _nameRunner.Dispose();
            _color.Dispose();
            _brief.Dispose();
            _disposables.Dispose();
            base.DisposeImpl();
        }

        // ==================== Open / close ====================

        /// <summary> Opens the window on whatever segment is already selected, if any. </summary>
        public void Open()
        {
            if (!_gameData.ValidLevel) return;
            Show();
        }

        protected override void ShowImpl()
        {
            base.ShowImpl();

            // T is a WINDOW gesture, not a global one: taps taken with nothing on screen to show
            // them - no count, no tempo, no undo - were the old panel's real defect, and the key
            // firing from anywhere is what made that state reachable. The guard itself stays in
            // BeatTapService, which is where the focused-text-field check belongs.
            _tap.IsCapturing = true;

            _cancelDisposable = _keybindings.SubscribeCancelWindow(Hide);

            // The readout mirrors a clock that nothing raises an event for, so it rides the frame
            // signal the player already publishes rather than a Tick registration of its own.
            _tickDisposable = _playerService.LevelTimeSimulated.Subscribe(_ => RefreshTransport());

            _lastShownProgress = float.NaN;
            _lastShownFrame = FrameRules.NoFrame;

            RefreshAll();
            FocusSelected();
        }

        // A window that stays closed for most of a session. Its strip lives on the scheduler, which
        // pauses while detached and resumes on attach - BaseTimelineView's visibility latch already
        // handles "reattached without having been seen hidden", and its two out-of-scheduler guards
        // check the panel (IsOnScreen). Docs/Plans/UI_PANEL_COST_PLAN.md sets the conditions.
        protected override bool DetachWhenHidden => true;

        protected override void HideImpl()
        {
            // First, while the wheel is still bound to the segment it was edited on: a detached
            // subtree's scheduler is paused, so the slider settle would otherwise fire on the next
            // open, after RefreshAll has rebound the wheel.
            _color.FlushPendingCommit();

            base.HideImpl();

            _tap.IsCapturing = false;

            _cancelDisposable?.Dispose();
            _cancelDisposable = null;
            _tickDisposable?.Dispose();
            _tickDisposable = null;

            // The ghost belongs to the window; leaving it drawn would put a provisional grid on the
            // Events timeline, which has no way to explain where it came from.
            _strip.Preview.Clear();
        }

        // ==================== Transport ====================

        private void OnProgressChanged(ChangeEvent<float> progress)
        {
            if (!_playData.levelInitialized) return;
            _playData.timeLevel = progress.newValue * _playerService.SecondsDuration;
        }

        // Mirrors PlayData and must never report it as an edit: writing a snapped frame back into
        // timeLevel every frame is what cost ~11% of real time on the HUD's own frame field.
        private void RefreshTransport()
        {
            if (!_gameData.ValidLevel) return;

            _playButton.Value.Value = _playData.playLevel;

            var progress = _playerService.GetLevelProgress();
            if (progress != _lastShownProgress)
            {
                _lastShownProgress = progress;
                _progress.SetValueWithoutNotify(progress);
            }

            if (_playData.frameLevel != _lastShownFrame)
            {
                _lastShownFrame = _playData.frameLevel;
                // Timecode plus frames, like the transport's own readout and unlike a ruler: this
                // labels the playhead, not a scale, so the ruler's TimelineTimeFormat setting has
                // nothing to say about it.
                _timeLabel.text = FrameUtils.ToTimeText(_playData.frameLevel, _playerService.Framerate);
            }
        }

        // ==================== Taps ====================

        private void OnTapsChanged()
        {
            RefreshPreview();
            RefreshButtons();
        }

        // WHAT THE TAPS ALREADY IMPLY, before anything is committed - the readout and the ghost grid
        // on the strip. BeatTapMath has always returned the tempo, the phase and the mean error;
        // none of it was shown, so the only way to learn what a take was worth was to commit it,
        // look, undo, and tap again.
        private void RefreshPreview()
        {
            var count = _tap.TapCount;
            if (count == 0)
            {
                _tapPreview.text = _text.Get("editor_beat-window_fit-none");
                _strip.Preview.Clear();
                _strip.MarkDirty();
                return;
            }

            if (!_tap.TryFit(out var fit))
            {
                // Plenty of taps that still describe no tempo: they all landed on one frame, i.e.
                // the track was not playing. A different answer from "not enough yet".
                _tapPreview.text = count < BeatTapMath.MinTaps
                    ? _text.Get("editor_beat_min-taps", BeatTapMath.MinTaps)
                    : _text.Get("editor_beat-window_fit-no-tempo", count);
                _strip.Preview.Clear();
                _strip.MarkDirty();
                return;
            }

            _tapPreview.text = _text.Get("editor_beat-window_fit", count, fit.Bpm, fit.Offset, fit.MeanErrorFrames);

            // The ghost lands where a commit WOULD land, which is the selected segment's span when
            // the taps would re-tempo it and the fit's own span otherwise - the same two
            // destinations BeatCommitPolicy chooses between.
            var framerate = _gameData.Level.Settings.Fps;
            if (TryGetBound(out var segment) && _tap.TryFitInto(segment.Span, out var bpm, out var offset))
                _strip.Preview.SetFit(segment.Span, bpm, offset, framerate);
            else
                _strip.Preview.SetFit(fit.Span, fit.Bpm, fit.Offset, framerate);

            _strip.MarkDirty();
        }

        // Every refusal says so out loud. A tapper that silently does nothing is indistinguishable
        // from a broken button, and both ordinary reasons - too few taps, and taps taken while the
        // track was not playing - are things the author can act on.
        private void CreateFromTaps()
        {
            if (!_gameData.ValidLevel) return;

            if (_tap.TapCount < BeatTapMath.MinTaps)
            {
                _logger.WarnKey("editor_beat_min-taps", BeatTapMath.MinTaps);
                return;
            }

            if (!_tap.TryFit(out var fit))
            {
                _logger.WarnKey("editor_beat_no-tempo");
                return;
            }

            var operation = _operationPool.Get<OpLevelBeatAdd>();
            operation.Init(fit.Span, fit.Bpm, fit.Offset, LevelRules.DefaultBeatsPerBar);
            _levelEditor.Execute(operation, _gameData);

            // The operation refuses an overlap and logs its own reason; the taps stay so the author
            // can move the playhead and commit them somewhere free.
            if (!BeatSegmentUtils.TryFind(_gameData.Level.Game.Events.Beats, fit.Span.StartFrame, out _))
                return;

            _logger.InfoKey("editor_beat_created", fit.Span.StartFrame, fit.Bpm, fit.MeanErrorFrames);

            _tap.Clear();

            _beatSelection.DeselectAll();
            _beatSelection.Select(fit.Span.StartFrame);
            FocusSelected();
        }

        // The taps say what the tempo and the phase are; the span stays the author's. Both fields
        // land in ONE undo step - one tap run is one decision.
        private void ApplyTaps()
        {
            if (!TryGetBound(out var segment)) return;
            if (!_tap.TryFitInto(segment.Span, out var bpm, out var offset))
            {
                _logger.WarnKey("editor_beat_no-tempo");
                return;
            }

            using var group = _levelEditor.BeginGroup(_operationPool, _gameData, "op_level_beat_bpm");
            group.Add<OpLevelBeatBpm>().Init(_boundStartFrame, bpm);
            group.Add<OpLevelBeatOffset>().Init(_boundStartFrame, offset);
            group.Commit();

            _tap.Clear();
        }

        // ==================== Create / clear ====================

        // A segment created from the playhead runs to whatever is free ahead of it - a fixed default
        // length would land inside a neighbour half the time. The playhead sitting INSIDE an existing
        // segment is the ordinary case once a level has a few, so it starts at the first free frame
        // past whatever covers the playhead, and says where that turned out to be.
        private void CreateAtPlayhead()
        {
            if (!_gameData.ValidLevel) return;

            var settings = _gameData.Level.Settings;
            var beats = _gameData.Level.Game.Events.Beats;

            var playhead = Mathf.Clamp(_playData.frameLevel,
                FrameRules.MinFrame, FrameRules.LastFrameOf(settings.FrameDuration));

            var startFrame = BeatSegmentUtils.FindFreeStart(beats, playhead, settings.FrameDuration);
            if (startFrame == FrameRules.NoFrame)
            {
                _logger.WarnKey("editor_beat_no-room-playhead");
                return;
            }

            var defaultDuration = Mathf.Max(1, Mathf.RoundToInt(
                BeatMath.FramesPerBeat(LevelRules.DefaultBpm, settings.Fps) *
                LevelRules.DefaultBeatsPerBar * 4));

            if (!BeatSegmentUtils.TryBuildFreeSpan(beats, startFrame, defaultDuration,
                    settings.FrameDuration, out var span))
            {
                _logger.WarnKey("editor_beat_no-room-frame", startFrame);
                return;
            }

            var operation = _operationPool.Get<OpLevelBeatAdd>();
            operation.Init(span);
            _levelEditor.Execute(operation, _gameData);

            if (startFrame != playhead)
                _logger.InfoKey("editor_beat_moved", playhead, startFrame);

            _beatSelection.DeselectAll();
            _beatSelection.Select(span.StartFrame);
            FocusSelected();
        }

        // One undo step for the whole wipe - this is one decision, however many segments it removes.
        private void ClearAll()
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

        // ==================== Bind / refresh ====================

        // Rebind already refreshes the list, the preview and the buttons; this used to repeat all
        // three, rebuilding every list row twice per edit.
        private void RefreshAll() => Rebind();

        // Exactly one segment is shown even when several are selected: every field but the name is
        // unique to one segment, so a multi-edit would collapse them onto each other - the same call
        // InspectorKeyView's frame field makes.
        private void Rebind()
        {
            _boundStartFrame = FrameRules.NoFrame;
            foreach (var startFrame in _beatSelection.SelectedStartFrames)
            {
                _boundStartFrame = startFrame;
                break;
            }

            RefreshFields();
            RefreshList();
            RefreshPreview();
            RefreshButtons();
        }

        private bool TryGetBound(out BeatSegment segment)
        {
            segment = null;
            if (_boundStartFrame == FrameRules.NoFrame || !_gameData.ValidLevel) return false;

            return BeatSegmentUtils.TryFind(_gameData.Level.Game.Events.Beats, _boundStartFrame, out segment);
        }

        private void RefreshFields()
        {
            var bound = TryGetBound(out var segment);

            _fields.style.display = bound ? DisplayStyle.Flex : DisplayStyle.None;
            _fieldsPlaceholder.style.display = bound ? DisplayStyle.None : DisplayStyle.Flex;

            if (!bound)
            {
                _brief.Clear();
                _span.Unbind();
                return;
            }

            // Overlap is a GRAPH invariant (GraphRule.BeatSegmentsOverlap) and carries no repair -
            // which of two segments should move is the author's call. Saying it here is what makes
            // the finding reachable without opening the Rules tab.
            _brief.Set(BriefInfoFormatter.ForBeat(segment, OverlapsNeighbour(segment)));

            // Written without notify, or the write itself reads back as an edit and commits an
            // operation - the rule everything mirroring model state in this folder follows.
            _refreshing = true;

            _name.SetValueWithoutNotify(segment.Name ?? string.Empty);
            _span.Bind(segment.Span, FrameSpan.FromBounds(FrameRules.MinFrame,
                    FrameRules.EndBoundaryOf(_gameData.Level.Settings.FrameDuration)),
                _boundStartFrame);
            _bpm.SetValueWithoutNotify(segment.BPM);
            _offset.SetValueWithoutNotify(segment.Offset);
            _perBar.SetValueWithoutNotify(segment.BeatsPerBar);

            var color4 = segment.Color4 ?? new Color4Value();
            _color.SetColor(new Color(color4.R, color4.G, color4.B, color4.A));

            _refreshing = false;
        }

        private bool OverlapsNeighbour(BeatSegment segment)
        {
            var segments = _gameData.Level.Game.Events.Beats;
            var index = BeatSegmentUtils.FindIndexByStart(segments, segment.Span.StartFrame);
            return BeatSegmentUtils.OverlapsAny(segments, segment.Span, index);
        }

        private void RefreshButtons()
        {
            var segmentCount = _gameData.ValidLevel ? _gameData.Level.Game.Events.Beats.Count : 0;
            var state = BeatCommitPolicy.Resolve(_tap.TapCount, _tap.TryGetBpm(out _),
                _beatSelection.SelectedCount, segmentCount, _gameData.ValidLevel, _readOnly.IsReadOnly);

            _commit.SetEnabled(state.CanCreateFromTaps);
            _apply.SetEnabled(state.CanRetempoSelected);
            _undoTap.SetEnabled(state.CanUndoTap);
            _cancelTaps.SetEnabled(state.CanClearTaps);
            _create.SetEnabled(state.CanCreateAtPlayhead);
            _clear.SetEnabled(state.CanClearAll);

            _apply.text = _text.Get("editor_beat-window_retempo");
            _apply.tooltip = _text.Get("editor_beat-window_retempo-tooltip");

            // The fields go with them. LevelEditor.IsLocked already refuses every operation
            // while the history is being walked, but a field that accepts a number and then
            // silently drops it is worse than one that will not take it - the same call the
            // three docked panels make by disabling themselves wholesale.
            _fields.SetEnabled(!_readOnly.IsReadOnly);
        }

        private void RefreshList()
        {
            _list.Clear();

            var hasLevel = _gameData.ValidLevel;
            var beats = hasLevel ? _gameData.Level.Game.Events.Beats : null;
            var count = beats?.Count ?? 0;

            _listPlaceholder.style.display = count == 0 ? DisplayStyle.Flex : DisplayStyle.None;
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
                    ? $"{startFrame} - {segment.Span.EndFrame}   {segment.BPM:0.##} BPM"
                    : $"{segment.Name}   {segment.BPM:0.##} BPM",
            };
            row.AddToClassList("btn1");
            row.style.fontSize = 20f;

            var color4 = segment.Color4;
            if (color4 != null)
                row.style.borderLeftColor = new Color(color4.R, color4.G, color4.B, color4.A);
            row.style.borderLeftWidth = 4f;

            if (_beatSelection.IsSelected(startFrame)) row.SetCheckedPseudoState(true);

            // Selecting from here also focuses the strip on it: the list is a way to FIND a segment,
            // and finding one you then have to hunt for is half a feature.
            row.clicked += () =>
            {
                _beatSelection.DeselectAll();
                _beatSelection.Select(startFrame);
                _strip.Focus(startFrame);
            };
            return row;
        }

        private void FocusSelected()
        {
            if (_boundStartFrame != FrameRules.NoFrame) _strip.Focus(_boundStartFrame);
        }

        // ==================== Commits ====================

        private UniTask OnNameChanged(ChangeEvent<string> evt, CancellationToken token)
        {
            if (_refreshing || !TryGetBound(out var segment)) return UniTask.CompletedTask;

            // The field's own current value, never the pooled event's - see AsyncRunner's contract.
            var value = _name.value ?? string.Empty;
            if (segment.Name == value) return UniTask.CompletedTask;

            var operation = _operationPool.Get<OpLevelBeatName>();
            operation.Init(_boundStartFrame, value);
            _levelEditor.Execute(operation, _gameData);
            return UniTask.CompletedTask;
        }

        // Start, End and Duration are one edit, since one operation carries the whole span - typing
        // any of them commits all three, exactly as dragging the clip does.
        private void CommitSpan(FrameSpan value)
        {
            if (_refreshing || !TryGetBound(out var segment)) return;

            var levelFrames = _gameData.Level.Settings.FrameDuration;
            var start = Mathf.Clamp(value.StartFrame, FrameRules.MinFrame, levelFrames - 1);
            var duration = Mathf.Clamp(value.FrameDuration, FrameRules.MinFrameDuration, levelFrames - start);

            var span = new FrameSpan(start, duration);
            if (span.Equals(segment.Span)) return;

            var operation = _operationPool.Get<OpLevelBeatSpan>();
            operation.Init(_boundStartFrame, span);
            _levelEditor.Execute(operation, _gameData);

            // The identity moved with the start frame; rebinding the selection is what keeps this
            // view bound to the segment it was editing (and the operation may have refused the move
            // outright, which the refresh below reads back).
            _beatSelection.Rebind(_boundStartFrame, span.StartFrame);
            _boundStartFrame = span.StartFrame;
            RefreshFields();
        }

        private void CommitBpm()
        {
            if (_refreshing || !TryGetBound(out var segment)) return;

            var bpm = _bpmRange.Apply(_bpm.value);
            if (!Mathf.Approximately(bpm, _bpm.value)) _bpm.SetValueWithoutNotify(bpm);
            if (Mathf.Approximately(bpm, segment.BPM)) return;

            var operation = _operationPool.Get<OpLevelBeatBpm>();
            operation.Init(_boundStartFrame, bpm);
            _levelEditor.Execute(operation, _gameData);
        }

        private void CommitOffset()
        {
            if (_refreshing || !TryGetBound(out var segment)) return;
            if (Mathf.Approximately(_offset.value, segment.Offset)) return;

            var operation = _operationPool.Get<OpLevelBeatOffset>();
            operation.Init(_boundStartFrame, _offset.value);
            _levelEditor.Execute(operation, _gameData);
        }

        private void CommitPerBar()
        {
            if (_refreshing || !TryGetBound(out var segment)) return;

            var perBar = Mathf.RoundToInt(_perBarRange.Apply(_perBar.value));
            if (perBar != _perBar.value) _perBar.SetValueWithoutNotify(perBar);
            if (perBar == segment.BeatsPerBar) return;

            var operation = _operationPool.Get<OpLevelBeatsPerBar>();
            operation.Init(_boundStartFrame, perBar);
            _levelEditor.Execute(operation, _gameData);
        }

        private void OnColorChanged(Color color)
        {
            if (_refreshing || !TryGetBound(out var segment)) return;

            var value = new Color4Value(color.r, color.g, color.b, color.a);
            if (value.Equals(segment.Color4)) return;

            var operation = _operationPool.Get<OpLevelBeatColor>();
            operation.Init(_boundStartFrame, value);
            _levelEditor.Execute(operation, _gameData);
        }
    }
}