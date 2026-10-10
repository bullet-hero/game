using System;
using System.Collections.Generic;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Operations.Beat;
using BH.GameEditor.Utils;
using BH.GameEditor.Services;
using BH.SDK.Models.Events;
using BH.SDK.Rules;
using BH.Shared.Utils;
using BH.SDK.Utils;
using BH.Services.GameEditor.Agent;
using BH.Services.GameEditor.Models;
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
using BH.Shared.Localization;

namespace BH.Services.GameEditor.Timelines
{
    // The twelve post-processing lane names stay ENGLISH (GetTrackDisplayName): they name URP effects
    // authors know by those names; the group headers and every other lane are translated.

    /// <summary> Level-wide editor of every non-object keyframe track (GameEvents with editor-only Markers,
    /// CameraEvents, PostProcessingEvents, PlayerEvents) and the Beat lane, in GLOBAL frames; structural
    /// Add/Remove/Move only. Lanes sit under header lanes (IsHeaderLane), a grouping aid with no collapse.
    /// </summary>
    public class EventsTimelineView : BaseTimelineView, ITimelineItemsSource, ITimelineLaneSource,
        ITimelineKeyNavigation
    {
        // Visual width of a point marker, in frame-units - see LocalTimelineView.PointWidthFrames.
        private const float PointWidthFrames = 1f;

        // Beat segments take an id band of their own: an id says which kind it is and carries the segment's
        // start frame. 2^24 is far above any keyframe count and FrameRules.MaxFrameDuration.
        private const int BeatIdBase = 1 << 24;

        // Which of Groups the beat lane belongs to - the level's own annotations.
        private const int BeatGroupIndex = 0;

        private readonly struct GroupDef
        {
            /// <summary>A localization KEY, resolved where the header is drawn.</summary>
            public readonly string Name;

            public readonly KeyTrack[] Tracks;

            public GroupDef(string name, KeyTrack[] tracks)
            {
                Name = name;
                Tracks = tracks;
            }
        }

        private static readonly GroupDef[] Groups =
        {
            new("editor_events-timeline_group_game", new[]
            {
                KeyTrack.Marker, KeyTrack.Checkpoint, KeyTrack.ScreenLimit,
                KeyTrack.Background, KeyTrack.Theme,
            }),
            new("editor_events-timeline_group_camera", new[]
            {
                KeyTrack.CameraPosition, KeyTrack.CameraRotation, KeyTrack.CameraZoom,
                KeyTrack.CameraPivot, KeyTrack.CameraShake,
            }),
            new("editor_events-timeline_group_post-processing", new[]
            {
                KeyTrack.Bloom, KeyTrack.Chromatic, KeyTrack.Vignette, KeyTrack.Lens,
                KeyTrack.Grain, KeyTrack.MotionBlur, KeyTrack.ColorCurves,
                KeyTrack.LiftGammaGain, KeyTrack.ShadowsMidtonesHighlights,
                KeyTrack.WhiteBalance, KeyTrack.AnalogGlitch, KeyTrack.DigitalGlitch,
            }),
            new("editor_events-timeline_group_player", new[]
            {
                KeyTrack.PlayerVisible, KeyTrack.PlayerControl, KeyTrack.PlayerCollision,
                KeyTrack.PlayerSize, KeyTrack.PlayerSpeed,
            }),
        };

        // One entry per lane, rebuilt on every level (re)load. Three kinds, not two: a group
        // header/spacer, a keyframe track, and the beat lane - whose items are the only ones here
        // that carry a real span (see the class header).
        private readonly struct LaneInfo
        {
            public readonly int GroupIndex;
            public readonly KeyTrack? Track;
            public readonly bool IsBeatLane;

            public LaneInfo(int groupIndex, KeyTrack? track, bool isBeatLane = false)
            {
                GroupIndex = groupIndex;
                Track = track;
                IsBeatLane = isBeatLane;
            }

            public bool IsHeader => Track == null && !IsBeatLane;
        }

        private readonly GameData _gameData;
        private readonly ILocalizedText _text;
        private readonly PlayData _playData;
        private readonly KeySelectionService _keySelection;
        private readonly LevelEditor _levelEditor;
        private readonly OperationPool _operationPool;
        private readonly PlayerService _playerService;
        private readonly MultiSelectModeService _multiSelectMode;
        private readonly BeatSelectionService _beatSelection;
        private readonly EditorPanelsService _panels;

        private readonly FrameLinesDrawer _frameLinesDrawer;
        private readonly LaneLinesDrawer _laneLinesDrawer;
        private readonly TimelineItemsDrawer _itemsDrawer;
        private readonly FrameTextDrawer _frameTextDrawer;
        private readonly LaneTextDrawer _laneTextDrawer;
        private readonly TimeArrowDrawer _timeArrowDrawer;
        private readonly BeatGridDrawer _beatGridDrawer;
        private readonly TimelineMarqueeDrawer _marqueeDrawer;
        private readonly TimelineBeatBinding _beats;
        private readonly TimelineBarIndex _barIndex;
        private readonly TimelineTimeFormatBinding _timeFormat;

        private readonly Dictionary<int, TimelineItem> _items = new();
        private readonly TimelineBindings<KeyId> _bindings = new();
        private readonly Dictionary<KeyId, int> _keyIdToTimelineId = new();
        private readonly List<LaneInfo> _lanes = new();
        private readonly List<int> _frameBuffer = new();

        // Marker frame -> its authored colour (CollectFrames), read by GetItemTint: the one lane whose
        // points differ in colour.
        private readonly Dictionary<int, Color> _markerColors = new();

        // Which lane the beat segments sit on, resolved once per rebuild - every beat item needs it,
        // and it moves whenever the lane layout does.
        private int _beatLane = -1;

        private int _dataVersion;

        /// <summary> Current playhead frame. See TimeArrowDrawer.CurrentFrame/SetFrame. </summary>
        public int CurrentFrame => _timeArrowDrawer.CurrentFrame;

        public void SetCurrentFrame(int frame) => _timeArrowDrawer.SetFrame(frame);

        public EventsTimelineView(GameData gameData, PlayData playData, KeySelectionService keySelection,
            BeatSelectionService beatSelection, EditorPanelsService panels,
            EditorSettings settings, KeybindingsService keybindings, MultiSelectModeService multiSelectMode,
            TimelineToolModeService toolMode, LevelEditor levelEditor,
            OperationPool operationPool, PlayerService playerService, ContextMenuView contextMenu,
            EditorAvatarService avatar, ILocalizedText text, PlayheadScrubTracker scrubTracker, VisualElement root)
            : base(keybindings, toolMode, contextMenu, avatar, settings.Timeline.EventsConfig,
                settings.Timeline,
                gameData.Settings.GameEditor.Timeline.SnapThresholdPx,
                gameData.Settings.GameEditor.Selection.LongPressMoveThreshold, root)
        {
            _gameData = gameData;
            _text = text;
            _playData = playData;
            _keySelection = keySelection;
            _levelEditor = levelEditor;
            _operationPool = operationPool;
            _playerService = playerService;
            _multiSelectMode = multiSelectMode;
            _beatSelection = beatSelection;
            _panels = panels;

            // Drawn here too, even though the beat lane already shows the segments themselves: what
            // an author does on this timeline is put camera punches and theme switches ON the beat,
            // and a segment's bar says where the tempo runs, not where its beats fall.
            _beats = new TimelineBeatBinding(gameData, toolMode);
            _barIndex = new TimelineBarIndex(_beats);
            _timeFormat = new TimelineTimeFormatBinding(gameData);

            _frameLinesDrawer = new FrameLinesDrawer(settings.Timeline.FrameLines, _timeFormat, _barIndex);
            // `this` as ITimelineLaneSource - lets LaneLinesDrawer skip the center line on header/spacer lanes.
            _laneLinesDrawer = new LaneLinesDrawer(settings.Timeline.EventsLaneLines, this);
            // Beat segments are the one thing here with a real span, so they alone keep their width
            // in frames; every keyframe point keeps its width in pixels (see IsPointItem there).
            _itemsDrawer = new TimelineItemsDrawer(settings.Timeline.EventsItems, this,
                edgeScrollDelaySeconds: settings.Timeline.EdgeScrollDelaySeconds)
            {
                PointWidthPx = settings.Timeline.EventsItems.laneHeight,
            };
            _frameTextDrawer = new FrameTextDrawer(settings.Timeline.FrameText, _timeFormat, _barIndex);
            _laneTextDrawer = new LaneTextDrawer(settings.Timeline.EventsLaneText, this);
            _timeArrowDrawer = new TimeArrowDrawer(settings.Timeline.TimeArrow, FrameRules.MinFrame);
            Disposables.Add(scrubTracker.Bind(this, _timeArrowDrawer));

            _beatGridDrawer = new BeatGridDrawer(settings.Timeline.BeatGrid, _beats);

            // This timeline's own grid (EventsItems), not the shared one - its lanes are 26 tall.
            _marqueeDrawer = new TimelineMarqueeDrawer(settings.Timeline.Marquee
                .WithGrid(settings.Timeline.EventsItems.pixelsPerFrame,
                    settings.Timeline.EventsItems.laneHeight));
        }

        protected override ITimelineTimeFormatSource TimeFormat => _timeFormat;

        // HALF A NOTCH, because these lanes are the shortest in the editor and a full one walked past
        // whole groups of tracks at a time. It is the rung this timeline reads the wheel at; the
        // pinch, the scrollbar and the keyboard are untouched by it.
        protected override float WheelScrollScale => 0.5f;

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            // Same registration order (= z-order) as LevelTimelineView/LocalTimelineView.
            RegisterDrawer(_frameLinesDrawer);
            RegisterDrawer(_laneLinesDrawer);
            RegisterDrawer(_beatGridDrawer);
            RegisterDrawer(_itemsDrawer);
            RegisterDrawer(_frameTextDrawer);
            RegisterDrawer(_laneTextDrawer);
            RegisterDrawer(_timeArrowDrawer);
            RegisterMarquee(_marqueeDrawer);
            SetTimeArrow(_timeArrowDrawer);

            _bindings.AddTo(Disposables);
            _bindings.OnChanged.Subscribe(_ => MarkDirty()).AddTo(Disposables);

            SetupKeyCrud();
            SetupKeySelection();

            SetupTimeArrowSync();

            _playerService.LevelInitialized.Subscribe(_ => RebuildAll()).AddTo(Disposables);
            _levelEditor.AnyApplied.Subscribe(_ => RebuildOrDefer()).AddTo(Disposables);

            RebuildAll(); // in case a level is already loaded by the time this view initializes
        }

