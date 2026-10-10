using System.Collections.Generic;
using BH.Core;
using BH.Core.Services;
using BH.GameEditor;
using BH.GameEditor.Operations.Audio;
using BH.GameEditor.Services;
using BH.SDK.Models;
using BH.SDK.Models.Audio;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.Shared.Utils;
using BH.Services.GameEditor.Agent;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Models.Search;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Timelines.Drawers;
using BH.Services.GameEditor.Timelines.Utils;
using BH.Services.GameEditor.Utils;
using BH.Services.GameEditor.ViewsUnmanaged;
using BH.Services.Root.Models;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Shared.Collections;
using UniRx;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UIElements;
using BH.Services.Shared.ViewsUnmanaged;

namespace BH.Services.GameEditor.Timelines
{
    /// <summary> Timeline of LevelTrack clips, one lane per AudioLayer; same shape as LevelTimelineView,
    /// keyed by AudioId and driven by AudioSelectionService. </summary>
    public class AudioTimelineView : BaseTimelineView, ITimelineItemsSource, ITimelineLaneSource,
        ITimelineMarkerSource
    {
        private readonly GameData _gameData;
        private readonly PlayData _playData;
        private readonly AudioSelectionService _selection;
        private readonly EditorSettings _settings;
        private readonly RegistryManager _registryManager;
        private readonly LevelEditor _levelEditor;
        private readonly OperationPool _operationPool;
        private readonly PlayerService _playerService;
        private readonly MultiSelectModeService _multiSelectMode;
        private readonly EditorCommandRegistry _commands;

        private readonly FrameLinesDrawer _frameLinesDrawer;
        private readonly LaneLinesDrawer _laneLinesDrawer;
        private readonly TimelineItemsDrawer _itemsDrawer;
        private readonly FrameTextDrawer _frameTextDrawer;
        private readonly LaneTextDrawer _laneTextDrawer;
        private readonly TimeArrowDrawer _timeArrowDrawer;
        private readonly MarkersDrawer _markersDrawer;
        private readonly BeatGridDrawer _beatGridDrawer;
        private readonly TimelineMarqueeDrawer _marqueeDrawer;
        private readonly TimelineBeatBinding _beats;
        private readonly TimelineBarIndex _barIndex;
        private readonly TimelineTimeFormatBinding _timeFormat;

        // Waveform backgrounds (DrawWaveform, AudioWaveformElement). Cleared on LevelInitialized only:
        // samples change when a level is swapped, not on ordinary edits.
        private readonly AudioWaveformCache _waveformCache = new();

        // Same "id doubles as timelineId" simplification LevelTimelineView uses - see its own
        // field comments for why _bindings/_audioIdToTimelineId still go through BindItem.
        private readonly Dictionary<int, TimelineItem> _items = new();
        private readonly TimelineBindings<AudioId> _bindings = new();
        private readonly Dictionary<AudioId, int> _audioIdToTimelineId = new();

        // Level frames ARE this timeline's frames, same as LevelTimelineView - markers land here
        // unconverted (LocalTimelineView is the one that has to rebase them).
        private readonly List<TimelineMarker> _markers = new();

        private int _dataVersion;

        /// <summary> Current playhead frame. See TimeArrowDrawer.CurrentFrame/SetFrame. </summary>
        public int CurrentFrame => _timeArrowDrawer.CurrentFrame;
        public void SetCurrentFrame(int frame) => _timeArrowDrawer.SetFrame(frame);

        public AudioTimelineView(GameData gameData, PlayData playData, AudioSelectionService selection,
            EditorSettings settings, KeybindingsService keybindings, MultiSelectModeService multiSelectMode,
            TimelineToolModeService toolMode, RegistryManager registryManager,
            LevelEditor levelEditor, OperationPool operationPool, PlayerService playerService,
            ContextMenuView contextMenu, EditorAvatarService avatar, EditorCommandRegistry commands,
            PlayheadScrubTracker scrubTracker, VisualElement root)
            : base(keybindings, toolMode, contextMenu, avatar,
                BuildLaneHeightConfig(settings.Timeline.Config, settings.Timeline.AudioLaneHeight),
                settings.Timeline,
                gameData.Settings.GameEditor.Timeline.SnapThresholdPx, gameData.Settings.GameEditor.Selection.LongPressMoveThreshold, root)
        {
            _gameData = gameData;
            _playData = playData;
            _selection = selection;
            _settings = settings;
            _registryManager = registryManager;
            _levelEditor = levelEditor;
            _operationPool = operationPool;
            _playerService = playerService;
            _multiSelectMode = multiSelectMode;
            _commands = commands;

            // Level frames, unconverted - same as LevelTimelineView.
            _beats = new TimelineBeatBinding(gameData, toolMode);
            _barIndex = new TimelineBarIndex(_beats);
            _timeFormat = new TimelineTimeFormatBinding(gameData);

            _frameLinesDrawer = new FrameLinesDrawer(settings.Timeline.FrameLines, _timeFormat, _barIndex);
            _laneLinesDrawer = new LaneLinesDrawer(BuildLaneHeightConfig(settings.Timeline.LaneLines, settings.Timeline.AudioLaneHeight));
            _itemsDrawer = new TimelineItemsDrawer(BuildLaneHeightConfig(settings.Timeline.Items, settings.Timeline.AudioLaneHeight),
                this, DrawWaveform, gameData.Settings.GameEditor.Timeline.EdgeHandlePx,
                settings.Timeline.EdgeScrollDelaySeconds);
            _frameTextDrawer = new FrameTextDrawer(settings.Timeline.FrameText, _timeFormat, _barIndex);
            _laneTextDrawer = new LaneTextDrawer(BuildLaneHeightConfig(settings.Timeline.LaneText, settings.Timeline.AudioLaneHeight), this);
            _timeArrowDrawer = new TimeArrowDrawer(settings.Timeline.TimeArrow, FrameRules.MinFrame);
            Disposables.Add(scrubTracker.Bind(this, _timeArrowDrawer));
            _markersDrawer = new MarkersDrawer(settings.Timeline.Markers, this);

            _beatGridDrawer = new BeatGridDrawer(settings.Timeline.BeatGrid, _beats);

            // The AUDIO lane height, like every other config here: a box drawn at the shared 24
            // would catch clips drawn at 64 on the wrong rows.
            _marqueeDrawer = new TimelineMarqueeDrawer(settings.Timeline.Marquee
                .WithGrid(settings.Timeline.Items.pixelsPerFrame, settings.Timeline.AudioLaneHeight));
        }

        // A full Config copy with one field overridden keeps scroll sizing and every per-lane drawer in
        // agreement; a drawer that missed the taller lane would desync content height from what is drawn.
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

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            // Same registration order (= z-order) as LevelTimelineView - see its own comment.
            RegisterDrawer(_frameLinesDrawer);
            RegisterDrawer(_laneLinesDrawer);
            RegisterDrawer(_beatGridDrawer);
            RegisterDrawer(_markersDrawer);
            RegisterDrawer(_itemsDrawer);
            RegisterDrawer(_frameTextDrawer);
            RegisterDrawer(_laneTextDrawer);
            RegisterDrawer(_timeArrowDrawer);
            // Last, so the box draws over the clips and the playhead - see LevelTimelineView.
            RegisterMarquee(_marqueeDrawer);
            SetTimeArrow(_timeArrowDrawer);

            _bindings.AddTo(Disposables);
            _bindings.OnChanged.Subscribe(_ => MarkDirty()).AddTo(Disposables);

            SetupSelection();
            SetupToolGestures();
            SetupTimeArrowSync();

            _playerService.LevelInitialized.Subscribe(_ =>
            {
                _waveformCache.Clear(); // a newly loaded level's AudioClips are different objects - stale entries would just leak
                RebuildFromLevelState();
            }).AddTo(Disposables);
            _levelEditor.AnyApplied.Subscribe(_ => RebuildOrDefer()).AddTo(Disposables);

            RebuildFromLevelState(); // in case a level is already loaded by the time this view initializes
        }

