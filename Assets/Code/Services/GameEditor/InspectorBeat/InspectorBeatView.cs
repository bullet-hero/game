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
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.GameEditor.Views.Brief;
using BH.Services.GameEditor.Views.Values;
using BH.Services.Shared;
using BH.Shared.Async;
using BH.Shared.Extensions;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;
using BH.Shared.Localization;

namespace BH.Services.GameEditor.InspectorBeat
{
    // A tab root of its own, like InspectorPrefabModeView, rather than a leaf of InspectorKeyView: a
    // beat segment is not a keyframe. It has a span, it sits on no track, and none of that view's
    // three routing dictionaries has anything to say about it.
    //
    // The tapper here is the SECOND consumer of one tap history (BeatTapService, filled from the left
    // panel): it re-phases the segment already selected instead of creating a new one. That is the
    // whole difference between the two halves - the taps are collected once and can go either way.
    //
    // Colour is edited through a bare ColorWheelView rather than a Color4ValueView composite, for
    // the same reason InspectorEventKeyMarkerView does it: BeatSegment.Color4 is a concrete
    // Color4Value, not the polymorphic IColor4, so there is no variant dropdown to show.

    /// <summary> Right-panel tab for the selected beat segment. </summary>
    public class InspectorBeatView : View
    {
        private readonly GameData _gameData;
        private readonly BeatSelectionService _beatSelection;
        private readonly BeatTapService _tap;
        private readonly LevelEditor _levelEditor;
        private readonly OperationPool _operationPool;

        private readonly VisualElement _core;
        private readonly VisualElement _placeholder;
        private readonly BriefInfoView _brief;

        private readonly TextField _name;
        private readonly FrameSpanView _span;
        private readonly FloatField _bpm;
        private readonly FloatField _offset;
        private readonly IntegerField _perBar;
        private readonly ColorWheelView _color;
        private readonly Button _applyTaps;
        private readonly Label _tapStatus;

        private readonly AsyncRunner<ChangeEvent<string>> _nameRunner;
        private readonly ValueRange _bpmRange;
        private readonly ValueRange _perBarRange;

        private readonly CompositeDisposable _disposables = new(12);

        // Bound by START FRAME, re-resolved on every read - a segment IS its start frame, and an edit
        // that moves it hands it a new one. Holding the instance would go stale on the first span
        // edit, the same trap BaseInspectorObjectView documents for ObjectId.
        private int _boundStartFrame = -1;
        private bool _refreshing;

        private readonly ILocalizedText _text;

        public InspectorBeatView(GameData gameData, BeatSelectionService beatSelection, BeatTapService tap,
            LevelEditor levelEditor, OperationPool operationPool, EditorSettings settings,
            ILocalizedText text, VisualElement root) : base(root)
        {
            _text = text;
            _gameData = gameData;
            _beatSelection = beatSelection;
            _tap = tap;
            _levelEditor = levelEditor;
            _operationPool = operationPool;

            _core = Root.Q<VisualElement>("inspector-beat-core");
            _brief = new BriefInfoView(Root, text);
            _placeholder = Root.Q<Label>("inspector-beat-placeholder");

            _name = Root.Q<TextField>("inspector-beat-name");
            _bpm = Root.Q<FloatField>("inspector-beat-bpm");
            _offset = Root.Q<FloatField>("inspector-beat-offset");
            _perBar = Root.Q<IntegerField>("inspector-beat-per-bar");
            _applyTaps = Root.Q<Button>("inspector-beat-apply-taps");
            _tapStatus = Root.Q<Label>("inspector-beat-taps-status");

            // The same lifetime editor every other span uses, so Start/End/Duration behave here
            // exactly as they do on an object or an audio track. Without the anchors (a segment has
            // no parent to follow) and without an override slot: a beat segment is level data, never
            // part of a prefab, so there is nothing to override per instance.
            _span = new FrameSpanView(settings.Templates.FrameSpanView, gameData.Settings.GameEditor.Interface.DirtyFieldDelay,
                showAnchors: false)
            {
                FramerateSource = () => _gameData.ValidLevel ? _gameData.Level.Settings.Framerate : 0,
            };
            Root.Q<VisualElement>("inspector-beat-span").Add(_span);

            _color = new ColorWheelView(settings.Templates.ColorWheelView, includeAlpha: true);
            Root.Q<VisualElement>("inspector-beat-color").Add(_color);

            _nameRunner = new AsyncRunner<ChangeEvent<string>>(OnNameChanged, gameData.Settings.GameEditor.Interface.DirtyFieldDelay);

            // Built from the SDK's own constants rather than from literals, so what the field allows
            // is what validation enforces (see Composites/Fields/ValueRange).
            _bpmRange = ValueRange.Of(LevelRules.MinBpm, LevelRules.MaxBpm);
            _perBarRange = ValueRange.Of(LevelRules.MinBeatsPerBar, LevelRules.MaxBeatsPerBar);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            _beatSelection.OnChanged.Subscribe(_ => Rebind()).AddTo(_disposables);
            _levelEditor.AnyApplied.Subscribe(_ => Refresh()).AddTo(_disposables);
            _tap.OnChanged.Subscribe(_ => RefreshTapStatus()).AddTo(_disposables);

            _name.SubscribeCallbackValue(_nameRunner.CallAsync).AddTo(_disposables);
            _span.ValueChanged.Subscribe(CommitSpan).AddTo(_disposables);
            _bpm.SubscribeCallbackValue(_ => CommitBpm()).AddTo(_disposables);
            _offset.SubscribeCallbackValue(_ => CommitOffset()).AddTo(_disposables);
            _perBar.SubscribeCallbackValue(_ => CommitPerBar()).AddTo(_disposables);

            _color.ColorChanged.Subscribe(OnColorChanged).AddTo(_disposables);
            _applyTaps.SubscribeCallback<ClickEvent>(_ => ApplyTaps()).AddTo(_disposables);

            Rebind();
        }