        // ==================== Rebuild (lane layout + one TimelineItem per existing keyframe) ====================

        protected override void RebuildData() => RebuildAll();

        private void RebuildAll()
        {
            if (_gameData.Level == null || !_gameData.LevelState.Initialized) return;

            RebuildLaneLayout();

            ClearTimeline();
            _items.Clear();
            _bindings.Clear();
            _keyIdToTimelineId.Clear();

            SetLaneRange(0, _lanes.Count);
            // +1 start pad mirrors PointWidthFrames so a point sitting exactly on frame 0 isn't
            // half-clipped by the ScrollView's own left edge (see BaseTimelineView.StartPadFrames).
            SetSizeHorizontal(_gameData.Level.Settings.FrameDuration,
                startPadFrames: Mathf.CeilToInt(PointWidthFrames),
                endPadFrames: Mathf.CeilToInt(PointWidthFrames));
            _timeArrowDrawer.MaxFrame = FrameRules.LastFrameOf(_gameData.Level.Settings.FrameDuration);

            _beatLane = -1;
            for (var lane = 0; lane < _lanes.Count; lane++)
                if (_lanes[lane].IsBeatLane)
                {
                    _beatLane = lane;
                    break;
                }

            RebuildBeatItems();
            _beats.RebuildGlobal();

            var nextId = 0;
            for (var lane = 0; lane < _lanes.Count; lane++)
            {
                var info = _lanes[lane];
                if (info.IsHeader || info.IsBeatLane) continue; // spacer/group-header row - no items

                var track = info.Track.Value;
                CollectFrames(track, _frameBuffer);
                foreach (var frame in _frameBuffer)
                {
                    var id = nextId++;
                    var item = new TimelineItem(id, frame - PointWidthFrames * 0.5f, PointWidthFrames, lane);
                    var keyId = KeyId.Event((int)track, frame);
                    _items[id] = item;
                    BindItem(id, keyId);

                    // Same ephemeral-id resync as LocalTimelineView.RebuildTracks - ids are
                    // regenerated from scratch on every rebuild, so a stale :checked left over from
                    // a differently-numbered id must be explicitly resynced against KeySelectionService.
                    _itemsDrawer.SetItemSelected(id, _keySelection.IsSelected(keyId));
                }
            }

            // Both producers above (RebuildBeatItems and this loop) fill _items; the index is
            // replaced from it once, here.
            RebuildTimeline(_items.Values);

            unchecked
            {
                _dataVersion++;
            }
        }