        // ==================== Real data ====================

        protected override void RebuildData() => RebuildFromLevelState();

        /// <summary> Full rebuild from Level.Audio.Tracks on level load and every edit. </summary>
        private void RebuildFromLevelState()
        {
            if (_gameData.Level == null || !_gameData.LevelState.Initialized) return;

            ClearTimeline();
            _items.Clear();
            _bindings.Clear();
            _audioIdToTimelineId.Clear();

            foreach (var track in _gameData.Level.Audio.Tracks.Values)
            {
                if (!track.AudioId.IsValid()) continue;

                // FrameSpan guarantees at least one frame, so the old max(..., 1) guard is gone.
                var duration = track.Span.FrameDuration;

                var audioIdValue = track.AudioId.value;
                var item = new TimelineItem(audioIdValue, track.Span.StartFrame, duration, track.AudioLayer);
                _items[audioIdValue] = item;

                BindItem(audioIdValue, track.AudioId);
            }

            RebuildTimeline(_items.Values);

            // AudioLayer is a small FIXED range, so all lanes always show; the sparse Layer defaults
            // (ConfigData.defaultMinLane/MaxLane) would clamp it down. StartPadFrames=1 keeps the time-arrow
            // handle from being half-clipped when parked on the first frame.
            SetSizeHorizontal(_gameData.Level.Settings.FrameDuration, startPadFrames: 1, endPadFrames: 1);
            SetLaneRange(AudioRules.MinAudioLayer, AudioRules.MaxFrameCount);
            _timeArrowDrawer.MaxFrame = FrameRules.LastFrameOf(_gameData.Level.Settings.FrameDuration);

            TimelineMarkerMath.CollectGlobal(_gameData.Level.Game.Events.Markers, _markers);
            _beats.RebuildGlobal();

            unchecked { _dataVersion++; }
        }

