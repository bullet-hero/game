using System.Collections.Generic;
using BH.Core.Services;
using BH.GameEditor;
using BH.GameEditor.Operations.Beat;
using BH.GameEditor.Services;
using BH.GameEditor.Utils;
using BH.SDK.Models.Audio;
using BH.SDK.Models.Events;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.SDK.Utils;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Timelines.Drawers;
using BH.Services.GameEditor.Timelines.Utils;
using BH.Services.GameEditor.Utils;
using BH.Services.Root.Models;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.Keybindings;
using BH.Services.Shared.ViewsUnmanaged;
using BH.Shared.Collections;
using BH.Shared.Localization;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Timelines
{
    // The Beat window's own strip, and the SIXTH BaseTimelineView - the first one that does not live
    // in the bottom panel's TabView. That works because the base resolves every element it needs
    // through Root.Q, i.e. inside its own subtree, and decides whether to draw from
    // IsDisplayedInHierarchy plus a parent-chain retry rather than from any tab's selected state -
    // which is exactly the shape a modal needs, since a closed window is a hidden subtree.
    //
    // TWO LANES, and the pairing is the whole reason the window has a strip at all: the waveform
    // says where the music is, the segments say where the author has claimed a tempo, and the beat
    // grid is drawn across both so the claim can be checked against the sound by eye. Reading that
    // off the Events timeline meant a beat lane crowded between twenty-five keyframe tracks, with
    // the waveform on a different tab entirely.
    //
    // The Beat lane is the same data, the same ids and the same operations EventsTimelineView's beat
    // lane drives - deliberately, so an author can edit a segment on either surface and the other
    // one is simply a different view of it. What is NOT duplicated is the decision of what a gesture
    // means: both call the same OpLevelBeat* operations, so a drag here and a drag there are one
    // edit in history.
    //
    // THE "timeline-beat-snap" BUTTON IS AUTHORED HERE AND NOWHERE ELSE, which is the reverse of
    // where it started - on the four level timelines, absent from this strip, because this strip's
    // subject IS the beat grid and snapping a segment to it reads as snapping it to itself. That
    // argument was always about the DRAG rather than about the toggle: the flag is global session
    // state every timeline reads, it changed nothing here either way, and the place an author goes
    // to think about the beat grid is this window. So the button sits with the grid it switches on,
    // the five timeline toolbars keep only the ordinary magnet, and this strip's own drags snap the
    // way they always did.

    /// <summary>
    /// The Beat window's time strip: the level's audio as a waveform, its beat segments as clips,
    /// its beat grid drawn over both, plus a ghost grid for the taps not yet committed.
    /// </summary>
    public class BeatTimelineView : BaseTimelineView, ITimelineItemsSource, ITimelineLaneSource
    {
        // Lane 0 is the music and lane 1 is what the author claims about it - in that order because
        // the claim is read AGAINST the sound, and the eye compares downwards.
        private const int AudioLane = 0;
        private const int BeatLane = 1;
        private const int LaneCount = 2;

        // Same id banding EventsTimelineView uses, and for the same reason: two kinds of item share
        // one id space, and a beat item's id has to carry its segment's start frame, which IS the
        // segment's identity everywhere else. Audio items take the low band and are pure decoration.
        private const int BeatIdBase = 1 << 24;

        // The USS class that turns the item template into a clip - EditorStyle.uss.
        private const string BeatItemClass = "timeline-beat-item";

        private readonly GameData _gameData;
        private readonly BeatSelectionService _beatSelection;
        private readonly EditorSettings _settings;
        private readonly RegistryManager _registryManager;
        private readonly LevelEditor _levelEditor;
        private readonly OperationPool _operationPool;
        private readonly PlayerService _playerService;
        private readonly MultiSelectModeService _multiSelectMode;
        private readonly ILocalizedText _text;

        private readonly FrameLinesDrawer _frameLinesDrawer;
        private readonly LaneLinesDrawer _laneLinesDrawer;
        private readonly BeatGridDrawer _beatGridDrawer;
        private readonly BeatGridDrawer _previewGridDrawer;
        private readonly TimelineItemsDrawer _itemsDrawer;
        private readonly FrameTextDrawer _frameTextDrawer;
        private readonly LaneTextDrawer _laneTextDrawer;
        private readonly TimeArrowDrawer _timeArrowDrawer;
        private readonly TimelineMarqueeDrawer _marqueeDrawer;

        private readonly TimelineBeatBinding _beats;
        private readonly BeatTapPreviewSource _preview;
        private readonly TimelineBarIndex _barIndex;
        private readonly TimelineTimeFormatBinding _timeFormat;
        private readonly AudioWaveformCache _waveformCache = new();

        private readonly Dictionary<int, TimelineItem> _items = new();
        private readonly Dictionary<int, AudioId> _audioBindings = new();

        private int _dataVersion;

        /// <summary> The ghost grid the window's tapper drives. Owned here because it is a drawer's
        /// source and the drawers live here; written only by BeatWindowView. </summary>
        public BeatTapPreviewSource Preview => _preview;

        /// <summary> Current playhead frame. See TimeArrowDrawer.CurrentFrame/SetFrame. </summary>
        public int CurrentFrame => _timeArrowDrawer.CurrentFrame;

        public BeatTimelineView(GameData gameData, BeatSelectionService beatSelection,
            EditorSettings settings, KeybindingsService keybindings, MultiSelectModeService multiSelectMode,
            TimelineToolModeService toolMode, LevelEditor levelEditor, OperationPool operationPool,
            PlayerService playerService, RegistryManager registryManager, ContextMenuView contextMenu,
            EditorAvatarService avatar, ILocalizedText text, VisualElement root)
            : base(keybindings, toolMode, contextMenu, avatar,
                BuildLaneHeightConfig(settings.Timeline.Config, settings.Timeline.AudioLaneHeight),
                settings.Timeline,
                gameData.Settings.GameEditor.Timeline.SnapThresholdPx,
                gameData.Settings.GameEditor.Selection.LongPressMoveThreshold, root)
        {
            _gameData = gameData;
            _beatSelection = beatSelection;
            _settings = settings;
            _registryManager = registryManager;
            _levelEditor = levelEditor;
            _operationPool = operationPool;
            _playerService = playerService;
            _multiSelectMode = multiSelectMode;
            _text = text;

            _beats = new TimelineBeatBinding(gameData, toolMode);
            _preview = new BeatTapPreviewSource();
            _barIndex = new TimelineBarIndex(_beats);
            _timeFormat = new TimelineTimeFormatBinding(gameData);

            var laneHeight = settings.Timeline.AudioLaneHeight;

            _frameLinesDrawer = new FrameLinesDrawer(settings.Timeline.FrameLines, _timeFormat, _barIndex);
            _laneLinesDrawer = new LaneLinesDrawer(BuildLaneHeightConfig(settings.Timeline.LaneLines, laneHeight));
            _beatGridDrawer = new BeatGridDrawer(settings.Timeline.BeatGrid, _beats);
            _previewGridDrawer = new BeatGridDrawer(settings.Timeline.BeatGrid, _preview);
            _itemsDrawer = new TimelineItemsDrawer(
                BuildLaneHeightConfig(settings.Timeline.Items, laneHeight), this, DrawItemContent,
                gameData.Settings.GameEditor.Timeline.EdgeHandlePx,
                settings.Timeline.EdgeScrollDelaySeconds);
            _frameTextDrawer = new FrameTextDrawer(settings.Timeline.FrameText, _timeFormat, _barIndex);
            _laneTextDrawer = new LaneTextDrawer(BuildLaneHeightConfig(settings.Timeline.LaneText, laneHeight), this);
            _timeArrowDrawer = new TimeArrowDrawer(settings.Timeline.TimeArrow, FrameRules.MinFrame);
            _marqueeDrawer = new TimelineMarqueeDrawer(settings.Timeline.Marquee
                .WithGrid(settings.Timeline.Items.pixelsPerFrame, laneHeight));
        }

        // Every laneHeight-bearing Config copied from one value, exactly as AudioTimelineView does -
        // the lane has to fit a waveform, and scroll content sizing and every drawer must agree on
        // how tall it is or only some of them know about the taller lane.
        private static Config BuildLaneHeightConfig(Config config, float laneHeight)
        {
            config.laneHeight = laneHeight;
            return config;
        }
        private static TimelineItemsDrawer.Config BuildLaneHeightConfig(TimelineItemsDrawer.Config config, float laneHeight)
        {
            config.laneHeight = laneHeight;
            return config;
        }
        private static LaneLinesDrawer.Config BuildLaneHeightConfig(LaneLinesDrawer.Config config, float laneHeight)
        {
            config.laneHeight = laneHeight;
            return config;
        }
        private static LaneTextDrawer.Config BuildLaneHeightConfig(LaneTextDrawer.Config config, float laneHeight)
        {
            config.laneHeight = laneHeight;
            return config;
        }

        protected override ITimelineTimeFormatSource TimeFormat => _timeFormat;

        // Beat clips carry real spans, so all three tools mean something here. Audio items refuse
        // the span tools individually (SpanToolsAllowed below) rather than the strip refusing them
        // wholesale - the same per-item answer EventsTimelineView gives.
        protected override TimelineToolModeMask SupportedModes => TimelineToolModeMask.All;

        protected override TimelineToolScope ToolScope => TimelineToolScope.Beat;

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            // Registration order is z-order. The preview grid goes directly above the real one and
            // below the clips: a ghost has to be comparable with the grid it predicts, and neither
            // may cover the segments being judged.
            RegisterDrawer(_frameLinesDrawer);
            RegisterDrawer(_laneLinesDrawer);
            RegisterDrawer(_beatGridDrawer);
            RegisterDrawer(_previewGridDrawer);
            RegisterDrawer(_itemsDrawer);
            RegisterDrawer(_frameTextDrawer);
            RegisterDrawer(_laneTextDrawer);
            RegisterDrawer(_timeArrowDrawer);
            RegisterMarquee(_marqueeDrawer);
            SetTimeArrow(_timeArrowDrawer);

            SetupItems();

            _playerService.LevelInitialized.Subscribe(_ => OnLevelChanged()).AddTo(Disposables);
            _levelEditor.AnyApplied.Subscribe(_ => RebuildOrDefer()).AddTo(Disposables);

            RebuildAll();
        }

        private void OnLevelChanged()
        {
            // A newly loaded level's AudioClips are different objects; stale peaks would just leak.
            _waveformCache.Clear();
            _preview.Clear();
            RebuildAll();
        }

        protected override void OnBeatGridChanged()
        {
            _beats.RebuildGlobal();
            MarkDirty();
        }

        // ==================== Rebuild ====================

        protected override void RebuildData() => RebuildAll();

        private void RebuildAll()
        {
            if (!_gameData.ValidLevel) return;

            ClearTimeline();
            _items.Clear();
            _audioBindings.Clear();

            var settings = _gameData.Level.Settings;

            SetLaneRange(0, LaneCount);
            SetSizeHorizontal(settings.FrameDuration, startPadFrames: 1, endPadFrames: 1);
            _timeArrowDrawer.MaxFrame = FrameRules.LastFrameOf(settings.FrameDuration);

            RebuildAudioItems();
            RebuildBeatItems();
            _beats.RebuildGlobal();

            unchecked { _dataVersion++; }
        }

        // Audio is CONTEXT here, never content: this strip edits the beat map, and a track dragged
        // by accident while lining up a downbeat would be a silent, far more expensive mistake than
        // anything the window is for. They are drawn, they carry their waveform, and every gesture
        // refuses them (SpanToolsAllowed, and the click handler ignores their ids).
        private void RebuildAudioItems()
        {
            var tracks = _gameData.Level.Audio.Tracks;
            var nextId = 0;

            foreach (var pair in tracks)
            {
                var track = pair.Value;
                if (track == null) continue;

                var span = track.Span;
                var id = nextId++;
                var item = new TimelineItem(id, span.StartFrame, span.FrameDuration, AudioLane);

                _items[id] = item;
                _audioBindings[id] = pair.Key;
                AddTimelineItem(item);
            }
        }

        private void RebuildBeatItems()
        {
            var beats = _gameData.Level.Game.Events.Beats;
            for (var i = 0; i < beats.Count; i++)
            {
                var segment = beats[i];
                if (segment == null) continue;

                var span = segment.Span;
                var id = BeatIdBase + span.StartFrame;
                var item = new TimelineItem(id, span.StartFrame, span.FrameDuration, BeatLane);

                _items[id] = item;
                AddTimelineItem(item);

                // Ids are rebuilt from scratch every pass, so a stale :checked from a previous
                // numbering has to be resynced against the selection.
                _itemsDrawer.SetItemSelected(id, _beatSelection.IsSelected(span.StartFrame));
            }
        }

        private static bool IsBeatItem(int id) => id >= BeatIdBase;
        private static int BeatStartFrame(int id) => id - BeatIdBase;

        private bool TryGetBeatSegment(int id, out BeatSegment segment)
        {
            segment = null;
            if (!IsBeatItem(id) || !_gameData.ValidLevel) return false;

            return BeatSegmentUtils.TryFind(_gameData.Level.Game.Events.Beats, BeatStartFrame(id), out segment);
        }

        // ==================== Gestures ====================

        private void SetupItems()
        {
            _itemsDrawer.ItemClicked.Subscribe(OnItemClicked).AddTo(Disposables);
            _itemsDrawer.EmptyAreaClicked.Subscribe(OnEmptyAreaClicked).AddTo(Disposables);
            _itemsDrawer.ItemsDragged.Subscribe(OnItemsDragged).AddTo(Disposables);
            _itemsDrawer.ItemEdgeDragged.Subscribe(OnItemEdgeDragged).AddTo(Disposables);
            _itemsDrawer.ItemsSlipped.Subscribe(OnItemsSlipped).AddTo(Disposables);
            _itemsDrawer.ItemCut.Subscribe(OnItemCut).AddTo(Disposables);

            _itemsDrawer.SpanToolsAllowed = IsBeatItem;
            _itemsDrawer.ItemClass = id => IsBeatItem(id) ? BeatItemClass : null;
            _itemsDrawer.ToolMode = ActiveTool;

            _itemsDrawer.GestureStarted = RebuildSnapCandidates;
            _itemsDrawer.SnapFrame = SnapFrame;
            _itemsDrawer.SnapSpanStart = SnapSpanStart;

            _beatSelection.OnAdd.Subscribe(start => _itemsDrawer.SetItemSelected(BeatIdBase + start, true))
                .AddTo(Disposables);
            _beatSelection.OnRemove.Subscribe(start => _itemsDrawer.SetItemSelected(BeatIdBase + start, false))
                .AddTo(Disposables);
        }

        protected override void OnToolChanged(TimelineToolMode tool) => _itemsDrawer.ToolMode = tool;

        // The audio lane is skipped exactly as OnItemClicked skips it: on this strip a track is
        // context and only the segments are content. A box over both lanes therefore takes the
        // segments and says nothing about the audio.
        protected override void OnMarqueeSelected(IReadOnlyList<int> ids)
        {
            for (var i = 0; i < ids.Count; i++)
            {
                if (!IsBeatItem(ids[i])) continue;

                var startFrame = BeatStartFrame(ids[i]);
                if (_beatSelection.IsSelected(startFrame)) continue;
                _beatSelection.Select(startFrame);
            }

            if (_beatSelection.SelectedCount > 1) _multiSelectMode.Enter();
        }

        protected override void ClearMarqueeSelection() => _beatSelection.DeselectAll();

        protected override void CollectSnapFrames(List<int> buffer)
        {
            base.CollectSnapFrames(buffer);
            if (!_gameData.ValidLevel) return;

            // Segment edges and audio clip edges, which is what the ordinary magnet is for here -
            // lining a tempo claim up with where the track actually starts.
            var beats = _gameData.Level.Game.Events.Beats;
            for (var i = 0; i < beats.Count; i++)
            {
                if (beats[i] == null) continue;
                TimelineSnapMath.AddCandidate(buffer, beats[i].Span.StartFrame);
                TimelineSnapMath.AddCandidate(buffer, beats[i].Span.EndFrame);
            }

            foreach (var pair in _gameData.Level.Audio.Tracks)
            {
                if (pair.Value == null) continue;
                TimelineSnapMath.AddCandidate(buffer, pair.Value.Span.StartFrame);
                TimelineSnapMath.AddCandidate(buffer, pair.Value.Span.EndFrame);
            }

            _beats.CollectSnapFrames(buffer);
        }

        private void OnItemClicked(int id)
        {
            if (!IsBeatItem(id)) return; // audio is context, not content

            if (_multiSelectMode.ModifierHeld) _multiSelectMode.Enter();

            var startFrame = BeatStartFrame(id);
            if (EditorInputRoles.ResolveSelectionClick(_multiSelectMode.AdditiveClick) == SelectionClickAction.Toggle)
            {
                _beatSelection.ToggleSelect(startFrame);
                return;
            }
            if (_beatSelection.IsSelected(startFrame))
            {
                _beatSelection.Deselect(startFrame);
                return;
            }

            _beatSelection.DeselectAll();
            _beatSelection.Select(startFrame);
        }

        private void OnEmptyAreaClicked((float frame, int lane) click)
        {
            if (!_gameData.ValidLevel || click.lane != BeatLane) return;
            CreateBeatAt(click.frame);
        }

        private void CreateBeatAt(float frame)
        {
            var settings = _gameData.Level.Settings;
            var startFrame = Mathf.Clamp(TimelineItemGeometry.ToFrameCell(frame), FrameRules.MinFrame, FrameRules.LastFrameOf(settings.FrameDuration));

            var defaultDuration = Mathf.Max(1, Mathf.RoundToInt(
                BeatMath.FramesPerBeat(LevelRules.DefaultBpm, settings.Fps) * LevelRules.DefaultBeatsPerBar * 4));

            if (!BeatSegmentUtils.TryBuildFreeSpan(_gameData.Level.Game.Events.Beats, startFrame,
                    defaultDuration, settings.FrameDuration, out var span)) return;

            var operation = _operationPool.Get<OpLevelBeatAdd>();
            operation.Init(span);
            _levelEditor.Execute(operation, _gameData);

            _beatSelection.DeselectAll();
            _beatSelection.Select(span.StartFrame);
        }

        // A move changes a segment's identity (it IS its start frame), so the selection is rebound
        // rather than left pointing at a frame no segment starts on any more.
        private void OnItemsDragged((int[] ids, int deltaFrame, int deltaLane) drag)
        {
            if (!_gameData.ValidLevel || drag.deltaFrame == 0) return;

            using var group = _levelEditor.BeginGroup(_operationPool, _gameData, "op_level_beat_span");
            var moves = new List<(int oldStart, int newStart)>();

            foreach (var id in drag.ids)
            {
                if (!TryGetBeatSegment(id, out var segment)) continue;

                var span = segment.Span.Shifted(drag.deltaFrame);
                if (span.Equals(segment.Span)) continue;

                group.Add<OpLevelBeatSpan>().Init(segment.Span.StartFrame, span);
                moves.Add((segment.Span.StartFrame, span.StartFrame));
            }

            group.Commit();

            foreach (var move in moves) _beatSelection.Rebind(move.oldStart, move.newStart);
        }

        private void OnItemEdgeDragged((int id, TimelineItemEdge edge, int deltaFrame) drag)
        {
            if (!TryGetBeatSegment(drag.id, out var segment)) return;

            var span = TimelineDragMath.ResizeSpan(segment.Span, drag.edge, drag.deltaFrame);
            if (span.Equals(segment.Span)) return;

            var startFrame = segment.Span.StartFrame;
            var operation = _operationPool.Get<OpLevelBeatSpan>();
            operation.Init(startFrame, span);
            _levelEditor.Execute(operation, _gameData);

            _beatSelection.Rebind(startFrame, span.StartFrame);
        }

        // Slip: the span stays and the grid inside it moves, which for a beat segment is exactly one
        // field - its phase. The fastest way to line a grid up with the music without retapping it.
        private void OnItemsSlipped((int[] ids, int deltaFrame) slip)
        {
            if (!_gameData.ValidLevel || slip.deltaFrame == 0) return;

            using var group = _levelEditor.BeginGroup(_operationPool, _gameData, "op_level_beat_offset");
            var any = false;

            foreach (var id in slip.ids)
            {
                if (!TryGetBeatSegment(id, out var segment)) continue;

                var framesPerBeat = BeatMath.FramesPerBeat(segment.BPM, _gameData.Level.Settings.Fps);
                if (framesPerBeat <= 0f) continue;

                var offset = BeatMath.NormalizeOffset(segment.Offset + slip.deltaFrame, framesPerBeat);
                group.Add<OpLevelBeatOffset>().Init(segment.Span.StartFrame, offset);
                any = true;
            }

            if (any) group.Commit();
        }

        private void OnItemCut((int id, int frame) cut)
        {
            if (!TryGetBeatSegment(cut.id, out var segment)) return;

            var operation = _operationPool.Get<OpLevelBeatSplit>();
            operation.Init(segment.Span.StartFrame, cut.frame);
            _levelEditor.Execute(operation, _gameData);
        }

        // ==================== Item content ====================

        private void DrawItemContent(VisualElement content, int id)
        {
            if (IsBeatItem(id) || !_gameData.ValidLevel || !_audioBindings.TryGetValue(id, out var audioId))
            {
                AudioWaveformPainter.Clear(content);
                return;
            }

            AudioWaveformPainter.Draw(content, FindTrack(audioId),
                _gameData.Level.Settings.Fps, _registryManager, _waveformCache,
                _settings.Timeline.AudioWaveformColor);
        }

        private LevelTrack FindTrack(AudioId audioId) => _gameData.Level.Audio.Tracks.GetValueOrDefault(audioId);

        // ==================== ITimelineItemsSource / ITimelineLaneSource ====================

        int ITimelineItemsSource.Version => _dataVersion;
        int ITimelineLaneSource.Version => _dataVersion;

        bool ITimelineItemsSource.TryGetItem(int id, out TimelineItem item) => _items.TryGetValue(id, out item);

        string ITimelineItemsSource.GetItemText(int id)
        {
            if (IsBeatItem(id))
            {
                return TryGetBeatSegment(id, out var segment)
                    ? string.IsNullOrEmpty(segment.Name)
                        ? $"{segment.BPM:0.##} BPM"
                        : $"{segment.Name} - {segment.BPM:0.##} BPM"
                    : null;
            }

            if (!_gameData.ValidLevel || !_audioBindings.TryGetValue(id, out var audioId)) return null;

            var track = FindTrack(audioId);
            return !string.IsNullOrEmpty(track?.Name) ? track.Name : $"Track_{audioId.value}";
        }

        // Null for a beat item, exactly as EventsTimelineView returns: the grid's own lines already
        // carry the segment's authored colour, and tinting the clip as well double-prints it.
        Color? ITimelineItemsSource.GetItemTint(int id) => null;

        string ITimelineLaneSource.GetLaneText(int lane) => lane == AudioLane
            ? _text.Get("editor_beat-window_audio-lane")
            : _text.Get("editor_beat-window_beat-lane");
    }
}