        // Beat segments are CLIPS (real span, trimmable, cuttable); the id carries the start frame, a
        // segment's identity everywhere (BeatIdBase).
        private void RebuildBeatItems()
        {
            if (_beatLane < 0 || _gameData.Level == null) return;

            var beats = _gameData.Level.Game.Events.Beats;
            for (var i = 0; i < beats.Count; i++)
            {
                var segment = beats[i];
                if (segment == null) continue;

                var span = segment.Span;
                var id = BeatIdBase + span.StartFrame;
                var item = new TimelineItem(id, span.StartFrame, span.FrameDuration, _beatLane);

                _items[id] = item;

                // Ids are rebuilt from scratch on every pass, so a stale :checked from a previous
                // numbering has to be resynced against the selection - same as the keyframe points.
                _itemsDrawer.SetItemSelected(id, _beatSelection.IsSelected(span.StartFrame));
            }
        }

        private static bool IsBeatItem(int id) => id >= BeatIdBase;
        private static int BeatStartFrame(int id) => id - BeatIdBase;

        private bool TryGetBeatSegment(int id, out BeatSegment segment)
        {
            segment = null;
            if (!IsBeatItem(id) || _gameData.Level == null) return false;

            return BeatSegmentUtils.TryFind(_gameData.Level.Game.Events.Beats, BeatStartFrame(id), out segment);
        }

        private void RebuildLaneLayout()
        {
            _lanes.Clear();
            for (var g = 0; g < Groups.Length; g++)
            {
                _lanes.Add(new LaneInfo(g, null)); // header/spacer row for this group

                // The beat lane opens Game Events: it is the level's tempo map, which is what every
                // other annotation on this timeline is placed against.
                if (g == BeatGroupIndex) _lanes.Add(new LaneInfo(g, null, isBeatLane: true));

                var tracks = Groups[g].Tracks;
                for (var t = 0; t < tracks.Length; t++)
                    _lanes.Add(new LaneInfo(g, tracks[t]));
            }
        }