        // ==================== Selection ====================

        private void SetupSelection()
        {
            _itemsDrawer.ItemClicked.Subscribe(OnTimelineItemClicked).AddTo(Disposables);
            _itemsDrawer.EmptyAreaClicked.Subscribe(_ => _selection.DeselectAll()).AddTo(Disposables);
            _itemsDrawer.ItemsDragged.Subscribe(OnItemsDragged).AddTo(Disposables);
            _selection.OnAdd.Subscribe(OnSelectionAdd).AddTo(Disposables);
            _selection.OnRemove.Subscribe(OnSelectionRemove).AddTo(Disposables);
        }

        protected override void CancelItemGestures() => _itemsDrawer.CancelGesture();

        protected override bool IsOverItem(float2 contentPosition)
            => _itemsDrawer.TryGetItemAt(contentPosition, out _);
        private void OnTimelineItemClicked(int id)
        {
            if (!_bindings.TryGet(id, out var audioId)) return;

            if (_multiSelectMode.ModifierHeld) _multiSelectMode.Enter();

            if (EditorInputRoles.ResolveSelectionClick(_multiSelectMode.AdditiveClick) == SelectionClickAction.Toggle)
            {
                _selection.ToggleSelect(audioId);
            }
            else if (_selection.IsSelected(audioId))
            {
                // Clicking the already-selected track again drops it - same rule as every other
                // timeline (see LevelTimelineView.OnTimelineItemClicked).
                _selection.Deselect(audioId);
            }
            else
            {
                _selection.DeselectAll();
                _selection.Select(audioId);
            }
        }
        private void OnSelectionAdd(AudioId audioId)
        {
            if (_audioIdToTimelineId.TryGetValue(audioId, out var id))
                _itemsDrawer.SetItemSelected(id, true);
        }
        private void OnSelectionRemove(AudioId audioId)
        {
            if (_audioIdToTimelineId.TryGetValue(audioId, out var id))
                _itemsDrawer.SetItemSelected(id, false);
        }