        protected override void DisposeImpl()
        {
            _nameRunner.Dispose();
            _color.Dispose();
            _brief.Dispose();
            _disposables.Dispose();
            base.DisposeImpl();
        }

        // ==================== Bind ====================

        // Exactly one segment is shown even when several are selected: every field here except the
        // name is unique to one segment (a shared span is meaningless, a shared start frame
        // impossible), so a multi-edit would collapse them onto each other - the same call
        // InspectorKeyView's frame field makes, for the same reason.
        private void Rebind()
        {
            _boundStartFrame = -1;
            foreach (var startFrame in _beatSelection.SelectedStartFrames)
            {
                _boundStartFrame = startFrame;
                break;
            }
            Refresh();
        }

        private bool TryGetBound(out BeatSegment segment)
        {
            segment = null;
            if (_boundStartFrame < 0 || !_gameData.ValidLevel) return false;

            return BeatSegmentUtils.TryFind(_gameData.Level.Game.Events.Beats, _boundStartFrame, out segment);
        }

        private void Refresh()
        {
            var bound = TryGetBound(out var segment);

            _core.style.display = bound ? DisplayStyle.Flex : DisplayStyle.None;
            _placeholder.style.display = bound ? DisplayStyle.None : DisplayStyle.Flex;

            RefreshTapStatus();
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

            // The level's own timeline is the parent span here: a segment is bounded by the level
            // and by nothing else, so the numbers shown are already the absolute ones.
            _span.Bind(segment.Span, FrameSpan.FromBounds(0, _gameData.Level.Settings.FrameDuration),
                _boundStartFrame);

            _bpm.SetValueWithoutNotify(segment.Bpm);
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

        private void RefreshTapStatus()
        {
            var count = _tap.TapCount;
            _applyTaps.SetEnabled(count >= BeatTapMath.MinTaps && _boundStartFrame >= 0);
            _tapStatus.text = count == 0
                ? _text.Get("editor_inspector-beat-taps_status")
                : _text.Get("editor_inspector-beat-taps_count", count);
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
            // very view bound to the segment it was editing (and the operation may have refused the
            // move outright, which Refresh below reads back).
            _beatSelection.Rebind(_boundStartFrame, span.StartFrame);
            _boundStartFrame = span.StartFrame;
            Refresh();
        }

        private void CommitBpm()
        {
            if (_refreshing || !TryGetBound(out var segment)) return;

            var bpm = _bpmRange.Apply(_bpm.value);
            if (!Mathf.Approximately(bpm, _bpm.value)) _bpm.SetValueWithoutNotify(bpm);
            if (Mathf.Approximately(bpm, segment.Bpm)) return;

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

        // The taps say what the tempo and the phase are; the span stays the author's. Both fields
        // land in ONE undo step - one tap run is one decision.
        private void ApplyTaps()
        {
            if (!TryGetBound(out var segment)) return;
            if (!_tap.TryFitInto(segment.Span, out var bpm, out var offset)) return;

            using var group = _levelEditor.BeginGroup(_operationPool, _gameData, "op_level_beat_bpm");
            group.Add<OpLevelBeatBpm>().Init(_boundStartFrame, bpm);
            group.Add<OpLevelBeatOffset>().Init(_boundStartFrame, offset);
            group.Commit();
        }
    }
}