        private void CollectFrames(KeyTrack track, List<int> buffer)
        {
            buffer.Clear();
            ref var levelState = ref _gameData.LevelState;

            switch (track)
            {
                case KeyTrack.Marker:
                    // Editor-only data (GameEvents.Markers): read straight off the SDK level, not
                    // LevelState. This lane's per-item colours are filled here too.
                    _markerColors.Clear();
                    foreach (var marker in _gameData.Level.Game.Events.Markers)
                    {
                        buffer.Add(marker.Frame);
                        var color4 = marker.Color4;
                        _markerColors[marker.Frame] = color4 == null
                            ? Color.white
                            : new Color(color4.R, color4.G, color4.B, color4.A);
                    }

                    break;
                case KeyTrack.Checkpoint: CollectKeys(levelState.Player.Checkpoints, buffer); break;
                case KeyTrack.ScreenLimit: CollectKeys(levelState.Camera.ScreenLimits, buffer); break;
                case KeyTrack.Background: CollectKeys(levelState.Camera.Backgrounds, buffer); break;
                case KeyTrack.Theme: CollectKeys(levelState.Themes.Keyframes, buffer); break;

                case KeyTrack.CameraPosition: CollectKeys(levelState.Camera.Positions, buffer); break;
                case KeyTrack.CameraRotation: CollectKeys(levelState.Camera.Rotations, buffer); break;
                case KeyTrack.CameraZoom: CollectKeys(levelState.Camera.Zooms, buffer); break;
                case KeyTrack.CameraPivot: CollectKeys(levelState.Camera.Pivots, buffer); break;
                case KeyTrack.CameraShake: CollectKeys(levelState.Camera.Shakes, buffer); break;

                case KeyTrack.Bloom: CollectKeys(levelState.PostProcessing.Blooms, buffer); break;
                case KeyTrack.Chromatic: CollectKeys(levelState.PostProcessing.Chromatics, buffer); break;
                case KeyTrack.Vignette: CollectKeys(levelState.PostProcessing.Vignettes, buffer); break;
                case KeyTrack.Lens: CollectKeys(levelState.PostProcessing.Lenses, buffer); break;
                case KeyTrack.Grain: CollectKeys(levelState.PostProcessing.Grains, buffer); break;
                case KeyTrack.MotionBlur: CollectKeys(levelState.PostProcessing.MotionBlurs, buffer); break;
                case KeyTrack.ColorCurves: CollectKeys(levelState.PostProcessing.ColorCurveses, buffer); break;
                case KeyTrack.LiftGammaGain: CollectKeys(levelState.PostProcessing.LiftGammaGains, buffer); break;
                case KeyTrack.ShadowsMidtonesHighlights:
                    CollectKeys(levelState.PostProcessing.ShadowsMidtonesHighlightses, buffer); break;
                case KeyTrack.WhiteBalance: CollectKeys(levelState.PostProcessing.WhiteBalances, buffer); break;
                case KeyTrack.AnalogGlitch: CollectKeys(levelState.PostProcessing.AnalogGlitches, buffer); break;
                case KeyTrack.DigitalGlitch: CollectKeys(levelState.PostProcessing.DigitalGlitches, buffer); break;

                case KeyTrack.PlayerVisible: CollectKeys(levelState.Player.Visibles, buffer); break;
                case KeyTrack.PlayerControl: CollectKeys(levelState.Player.Controls, buffer); break;
                case KeyTrack.PlayerCollision: CollectKeys(levelState.Player.Collisions, buffer); break;
                case KeyTrack.PlayerSize: CollectKeys(levelState.Player.Sizes, buffer); break;
                case KeyTrack.PlayerSpeed: CollectKeys(levelState.Player.Speeds, buffer); break;

                default: throw new ArgumentOutOfRangeException(nameof(track), track, null);
            }
        }

        private static void CollectKeys<TValue>(NativeSortedList<int, TValue> list, List<int> buffer)
            where TValue : unmanaged
        {
            for (var i = 0; i < list.Length; i++)
                buffer.Add(list.GetKeyAtIndex(i));
        }

        private void BindItem(int id, KeyId keyId)
        {
            _bindings.Bind(id, keyId);
            _keyIdToTimelineId[keyId] = id;
        }

        // Half translated on purpose: the post-processing lane names stay English, everything else takes a
        // key with the English below as the fallback.
        private string GetTrackDisplayName(KeyTrack track)
            => _text.GetOr("editor_events-timeline_track_" + EnumKeys.ToKebabCase(track.ToString()),
                TrackFallback(track));

        private static string TrackFallback(KeyTrack track) => track switch
        {
            KeyTrack.Marker => "Marker",
            KeyTrack.Checkpoint => "Checkpoint",
            KeyTrack.ScreenLimit => "Screen Limit",
            KeyTrack.Background => "Background",
            KeyTrack.Theme => "Theme",

            KeyTrack.CameraPosition => "Position",
            KeyTrack.CameraRotation => "Rotation",
            KeyTrack.CameraZoom => "Zoom",
            KeyTrack.CameraPivot => "Pivot",
            KeyTrack.CameraShake => "Shake",

            KeyTrack.Bloom => "Bloom",
            KeyTrack.Chromatic => "Chromatic Aberration",
            KeyTrack.Vignette => "Vignette",
            KeyTrack.Lens => "Lens Distortion",
            KeyTrack.Grain => "Film Grain",
            KeyTrack.MotionBlur => "Motion Blur",
            KeyTrack.ColorCurves => "Color Curves",
            KeyTrack.LiftGammaGain => "Lift Gamma Gain",
            KeyTrack.ShadowsMidtonesHighlights => "Shadows Midtones Highlights",
            KeyTrack.WhiteBalance => "White Balance",
            KeyTrack.AnalogGlitch => "Analog Glitch",
            KeyTrack.DigitalGlitch => "Digital Glitch",

            KeyTrack.PlayerVisible => "Visible",
            KeyTrack.PlayerControl => "Control",
            KeyTrack.PlayerCollision => "Collision",
            KeyTrack.PlayerSize => "Size",
            KeyTrack.PlayerSpeed => "Speed",

            _ => track.ToString(),
        };

        // All three, but only the beat lane can honour the last two - see SetupKeyCrud's
        // SpanToolsAllowed. A per-timeline mask cannot express "this lane yes, those lanes no",
        // which is exactly why that per-item veto exists.
        protected override TimelineToolModeMask SupportedModes => TimelineToolModeMask.All;