        // ==================== Arrow navigation (see BaseTimelineView) ====================

        protected override void CollectNavigationItems(List<TimelineItem> buffer)
        {
            foreach (var pair in _items)
                buffer.Add(pair.Value);
        }
        protected override void CollectNavigationOrigins(List<TimelineItem> buffer)
        {
            foreach (var audioId in _selection.SelectedIds)
            {
                if (_audioIdToTimelineId.TryGetValue(audioId, out var id) && _items.TryGetValue(id, out var item))
                    buffer.Add(item);
            }
        }
        protected override void NavigateToItem(int id)
        {
            if (!_bindings.TryGet(id, out var audioId)) return;

            _selection.DeselectAll();
            _selection.Select(audioId);
        }

        // One OpLevelAudioTrackMove per dragged track, one undo step. The delta is clamped per track against
        // level bounds, and a track with nothing to do contributes no child.
        private void OnItemsDragged((int[] ids, int deltaFrame, int deltaLane) drag)
        {
            if (_gameData.Level == null) return;
            var frameDuration = _gameData.Level.Settings.FrameDuration;

            using var group = _levelEditor.BeginGroup(_operationPool, _gameData, "op_level_audio_track_move");

            foreach (var id in drag.ids)
            {
                if (!_bindings.TryGet(id, out var audioId)) continue;
                var track = FindTrack(_gameData.Level, audioId);
                if (track == null) continue;

                var currentStart = track.Span.StartFrame;
                var currentEnd = track.Span.EndFrame;
                var currentLayer = track.AudioLayer;

                var deltaFrame = drag.deltaFrame;
                var deltaLane = drag.deltaLane;

                var newStart = currentStart + deltaFrame;
                if (newStart < FrameRules.MinFrame) deltaFrame -= newStart - FrameRules.MinFrame;
                var newEnd = currentEnd + deltaFrame;
                if (newEnd > frameDuration) deltaFrame -= newEnd - frameDuration;

                var newLayer = currentLayer + deltaLane;
                if (newLayer < AudioRules.MinAudioLayer) deltaLane -= newLayer - AudioRules.MinAudioLayer;
                newLayer = currentLayer + deltaLane;
                if (newLayer > AudioRules.MaxAudioLayer) deltaLane -= newLayer - AudioRules.MaxAudioLayer;

                if (deltaFrame == 0 && deltaLane == 0) continue;

                group.Add<OpLevelAudioTrackMove>().Init(audioId, deltaFrame, deltaLane);
            }

            group.Commit();
        }

        private static LevelTrack FindTrack(Level level, AudioId audioId) => level.Audio.Tracks.GetValueOrDefault(audioId);

        // ==================== Add ("+") ====================

        // Runs the registered AddAudio command, not an op of its own: toolbar, palette and this button must
        // not add a track three different ways (EditorView.OnAddObject); CanExecute comes free.
        protected override void OnAddClicked() => _commands.Execute(EditorCommandIds.AddAudio);

        // ==================== Edges / Scissors / snapping ====================

        protected override TimelineToolModeMask SupportedModes => TimelineToolModeMask.All;

        protected override TimelineToolScope ToolScope => TimelineToolScope.Audio;

        protected override void OnToolChanged(TimelineToolMode tool) => _itemsDrawer.ToolMode = tool;

        // Adds and never clears, same contract as every other timeline's - see
        // LevelTimelineView.OnMarqueeSelected for why the sticky mode is entered.
        protected override void OnMarqueeSelected(IReadOnlyList<int> ids)
        {
            for (var i = 0; i < ids.Count; i++)
            {
                if (!_bindings.TryGet(ids[i], out var audioId)) continue;
                if (_selection.IsSelected(audioId)) continue;
                _selection.Select(audioId);
            }

            if (_selection.SelectedCount > 1) _multiSelectMode.Enter();
        }

