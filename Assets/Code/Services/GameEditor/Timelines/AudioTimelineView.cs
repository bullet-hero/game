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
    /// <summary>
    /// Timeline for LevelTrack (audio clips), one lane per AudioLayer - structurally the same
    /// idea as LevelTimelineView (one clip per item, lane = layer, drag-to-move), just keyed by
    /// AudioId/LevelTrack instead of ObjectId/RectObject, and driven by its own AudioSelectionService
    /// instead of SelectionService. Reuses every EditorSettings drawer config LevelTimelineView
    /// uses (FrameLinesDrawerConfig/LaneLinesDrawerConfig/TimelineItemsDrawerConfig/
    /// FrameTextDrawerConfig/LaneTextDrawerConfig/TimeArrowDrawerConfig) for an identical look.
    /// No Inspector reads AudioId selection yet - that's a follow-up.
    /// </summary>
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
        private readonly TimelineBeatBinding _beats;
        private readonly TimelineBarIndex _barIndex;
        private readonly TimelineTimeFormatBinding _timeFormat;

        // Waveform backgrounds - see DrawWaveform (wired as TimelineItemsDrawer's item-content
        // refresh hook) and AudioWaveformElement (the actual Painter2D content). Cleared on every
        // level load (LevelInitialized, in InitializeImpl below), not on every AnyApplied - a
        // clip's samples don't change from ordinary edits, only from swapping/loading a level.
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
            VisualElement root)
            : base(keybindings, toolMode, contextMenu, avatar,
                BuildLaneHeightConfig(settings.Timeline.Config, settings.Timeline.AudioLaneHeight),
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
                this, DrawWaveform, gameData.Settings.GameEditor.Timeline.EdgeHandlePx);
            _frameTextDrawer = new FrameTextDrawer(settings.Timeline.FrameText, _timeFormat, _barIndex);
            _laneTextDrawer = new LaneTextDrawer(BuildLaneHeightConfig(settings.Timeline.LaneText, settings.Timeline.AudioLaneHeight), this);
            _timeArrowDrawer = new TimeArrowDrawer(settings.Timeline.TimeArrow, 0);
            _markersDrawer = new MarkersDrawer(settings.Timeline.Markers, this);

            _beatGridDrawer = new BeatGridDrawer(settings.Timeline.BeatGrid, _beats);
        }

        // Audio lanes are taller than the shared Timeline section's default (EditorSettings.Timeline.AudioLaneHeight,
        // to fit a waveform) - every laneHeight-bearing Config is a plain struct, so a full copy with just
        // that one field overridden keeps the base view's own content sizing (ConfigData.laneHeight) and
        // every drawer that positions things per-lane in agreement, instead of only some of them knowing
        // about the taller lane (which would desync scroll content height from what's actually drawn).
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
            _levelEditor.AnyApplied.Subscribe(_ => RebuildFromLevelState()).AddTo(Disposables);

            RebuildFromLevelState(); // in case a level is already loaded by the time this view initializes
        }

        // ==================== Real data ====================

        /// <summary>
        /// Full rebuild of the timeline's items/lanes from Level.Audio.Tracks. Same "full rebuild,
        /// not a diff" policy as LevelTimelineView.RebuildFromLevelState, triggered on level load
        /// and on every OperationBuffer change.
        /// </summary>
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
                AddTimelineItem(item);

                BindItem(audioIdValue, track.AudioId);
            }

            // Unlike LevelTimelineView's Layer (ValueRules range roughly [-1000, 1000], sparse -
            // only expand to fit real content), AudioLayer is a small FIXED range (AudioRules:
            // MaxFrameCount = 16 concurrent tracks, [MinAudioLayer, MaxAudioLayer] = [0, 15]) - so
            // all 16 lanes are always shown regardless of how many tracks currently use them,
            // rather than starting from ConfigData.defaultMinLane/defaultMaxLane (-10/10, tuned
            // for the much wider Layer range) and clamping down, which used to cut it to 11 lanes.
            // StartPadFrames=1 mirrors the pre-existing end-of-timeline "grid but no addable
            // content" slack (see BaseTimelineView.StartPadFrames) so the time-arrow handle isn't
            // half-clipped when parked exactly on frame 0.
            SetSizeHorizontal(_gameData.Level.Settings.FrameDuration, startPadFrames: 1);
            SetLaneRange(AudioRules.MinAudioLayer, AudioRules.MaxFrameCount);
            _timeArrowDrawer.MaxFrame = _gameData.Level.Settings.FrameDuration - 1;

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

        protected override void CancelPointerGestures() => _itemsDrawer.CancelGesture();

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

        // Drag-to-move: one OpLevelAudioTrackMove per dragged track, all of them one undo step.
        // Delta is clamped independently per track against level bounds (frame [0, FrameDuration],
        // layer [MinAudioLayer, MaxAudioLayer]) so a track already near an edge just stops there,
        // and a track left with nothing to do contributes no child at all.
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

        // THE ONLY TIMELINE WITH NOTHING ELSE TO CREATE FROM. Level and Prefab both offer their five
        // Add rows on a right-click, and this tab offers no menu at all - until now a track could be
        // added only from the toolbar's "+" three panels up, whose menu puts Audio behind a separator
        // precisely because it lands somewhere else. One row, so it runs straight away instead of
        // opening a menu of one.
        //
        // The registered command rather than an OpLevelCreateAudioTrack of its own: the toolbar, the
        // palette and this button must not be able to add a track three different ways (see
        // EditorView.OnAddObject), and CanExecute is honoured for free.
        protected override void OnAddClicked() => _commands.Execute(EditorCommandIds.AddAudio);

        // ==================== Trim / Blade / snapping ====================

        protected override TimelineToolModeMask SupportedModes => TimelineToolModeMask.All;

        protected override void OnToolChanged(TimelineToolMode tool) => _itemsDrawer.ToolMode = tool;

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
            _itemsDrawer.ItemBladed.Subscribe(OnItemBladed).AddTo(Disposables);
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

        // The audio half of a slip is one field: the clip's own playhead. At frame f a track has
        // travelled OffsetTime + f/framerate*|Speed| seconds into the clip (BuildAudioJob's mapping,
        // see DrawWaveform below), so dragging the content N frames later means starting that many
        // seconds EARLIER inside the clip. A frozen track (Speed 0) plays one instant forever and
        // has nothing to slip.
        private void OnItemsSlipped((int[] ids, int deltaFrame) slip)
        {
            if (_gameData.Level == null) return;
            var framerate = _gameData.Level.Settings.Framerate;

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

        private void OnItemBladed((int id, int frame) cut)
        {
            if (_gameData.Level == null) return;
            if (!_bindings.TryGet(cut.id, out var audioId)) return;

            var operation = _operationPool.Get<OpLevelAudioTrackSplit>();
            operation.Init(audioId, cut.frame);
            _levelEditor.Execute(operation, _gameData);
        }

        // ==================== Waveform background (TimelineItemsDrawer's item-content refresh hook) ====================

        /// <summary>
        /// Fills in a clip's waveform, respecting LevelTrack.OffsetTime/Speed and the clip's own
        /// length - the same mapping BuildAudioJob plays back: at frame f (relative to the track's
        /// span start) the track has travelled OffsetTime + f/framerate * |Speed| seconds into the
        /// clip from its own starting edge, which is the clip's start forwards and the clip's END
        /// backwards. That's only valid while the resulting position sits inside [0, clip.length] -
        /// a negative OffsetTime means playback doesn't reach that edge until some frames into the
        /// track (silence before that, nothing drawn), and if the clip runs out before the track's
        /// own span ends, nothing is drawn past that either. A reversed track therefore draws the
        /// same range mirrored; Speed 0 freezes the playhead on one instant, which has no waveform.
        /// Draws nothing (Clear) if the track has no resource, the resource's clip can't be found, or
        /// the clip's samples can't be read (see AudioWaveformCache.TryGetPeaks).
        /// </summary>
        private void DrawWaveform(VisualElement content, int id)
        {
            var waveform = content.Q<AudioWaveformElement>();
            if (waveform == null)
            {
                waveform = new AudioWaveformElement();
                content.Add(waveform);
            }

            if (_gameData.Level == null || !_bindings.TryGet(id, out var audioId))
            {
                waveform.ClearWaveform();
                return;
            }

            var track = FindTrack(_gameData.Level, audioId);
            if (track == null || !track.AudioResourceId.IsValid() ||
                !_registryManager.Audios.TryGetClip(track.AudioResourceId, out var clip) ||
                !_waveformCache.TryGetPeaks(clip, out var peaks))
            {
                waveform.ClearWaveform();
                return;
            }

            var framerate = _gameData.Level.Settings.Framerate;
            var trackFrames = (float)track.Span.FrameDuration;
            var speed = track.Speed;
            if (speed == 0f)
            {
                waveform.ClearWaveform();
                return;
            }

            // Inverse of BuildAudioJob's mapping, and it is direction-agnostic: what advances with
            // the track is the distance travelled from its own starting edge of the clip, which
            // grows at |Speed| either way. Only which edge that is differs, and ToClipTime below is
            // where that lands.
            var framesPerClipSecond = framerate / math.abs(speed);
            var frameAtClipStart = -track.OffsetTime * framesPerClipSecond;
            var frameAtClipEnd = (clip.length - track.OffsetTime) * framesPerClipSecond;

            var validStartFrame = math.max(0f, frameAtClipStart);
            var validEndFrame = math.min(trackFrames, frameAtClipEnd);
            if (validStartFrame >= validEndFrame)
            {
                waveform.ClearWaveform();
                return;
            }

            var startFrac = validStartFrame / trackFrames;
            var endFrac = validEndFrame / trackFrames;

            // Descending for a reversed track - the waveform is drawn mirrored, which is what it
            // actually sounds like (AudioWaveformElement orders its buckets for exactly this).
            var startClipTime = ToClipTime(track.OffsetTime + validStartFrame / framerate * math.abs(speed));
            var endClipTime = ToClipTime(track.OffsetTime + validEndFrame / framerate * math.abs(speed));

            float ToClipTime(float travelled) => speed < 0f ? clip.length - travelled : travelled;

            waveform.SetData(peaks, startFrac, endFrac, startClipTime, endClipTime, _settings.Timeline.AudioWaveformColor);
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

            var framerate = _gameData.Level.Settings.Framerate;
            _playData.timeLevel = frame / (float)framerate;
        }
        private void SyncArrowFromPlayData()
        {
            if (_gameData.Level == null) return;

            var framerate = _gameData.Level.Settings.Framerate;
            var frame = (int)math.round(_playData.timeLevel * framerate);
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

        string ITimelineLaneSource.GetLaneText(int lane) => $"Layer {lane}";

        private void BindItem(int id, AudioId audioId)
        {
            _bindings.Bind(id, audioId);
            _audioIdToTimelineId[audioId] = id;
        }
    }
}