        protected override TimelineToolScope ToolScope => TimelineToolScope.Events;

        protected override void OnToolChanged(TimelineToolMode tool) => _itemsDrawer.ToolMode = tool;

        // Two selections on one timeline and the inspector shows one: keys win (ResolveMixedTarget) and the
        // loser is cleared, as OnPointClicked does one item at a time.
        protected override void OnMarqueeSelected(IReadOnlyList<int> ids)
        {
            var anyKeys = false;
            var anyBeats = false;
            for (var i = 0; i < ids.Count; i++)
            {
                if (IsBeatItem(ids[i])) anyBeats = true;
                else anyKeys = true;
            }

            switch (TimelineMarqueeMath.ResolveMixedTarget(anyKeys, anyBeats))
            {
                case TimelineMarqueeMath.MarqueeTarget.Keys:
                    _beatSelection.DeselectAll();
                    for (var i = 0; i < ids.Count; i++)
                    {
                        if (IsBeatItem(ids[i])) continue;
                        if (!_bindings.TryGet(ids[i], out var keyId)) continue;
                        if (_keySelection.IsSelected(keyId)) continue;
                        _keySelection.Select(keyId);
                    }

                    if (_keySelection.SelectedCount > 1) _multiSelectMode.Enter();

                    // AFTER the selection, never before - see OnPointClicked for what asking first
                    // costs (the Keyframe tab is hidden while its placeholder is up).
                    if (_keySelection.SelectedCount > 0) _panels.SetRightPanelTab(RightPanelTab.Keyframe);
                    break;

                case TimelineMarqueeMath.MarqueeTarget.Beats:
                    _keySelection.DeselectAll();
                    for (var i = 0; i < ids.Count; i++)
                    {
                        if (!IsBeatItem(ids[i])) continue;

                        var startFrame = BeatStartFrame(ids[i]);
                        if (_beatSelection.IsSelected(startFrame)) continue;
                        _beatSelection.Select(startFrame);
                    }

                    if (_beatSelection.SelectedCount > 1) _multiSelectMode.Enter();
                    if (_beatSelection.SelectedCount > 0) _panels.SetRightPanelTab(RightPanelTab.Beat);
                    break;

                case TimelineMarqueeMath.MarqueeTarget.None:
                default:
                    break;
            }
        }

        // Both, because both are this timeline's - and they are cleared together even though they
        // are only ever filled apart.
        protected override void ClearMarqueeSelection()
        {
            _keySelection.DeselectAll();
            _beatSelection.DeselectAll();
        }

        protected override void OnBeatGridChanged()
        {
            _beats.RebuildGlobal();
            MarkDirty();
        }

        // Global frames throughout - this timeline draws the level's own event tracks, which are
        // not local to anything.
        protected override void CollectSnapFrames(List<int> buffer)
        {
            base.CollectSnapFrames(buffer);
            if (_gameData.Level == null) return;

            var markers = _gameData.Level.Game.Events.Markers;
            for (var i = 0; i < markers.Count; i++)
                TimelineSnapMath.AddCandidate(buffer, markers[i].Frame);

            // A beat segment's own two edges: placing a keyframe exactly where a tempo section
            // starts is the most common thing an author does on this timeline.
            var beats = _gameData.Level.Game.Events.Beats;
            for (var i = 0; i < beats.Count; i++)
            {
                if (beats[i] == null) continue;
                TimelineSnapMath.AddCandidate(buffer, beats[i].Span.StartFrame);
                TimelineSnapMath.AddCandidate(buffer, beats[i].Span.EndFrame);
            }

            _beats.CollectSnapFrames(buffer);

            TimelineSnapMath.AddCandidate(buffer, FrameRules.LastFrameOf(_gameData.Level.Settings.FrameDuration));
        }

        // ==================== Keyframe selection (KeySelectionService, event-domain keys) ====================

        private void SetupKeySelection()
        {
            _keySelection.OnAdd.Subscribe(OnKeySelectionAdd).AddTo(Disposables);
            _keySelection.OnRemove.Subscribe(OnKeySelectionRemove).AddTo(Disposables);
        }

        private void OnKeySelectionAdd(KeyId key)
        {
            if (_keyIdToTimelineId.TryGetValue(key, out var id))
                _itemsDrawer.SetItemSelected(id, true);
        }

        private void OnKeySelectionRemove(KeyId key)
        {
            if (_keyIdToTimelineId.TryGetValue(key, out var id))
                _itemsDrawer.SetItemSelected(id, false);
        }

        // ==================== Arrow navigation (see BaseTimelineView) ====================

        // Both selections navigate through the same items, so an arrow crosses from the Beat lane into the
        // tracks and back; NavigateToItem applies the click's exclusivity.
        protected override void CollectNavigationItems(List<TimelineItem> buffer)
        {
            foreach (var pair in _items)
                buffer.Add(pair.Value);
        }

        protected override void CollectNavigationOrigins(List<TimelineItem> buffer)
        {
            foreach (var key in _keySelection.SelectedKeys)
            {
                if (_keyIdToTimelineId.TryGetValue(key, out var id) && _items.TryGetValue(id, out var item))
                    buffer.Add(item);
            }

            foreach (var startFrame in _beatSelection.SelectedStartFrames)
            {
                if (_items.TryGetValue(BeatIdBase + startFrame, out var item))
                    buffer.Add(item);
            }
        }