        protected override void ClearMarqueeSelection() => _selection.DeselectAll();

        protected override void OnBeatGridChanged()
        {
            _beats.RebuildGlobal();
            MarkDirty();
        }

        private void SetupToolGestures()
        {
            _itemsDrawer.ToolMode = ActiveTool;
            _itemsDrawer.GestureStarted = RebuildSnapCandidates;
            _itemsDrawer.SnapFrame = SnapFrame;
            _itemsDrawer.SnapSpanStart = SnapSpanStart;

            _itemsDrawer.ItemEdgeDragged.Subscribe(OnItemEdgeDragged).AddTo(Disposables);
            _itemsDrawer.ItemsSlipped.Subscribe(OnItemsSlipped).AddTo(Disposables);
            _itemsDrawer.ItemCut.Subscribe(OnItemCut).AddTo(Disposables);
        }

        protected override void CollectSnapFrames(List<int> buffer)
        {
            base.CollectSnapFrames(buffer);
            if (_gameData.Level == null) return;

            foreach (var pair in _items)
            {
                if (_selection.SelectedCount > 0 && _bindings.TryGet(pair.Key, out var audioId)
                                                 && _selection.IsSelected(audioId)) continue;

                TimelineSnapMath.AddCandidate(buffer, (int)math.round(pair.Value.StartX));
                TimelineSnapMath.AddCandidate(buffer, (int)math.round(pair.Value.EndX));
            }

            var markers = _gameData.Level.Game.Events.Markers;
            for (var i = 0; i < markers.Count; i++)
                TimelineSnapMath.AddCandidate(buffer, markers[i].Frame);

            _beats.CollectSnapFrames(buffer);

            TimelineSnapMath.AddCandidate(buffer, _gameData.Level.Settings.FrameDuration);
        }

        // Resizing a track's span changes how much of the clip is heard, never where the clip
        // starts inside it - that is OffsetTime's job, and the slip below is what edits it.
        private void OnItemEdgeDragged((int id, TimelineItemEdge edge, int deltaFrame) drag)
        {
            if (_gameData.Level == null) return;
            if (!_bindings.TryGet(drag.id, out var audioId)) return;

            var track = FindTrack(_gameData.Level, audioId);
            if (track == null) return;

            var span = TimelineDragMath.ResizeSpan(track.Span, drag.edge, drag.deltaFrame);
            if (span.Equals(track.Span)) return;

            var operation = _operationPool.Get<OpLevelAudioTrackSpan>();
            operation.Init(audioId, span);
            _levelEditor.Execute(operation, _gameData);
        }

        // A slip moves the clip's own playhead: content N frames later means starting N frames' worth
        // of seconds EARLIER in the clip (BuildAudioJob's mapping). A frozen track (Speed 0) cannot slip.
        private void OnItemsSlipped((int[] ids, int deltaFrame) slip)
        {
            if (_gameData.Level == null) return;
            var framerate = _gameData.Level.Settings.Fps;

            using var group = _levelEditor.BeginGroup(_operationPool, _gameData, "op_level_audio_track_offset_local_time");
            for (var i = 0; i < slip.ids.Length; i++)
            {
                if (!_bindings.TryGet(slip.ids[i], out var audioId)) continue;

                var track = FindTrack(_gameData.Level, audioId);
                if (track == null || track.Speed == 0f) continue;

                var offset = track.OffsetTime - slip.deltaFrame / (float)framerate * math.abs(track.Speed);
                offset = math.clamp(offset, AudioRules.MinOffsetTime, AudioRules.MaxOffsetTime);
                if (math.abs(offset - track.OffsetTime) < 1e-6f) continue;

                group.Add<OpLevelAudioTrackOffsetTime>().Init(audioId, offset);
            }
            group.Commit();
        }

        private void OnItemCut((int id, int frame) cut)
        {
            if (_gameData.Level == null) return;
            if (!_bindings.TryGet(cut.id, out var audioId)) return;

            var operation = _operationPool.Get<OpLevelAudioTrackSplit>();
            operation.Init(audioId, cut.frame);
            _levelEditor.Execute(operation, _gameData);
        }

        // ==================== Waveform background (TimelineItemsDrawer's item-content refresh hook) ====================

        // The mapping itself moved to AudioWaveformPainter when the Beat window's strip grew an
        // audio lane of its own - what stays here is only how THIS view finds the track behind an
        // item, which is its own id binding.

        /// <summary> Fills in a clip's waveform - see AudioWaveformPainter.Draw for the mapping and
        /// for every case that draws nothing. </summary>
        private void DrawWaveform(VisualElement content, int id)
        {
            if (_gameData.Level == null || !_bindings.TryGet(id, out var audioId))
            {
                AudioWaveformPainter.Clear(content);
                return;
            }

            AudioWaveformPainter.Draw(content, FindTrack(_gameData.Level, audioId),
                _gameData.Level.Settings.Fps, _registryManager, _waveformCache,
                _settings.Timeline.AudioWaveformColor);
        }

        // ==================== Time cursor <-> PlayData (same pattern as LevelTimelineView) ====================

        private const int TimeSyncIntervalMs = 33;

        private void SetupTimeArrowSync()
        {
            _timeArrowDrawer.CurrentFrameChanged.Subscribe(OnArrowFrameChanged).AddTo(Disposables);

            var scheduled = Root.schedule.Execute(SyncArrowFromPlayData).Every(TimeSyncIntervalMs);
            Disposable.Create(() => scheduled.Pause()).AddTo(Disposables);

            SyncArrowFromPlayData();
        }

        private void OnArrowFrameChanged(int frame)
        {
            if (_gameData.Level == null) return;

            var framerate = _gameData.Level.Settings.Fps;
            _playData.timeLevel = FrameUtils.ToTime(frame, framerate);
        }
        private void SyncArrowFromPlayData()
        {
            if (_gameData.Level == null) return;

            var frame = _playData.frameLevel;
            if (frame == _timeArrowDrawer.CurrentFrame) return;

            // WithoutNotify: this direction is the clock driving the cursor, and reporting it back
            // would have OnArrowFrameChanged snap the clock onto the frame grid - see
            // TimeArrowDrawer.SetFrameWithoutNotify.
            _timeArrowDrawer.SetFrameWithoutNotify(frame);
        }

        // ==================== ITimelineMarkerSource ====================

        int ITimelineMarkerSource.MarkerVersion => _dataVersion;
        IReadOnlyList<TimelineMarker> ITimelineMarkerSource.Markers => _markers;

        // ==================== ITimelineItemsSource ====================

        int ITimelineItemsSource.Version => unchecked(_dataVersion + _bindings.Version);

        bool ITimelineItemsSource.TryGetItem(int id, out TimelineItem item) => _items.TryGetValue(id, out item);

        string ITimelineItemsSource.GetItemText(int id)
        {
            if (!_bindings.TryGet(id, out var audioId)) return id.ToString();

            var track = _gameData.Level != null ? FindTrack(_gameData.Level, audioId) : null;
            return !string.IsNullOrEmpty(track?.Name) ? track.Name : $"Track_{audioId.value}";
        }

        // ==================== ITimelineLaneSource ====================

        int ITimelineLaneSource.Version => _dataVersion;

        // THE LANE IS A LAYER, AND A LAYER IS A NUMBER. The label used to read "Layer 3", which
        // spent the whole gutter on a word that is the same on every row - and on a phone the word
        // is all that fit, so the number it was labelling was the part that got truncated away.
        string ITimelineLaneSource.GetLaneText(int lane) => lane.ToString();

        bool ITimelineLaneSource.CenterLaneText => true;

        private void BindItem(int id, AudioId audioId)
        {
            _bindings.Bind(id, audioId);
            _audioIdToTimelineId[audioId] = id;
        }
    }
}