        protected override void NavigateToItem(int id)
        {
            if (IsBeatItem(id))
            {
                _keySelection.DeselectAll();
                _beatSelection.DeselectAll();
                _beatSelection.Select(BeatStartFrame(id));
                _panels.SetRightPanelTab(RightPanelTab.Beat); // same courtesy a click on it does
                return;
            }

            if (!_bindings.TryGet(id, out var keyId)) return;

            _beatSelection.DeselectAll();
            _keySelection.DeselectAll();
            _keySelection.Select(keyId);
        }

        // ==================== Keyframe CRUD (structural Add/Remove/Move via LevelKeyOperationTypes) ====================

        private void SetupKeyCrud()
        {
            _itemsDrawer.ItemClicked.Subscribe(OnPointClicked).AddTo(Disposables);
            _itemsDrawer.EmptyAreaClicked.Subscribe(OnEmptyLaneClicked).AddTo(Disposables);
            _itemsDrawer.ItemsDragged.Subscribe(OnItemsDragged).AddTo(Disposables);

            // Edges and Scissors act on the Beat lane alone (every other item is a keyframe point);
            // SpanToolsAllowed degrades them to Selection elsewhere.
            _itemsDrawer.SpanToolsAllowed = IsBeatItem;
            _itemsDrawer.ItemClass = id => IsBeatItem(id) ? BeatItemClass : null;
            _itemsDrawer.IsPointItem = id => !IsBeatItem(id);
            _itemsDrawer.ToolMode = ActiveTool;

            _itemsDrawer.GestureStarted = RebuildSnapCandidates;
            _itemsDrawer.SnapFrame = SnapFrame;
            _itemsDrawer.SnapSpanStart = SnapSpanStart;

            _itemsDrawer.ItemEdgeDragged.Subscribe(OnItemEdgeDragged).AddTo(Disposables);
            _itemsDrawer.ItemsSlipped.Subscribe(OnItemsSlipped).AddTo(Disposables);
            _itemsDrawer.ItemCut.Subscribe(OnItemCut).AddTo(Disposables);

            _beatSelection.OnAdd.Subscribe(start => _itemsDrawer.SetItemSelected(BeatIdBase + start, true))
                .AddTo(Disposables);
            _beatSelection.OnRemove.Subscribe(start => _itemsDrawer.SetItemSelected(BeatIdBase + start, false))
                .AddTo(Disposables);
        }

        private void OnPointClicked(int id)
        {
            if (IsBeatItem(id))
            {
                if (_multiSelectMode.ModifierHeld) _multiSelectMode.Enter();
                SelectBeat(id, _multiSelectMode.AdditiveClick);
                return;
            }

            if (!_bindings.TryGet(id, out var keyId)) return;

            // Keyframes and beat segments are two selections on one timeline, and the inspector can
            // only show one of them - so picking either drops the other, the same exclusivity
            // objects and keyframes already have.
            _beatSelection.DeselectAll();

            if (_multiSelectMode.ModifierHeld) _multiSelectMode.Enter();

            if (EditorInputRoles.ResolveSelectionClick(_multiSelectMode.AdditiveClick) == SelectionClickAction.Toggle)
            {
                _keySelection.ToggleSelect(keyId);
            }
            else if (_keySelection.IsSelected(keyId))
            {
                // Clicking the already-selected key again deselects it instead of re-selecting
                // the same thing (a no-op plain DeselectAll+Select wouldn't visibly toggle off).
                _keySelection.Deselect(keyId);
            }
            else
            {
                _keySelection.DeselectAll();
                _keySelection.Select(keyId);
            }

            // AFTER the selection, never before: EditorPanelsService moves the selection off a hidden tab
            // and the Keyframe tab is hidden while its placeholder is up. Gated on the key being selected.
            if (_keySelection.IsSelected(keyId))
                _panels.SetRightPanelTab(RightPanelTab.Keyframe);
        }

        // Neither a keyframe nor a beat segment carries a menu of its own - see
        // BaseTimelineView.OpenContextMenu. Both are drag targets, and the segments additionally take
        // Edges and Scissors, so a press competing for them competes with the gesture.
        protected override void CancelItemGestures() => _itemsDrawer.CancelGesture();

        protected override bool IsOverItem(float2 contentPosition)
            => _itemsDrawer.TryGetItemAt(contentPosition, out _);

        // Click-to-select for a beat segment. Same policy the keyframes use (a plain click replaces,
        // Ctrl toggles, clicking the only selected one drops it), routed through the segment's own
        // selection service.
        private void SelectBeat(int id, bool additive)
        {
            var startFrame = BeatStartFrame(id);
            _keySelection.DeselectAll();

            // Picking a segment opens its inspector, the same courtesy PrefabTimelineView does for a
            // template object: the tab is only available while something is selected, so leaving the
            // author to find it themselves means the click appears to do nothing but highlight.
            _panels.SetRightPanelTab(RightPanelTab.Beat);

            if (EditorInputRoles.ResolveSelectionClick(additive) == SelectionClickAction.Toggle)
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

        // Click on empty lane space -> add a new keyframe at that (frame, track), then select it.
        private void OnEmptyLaneClicked((float frame, int lane) click)
        {
            if (_gameData.Level == null) return;
            if (click.lane < 0 || click.lane >= _lanes.Count) return;

            var info = _lanes[click.lane];
            if (info.IsBeatLane)
            {
                CreateBeatAt(click.frame);
                return;
            }

            if (info.IsHeader) return;

            var track = info.Track.Value;
            var frame = Mathf.Clamp(TimelineItemGeometry.ToFrameCell(click.frame), FrameRules.MinFrame,
                FrameRules.LastFrameOf(_gameData.Level.Settings.FrameDuration));
            var keyId = KeyId.Event((int)track, frame);

            if (_keyIdToTimelineId.ContainsKey(keyId)) return; // already a key there

            // ExecuteAdd can refuse (e.g. Theme with no themes): select only when a key was created, or a
            // Delete on the phantom selection would remove a frame that was never inserted (list[-1]).
            if (!ExecuteAdd(track, frame)) return;

            _keySelection.DeselectAll();
            _keySelection.Select(keyId);
        }

        // Vertical drag is disabled at the drawer level (EditorSettings.Timeline.EventsItems
        // .allowVerticalDrag = false) - lanes here are level-global tracks, not something a keyframe
        // can move between - so drag.deltaLane is always 0 here and only Frame ever needs applying.
        private void OnItemsDragged((int[] ids, int deltaFrame, int deltaLane) drag)
        {
            if (_gameData.Level == null || drag.deltaFrame == 0) return;

            // Beat segments are dragged as whole spans through their own operation, so they are
            // handled first and taken out of the keyframe batch below - one drag never mixes the two,
            // since selecting either kind clears the other.
            if (TryDragBeats(drag.ids, drag.deltaFrame)) return;

            var maxFrame = FrameRules.LastFrameOf(_gameData.Level.Settings.FrameDuration);

            // One drag, one undo step, re-selection folded in - same shape as
            // LocalTimelineView.OnItemsDragged, including collecting the moves first because
            // MoveSkipped is only knowable once the batch has run.
            using var group = _levelEditor.BeginGroup(_operationPool, _gameData);
            var moves = new List<(ILevelKeyframeOperation operation, KeyId oldId, KeyId newId)>();

            foreach (var id in drag.ids)
            {
                if (!_bindings.TryGet(id, out var keyId)) continue;

                var newFrame = Mathf.Clamp(keyId.Frame + drag.deltaFrame, FrameRules.MinFrame, maxFrame);
                if (newFrame == keyId.Frame) continue;

                var track = (KeyTrack)keyId.Track;
                var operation = (ILevelKeyframeOperation)group.Add(LevelKeyOperationTypes.GetStructural(track));
                operation.InitMove(keyId.Frame, newFrame);

                // KeyId is (track, frame) here - moving the frame changes identity, so re-select
                // the moved key at its new KeyId (mirrors LocalTimelineView.OnItemsDragged).
                moves.Add((operation, keyId, KeyId.Event(keyId.Track, newFrame)));
            }

            group.CommitAndReselectKeys(_keySelection, () =>
            {
                foreach (var move in moves)
                {
                    if (move.operation.MoveSkipped) continue;
                    _keySelection.Deselect(move.oldId);
                    _keySelection.Select(move.newId);
                }
            });
        }

        // ==================== Beat segments (the one lane whose items carry a span) ====================

        // A click needs a span, and the only always-legal one is the gap clicked into
        // (BeatSegmentUtils.TryBuildFreeSpan); a default length would overlap a neighbour half the time.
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

            _keySelection.DeselectAll();
            _beatSelection.DeselectAll();
            _beatSelection.Select(span.StartFrame);
        }

        // A move changes a segment's identity (it IS its start frame), so the selection is rebound
        // rather than left pointing at a frame the segment no longer starts on - the same
        // reselect-after-move the keyframe drag above does through CommitAndReselectKeys.
        private bool TryDragBeats(int[] ids, int deltaFrame)
        {
            var touched = false;
            for (var i = 0; i < ids.Length; i++)
                if (IsBeatItem(ids[i]))
                {
                    touched = true;
                    break;
                }

            if (!touched) return false;

            using var group = _levelEditor.BeginGroup(_operationPool, _gameData, "op_level_beat_span");
            var moves = new List<(int oldStart, int newStart)>();

            foreach (var id in ids)
            {
                if (!TryGetBeatSegment(id, out var segment)) continue;

                var span = segment.Span.Shifted(deltaFrame);
                if (span.Equals(segment.Span)) continue;

                group.Add<OpLevelBeatSpan>().Init(segment.Span.StartFrame, span);
                moves.Add((segment.Span.StartFrame, span.StartFrame));
            }

            group.Commit();

            foreach (var move in moves) _beatSelection.Rebind(move.oldStart, move.newStart);
            return true;
        }

        // Edges by an edge: the same operation a typed number in the inspector commits, so the two
        // are one edit. The phase is deliberately left alone - Offset is measured from the segment's
        // own start, and slipping is the gesture that exists for moving it.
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

        // Slip: the span stays where it is and the grid inside it moves, which for a beat segment is
        // exactly one field - its phase. This is the fastest way to line a grid up with the music
        // without tapping it again, and it is the beat analogue of an audio track's OffsetTime.
        private void OnItemsSlipped((int[] ids, int deltaFrame) slip)
        {
            if (_gameData.Level == null || slip.deltaFrame == 0) return;

            using var group = _levelEditor.BeginGroup(_operationPool, _gameData, "op_level_beat_offset");
            var any = false;

            foreach (var id in slip.ids)
            {
                if (!TryGetBeatSegment(id, out var segment)) continue;

                var framesPerBeat = BeatMath.FramesPerBeat(segment.BPM, _gameData.Level.Settings.Fps);
                if (framesPerBeat <= 0f) continue;

                // Folded back into one beat: a phase of 400 frames and one of 10 describe the same
                // grid, and only one of them is a number the author can read.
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

        // The USS class that turns a point template into a clip on the beat lane - see
        // EditorStyle.uss. Every other item here keeps the template's own point visuals.
        private const string BeatItemClass = "timeline-beat-item";

        /// <summary> True if a keyframe was actually inserted - callers must not select/act on
        /// `keyId` when this returns false (see OnEmptyLaneClicked's comment). </summary>
        private bool ExecuteAdd(KeyTrack track, int frame)
        {
            var operation = _operationPool.Get(LevelKeyOperationTypes.GetStructural(track));
            ((ILevelKeyframeOperation)operation).InitAdd(frame);
            _levelEditor.Execute(operation, _gameData);
            return true;
        }

        private void ExecuteRemove(KeyTrack track, int frame)
        {
            var operation = _operationPool.Get(LevelKeyOperationTypes.GetStructural(track));
            ((ILevelKeyframeOperation)operation).InitRemove(frame);
            _levelEditor.Execute(operation, _gameData);
        }

        // ==================== Time cursor <-> PlayData (same pattern as LevelTimelineView - frames here are always global) ====================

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

        // ==================== ITimelineItemsSource ====================

        int ITimelineItemsSource.Version => unchecked(_dataVersion + _bindings.Version);

        bool ITimelineItemsSource.TryGetItem(int id, out TimelineItem item) => _items.TryGetValue(id, out item);

        // Points show nothing (same as LocalTimelineView); a beat segment shows what it is, since it
        // is wide enough to read and its tempo is the one number an author scans this lane for.
        string ITimelineItemsSource.GetItemText(int id) =>
            TryGetBeatSegment(id, out var segment)
                ? string.IsNullOrEmpty(segment.Name)
                    ? $"{segment.BPM:0.##} BPM"
                    : $"{segment.Name} - {segment.BPM:0.##} BPM"
                : string.Empty;

        // EventsTimelineItemsDrawerConfig has tintBackgroundColor: false, so this lands on
        // unityBackgroundImageTintColor - it recolors TimelinePoint.uxml's icon instead of covering
        // it, which is exactly what that flag exists for (see TimelineItemsDrawer.Config).
        Color? ITimelineItemsSource.GetItemTint(int id)
        {
            // Not tinted: the grid's lines carry the colour, and an inline colour outranks the :checked
            // border rule, making a selected segment look unselected.
            if (IsBeatItem(id)) return null;

            if (!_bindings.TryGet(id, out var keyId) || keyId.Track != (int)KeyTrack.Marker) return null;
            return _markerColors.TryGetValue(keyId.Frame, out var color) ? color : null;
        }

        // ==================== ITimelineLaneSource ====================

        int ITimelineLaneSource.Version => _dataVersion;

        string ITimelineLaneSource.GetLaneText(int lane)
        {
            if (lane < 0 || lane >= _lanes.Count) return string.Empty;

            var info = _lanes[lane];
            if (info.IsBeatLane) return _text.Get("editor_events-timeline_group_beat");
            return info.IsHeader
                ? _text.Get(Groups[info.GroupIndex].Name)
                : GetTrackDisplayName(info.Track.Value);
        }

        bool ITimelineLaneSource.IsHeaderLane(int lane) => lane >= 0 && lane < _lanes.Count && _lanes[lane].IsHeader;

        // ==================== ITimelineKeyNavigation (InspectorKeyView's prev/next keyframe buttons) ====================

        public bool TryGetNeighborKey(KeyId current, int direction, out KeyId neighbor)
        {
            EnsureDataFresh(); // InspectorKeyView asks this while the timeline may be hidden
            neighbor = default;
            if (!_keyIdToTimelineId.TryGetValue(current, out var currentId) ||
                !_items.TryGetValue(currentId, out var currentItem))
                return false;

            var currentFrame = currentItem.StartX + PointWidthFrames * 0.5f;
            var found = false;
            var bestFrame = 0f;
            var bestKeyId = default(KeyId);

            foreach (var pair in _items)
            {
                if (pair.Key == currentId || pair.Value.Lane != currentItem.Lane) continue;
                if (!_bindings.TryGet(pair.Key, out var keyId)) continue;

                var frame = pair.Value.StartX + PointWidthFrames * 0.5f;
                if (direction < 0 ? frame >= currentFrame : frame <= currentFrame) continue;

                if (!found || (direction < 0 ? frame > bestFrame : frame < bestFrame))
                {
                    found = true;
                    bestFrame = frame;
                    bestKeyId = keyId;
                }
            }

            if (found) neighbor = bestKeyId;
            return found;
        }

        public bool TryFocusKey(KeyId key)
        {
            EnsureDataFresh();
            if (!_keyIdToTimelineId.TryGetValue(key, out var id) || !_items.TryGetValue(id, out var item)) return false;

            Focus(Mathf.RoundToInt(item.StartX + PointWidthFrames * 0.5f));
            FocusLane(item.Lane);
            return true;
        }
    }
}