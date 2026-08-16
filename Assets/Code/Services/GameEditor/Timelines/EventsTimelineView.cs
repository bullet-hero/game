using System;
using System.Collections.Generic;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Services;
using BH.SDK.Rules;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Timelines.Drawers;
using BH.Services.GameEditor.Timelines.Utils;
using BH.Services.GameEditor.Utils;
using BH.Services.Root.Models;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Shared.Collections;
using UniRx;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Timelines
{
    /// <summary>
    /// Level-wide overview/editor of every non-object keyframe timeline: all of GameEvents (Markers -
    /// read straight off the SDK Level, it's editor-only and never makes it into LevelState -
    /// Checkpoints/ScreenLimits/Backgrounds/Themes), CameraEvents (Position/Rotation/Zoom/Pivot/
    /// Shake), PostProcessingEvents (every key list) and PlayerEvents (Visible/Control/Collision).
    /// Same point-marker visual language as LocalTimelineView (one narrow clip per keyframe,
    /// PointWidthFrames wide), but frames here are always GLOBAL level frames (nothing is bound to
    /// a single object) and there's no per-track value editing (that's InspectorKeyView's job for
    /// object tracks - no level-global counterpart exists yet) - only structural Add/Remove/Move,
    /// via the same ILevelKeyframeOperation family every LevelKeyOperationTypes entry implements
    /// (horizontal drag only - see EditorSettings.EventsTimelineItemsDrawerConfig).
    ///
    /// Rows are grouped (Game/Camera/PostProcessing/Player Events); each group gets one extra
    /// "header" lane with no items - a spacer row showing just that group's name (ITimelineLaneSource
    /// .IsHeaderLane), rendered via LaneTextDrawer's separate headerTemplate (bigger/brighter Label,
    /// see EditorSettings.EventsLaneTextDrawerConfig) and with no LaneLinesDrawer center line
    /// through it (LaneLinesDrawer skips any lane IsHeaderLane reports true for). Purely a visual
    /// grouping aid - no collapse/expand, every track lane is always shown.
    /// </summary>
    public class EventsTimelineView : BaseTimelineView, ITimelineItemsSource, ITimelineLaneSource, ITimelineKeyNavigation
    {
        // Visual width of a point marker, in frame-units - see LocalTimelineView.PointWidthFrames.
        private const float PointWidthFrames = 1f;

        private readonly struct GroupDef
        {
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
            new("Game Events", new[]
            {
                KeyTrack.Marker, KeyTrack.Checkpoint, KeyTrack.ScreenLimit,
                KeyTrack.Background, KeyTrack.Theme,
            }),
            new("Camera Events", new[]
            {
                KeyTrack.CameraPosition, KeyTrack.CameraRotation, KeyTrack.CameraZoom,
                KeyTrack.CameraPivot, KeyTrack.CameraShake,
            }),
            new("Post Processing Events", new[]
            {
                KeyTrack.Bloom, KeyTrack.Chromatic, KeyTrack.Vignette, KeyTrack.Lens,
                KeyTrack.Grain, KeyTrack.MotionBlur, KeyTrack.ColorCurves,
                KeyTrack.LiftGammaGain, KeyTrack.ShadowsMidtonesHighlights,
                KeyTrack.WhiteBalance, KeyTrack.AnalogGlitch, KeyTrack.DigitalGlitch,
            }),
            new("Player Events", new[]
            {
                KeyTrack.PlayerVisible, KeyTrack.PlayerControl, KeyTrack.PlayerCollision,
            }),
        };

        // One entry per lane, rebuilt on every level (re)load - Track == null marks a
        // group-header/spacer row.
        private readonly struct LaneInfo
        {
            public readonly int GroupIndex;
            public readonly KeyTrack? Track;
            public LaneInfo(int groupIndex, KeyTrack? track)
            {
                GroupIndex = groupIndex;
                Track = track;
            }
            public bool IsHeader => Track == null;
        }

        private readonly GameData _gameData;
        private readonly PlayData _playData;
        private readonly KeySelectionService _keySelection;
        private readonly LevelEditor _levelEditor;
        private readonly OperationPool _operationPool;
        private readonly PlayerService _playerService;
        private readonly MultiSelectModeService _multiSelectMode;

        private readonly FrameLinesDrawer _frameLinesDrawer;
        private readonly LaneLinesDrawer _laneLinesDrawer;
        private readonly TimelineItemsDrawer _itemsDrawer;
        private readonly FrameTextDrawer _frameTextDrawer;
        private readonly LaneTextDrawer _laneTextDrawer;
        private readonly TimeArrowDrawer _timeArrowDrawer;

        private readonly Dictionary<int, TimelineItem> _items = new();
        private readonly TimelineBindings<KeyId> _bindings = new();
        private readonly Dictionary<KeyId, int> _keyIdToTimelineId = new();
        private readonly List<LaneInfo> _lanes = new();
        private readonly List<int> _frameBuffer = new();

        // Marker frame -> the color the author gave it, filled by CollectFrames' Marker case and
        // read back by GetItemTint. The Marker lane is the only one here whose points aren't all
        // the same color, since a marker carries one as authored data (Marker.Color4) rather than
        // deriving it from what kind of key it is.
        private readonly Dictionary<int, Color> _markerColors = new();

        private int _dataVersion;

        /// <summary> Current playhead frame. See TimeArrowDrawer.CurrentFrame/SetFrame. </summary>
        public int CurrentFrame => _timeArrowDrawer.CurrentFrame;
        public void SetCurrentFrame(int frame) => _timeArrowDrawer.SetFrame(frame);

        public EventsTimelineView(GameData gameData, PlayData playData, KeySelectionService keySelection,
            EditorSettings settings, KeybindingsService keybindings, MultiSelectModeService multiSelectMode,
            TimelineToolModeService toolMode, LevelEditor levelEditor,
            OperationPool operationPool, PlayerService playerService, VisualElement root)
            : base(keybindings, toolMode, settings.EventsTimelineConfig, settings.TimelineSnapThresholdPx, root)
        {
            _gameData = gameData;
            _playData = playData;
            _keySelection = keySelection;
            _levelEditor = levelEditor;
            _operationPool = operationPool;
            _playerService = playerService;
            _multiSelectMode = multiSelectMode;

            _frameLinesDrawer = new FrameLinesDrawer(settings.FrameLinesDrawerConfig);
            // `this` as ITimelineLaneSource - lets LaneLinesDrawer skip the center line on header/spacer lanes.
            _laneLinesDrawer = new LaneLinesDrawer(settings.EventsLaneLinesDrawerConfig, this);
            _itemsDrawer = new TimelineItemsDrawer(settings.EventsTimelineItemsDrawerConfig, this, null,
                settings.LongPressDelay, settings.LongPressMoveThreshold);
            _frameTextDrawer = new FrameTextDrawer(settings.FrameTextDrawerConfig);
            _laneTextDrawer = new LaneTextDrawer(settings.EventsLaneTextDrawerConfig, this);
            _timeArrowDrawer = new TimeArrowDrawer(settings.TimeArrowDrawerConfig, 0);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            // Same registration order (= z-order) as LevelTimelineView/LocalTimelineView.
            RegisterDrawer(_frameLinesDrawer);
            RegisterDrawer(_laneLinesDrawer);
            RegisterDrawer(_itemsDrawer);
            RegisterDrawer(_frameTextDrawer);
            RegisterDrawer(_laneTextDrawer);
            RegisterDrawer(_timeArrowDrawer);
            SetTimeArrow(_timeArrowDrawer);

            _bindings.AddTo(Disposables);
            _bindings.OnChanged.Subscribe(_ => MarkDirty()).AddTo(Disposables);

            SetupKeyCrud();
            SetupKeySelection();

            SetupTimeArrowSync();

            _playerService.LevelInitialized.Subscribe(_ => RebuildAll()).AddTo(Disposables);
            _levelEditor.AnyApplied.Subscribe(_ => RebuildAll()).AddTo(Disposables);

            RebuildAll(); // in case a level is already loaded by the time this view initializes
        }

        // ==================== Rebuild (lane layout + one TimelineItem per existing keyframe) ====================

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
            SetSizeHorizontal(_gameData.Level.Settings.FrameDuration, startPadFrames: Mathf.CeilToInt(PointWidthFrames));
            _timeArrowDrawer.MaxFrame = _gameData.Level.Settings.FrameDuration - 1;

            var nextId = 0;
            for (var lane = 0; lane < _lanes.Count; lane++)
            {
                var info = _lanes[lane];
                if (info.IsHeader) continue; // spacer/group-header row - no items

                var track = info.Track.Value;
                CollectFrames(track, _frameBuffer);
                foreach (var frame in _frameBuffer)
                {
                    var id = nextId++;
                    var item = new TimelineItem(id, frame - PointWidthFrames * 0.5f, PointWidthFrames, lane);
                    var keyId = KeyId.Event((int)track, frame);
                    _items[id] = item;
                    AddTimelineItem(item);
                    BindItem(id, keyId);

                    // Same ephemeral-id resync as LocalTimelineView.RebuildTracks - ids are
                    // regenerated from scratch on every rebuild, so a stale :checked left over from
                    // a differently-numbered id must be explicitly resynced against KeySelectionService.
                    _itemsDrawer.SetItemSelected(id, _keySelection.IsSelected(keyId));
                }
            }

            unchecked { _dataVersion++; }
        }

        private void RebuildLaneLayout()
        {
            _lanes.Clear();
            for (var g = 0; g < Groups.Length; g++)
            {
                _lanes.Add(new LaneInfo(g, null)); // header/spacer row for this group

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
                    // Editor-only data (see GameEvents.Markers doc comment) - not converted into
                    // LevelState, read straight off the SDK level. This is also the one track whose
                    // points carry a per-item color, so the color table GetItemTint reads is filled
                    // here rather than in a second pass over the same list.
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
                case KeyTrack.ShadowsMidtonesHighlights: CollectKeys(levelState.PostProcessing.ShadowsMidtonesHighlightses, buffer); break;
                case KeyTrack.WhiteBalance: CollectKeys(levelState.PostProcessing.WhiteBalances, buffer); break;
                case KeyTrack.AnalogGlitch: CollectKeys(levelState.PostProcessing.AnalogGlitches, buffer); break;
                case KeyTrack.DigitalGlitch: CollectKeys(levelState.PostProcessing.DigitalGlitches, buffer); break;

                case KeyTrack.PlayerVisible: CollectKeys(levelState.Player.Visibles, buffer); break;
                case KeyTrack.PlayerControl: CollectKeys(levelState.Player.Controls, buffer); break;
                case KeyTrack.PlayerCollision: CollectKeys(levelState.Player.Collisions, buffer); break;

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

        private static string GetTrackDisplayName(KeyTrack track) => track switch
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

            _ => track.ToString(),
        };

        // Global frames throughout - this timeline draws the level's own event tracks, which are
        // not local to anything.
        protected override void CollectSnapFrames(List<int> buffer)
        {
            base.CollectSnapFrames(buffer);
            if (_gameData.Level == null) return;

            var markers = _gameData.Level.Game.Events.Markers;
            for (var i = 0; i < markers.Count; i++)
                TimelineSnapMath.AddCandidate(buffer, markers[i].Frame);

            TimelineSnapMath.AddCandidate(buffer, _gameData.Level.Settings.FrameDuration - 1);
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

        // ==================== Keyframe CRUD (structural Add/Remove/Move via LevelKeyOperationTypes) ====================

        private void SetupKeyCrud()
        {
            _itemsDrawer.ItemClicked.Subscribe(OnPointClicked).AddTo(Disposables);
            _itemsDrawer.ItemLongPressed.Subscribe(OnPointLongPressed).AddTo(Disposables);
            _itemsDrawer.EmptyAreaClicked.Subscribe(OnEmptyLaneClicked).AddTo(Disposables);
            _itemsDrawer.ItemRightClicked.Subscribe(OnPointRightClicked).AddTo(Disposables);
            _itemsDrawer.ItemsDragged.Subscribe(OnItemsDragged).AddTo(Disposables);

            // Trim and Blade are unsupported here (their buttons are display:none in this tab) -
            // an event keyframe is a point, with no span and no content of its own. Snapping still
            // applies to the ordinary move drag.
            _itemsDrawer.GestureStarted = RebuildSnapCandidates;
            _itemsDrawer.SnapFrame = SnapFrame;
            _itemsDrawer.SnapSpanStart = SnapSpanStart;
        }

        private void OnPointLongPressed(int id)
        {
            if (!_bindings.TryGet(id, out var keyId)) return;
            _multiSelectMode.Enter(sticky: true);
            _keySelection.Select(keyId);
        }
        private void OnPointClicked(int id)
        {
            if (!_bindings.TryGet(id, out var keyId)) return;

            if (_multiSelectMode.ModifierHeld) _multiSelectMode.Enter();

            if (SelectionClickPolicy.Resolve(_multiSelectMode.AdditiveClick) == SelectionClickAction.Toggle)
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
        }
        private void OnPointRightClicked(int id)
        {
            if (!_bindings.TryGet(id, out var keyId)) return;

            ExecuteRemove((KeyTrack)keyId.Track, keyId.Frame);
            _keySelection.Deselect(keyId);
        }
        // Click on empty lane space -> add a new keyframe at that (frame, track), then select it.
        private void OnEmptyLaneClicked((float frame, int lane) click)
        {
            if (_gameData.Level == null) return;
            if (click.lane < 0 || click.lane >= _lanes.Count) return;

            var info = _lanes[click.lane];
            if (info.IsHeader) return;

            var track = info.Track.Value;
            var frame = Mathf.Clamp(Mathf.RoundToInt(click.frame), FrameRules.MinFrame, _gameData.Level.Settings.FrameDuration - 1);
            var keyId = KeyId.Event((int)track, frame);

            if (_keyIdToTimelineId.ContainsKey(keyId)) return; // already a key there

            // ExecuteAdd can refuse the add outright (e.g. Theme with no themes registered) - only
            // select the new key if a keyframe was actually created, otherwise KeySelectionService/
            // InspectorKeyView would bind to a KeyId with nothing behind it (InspectorKeyView.OnKeyAdd
            // sets _boundKey unconditionally for event keys), and a subsequent Delete on that phantom
            // selection would try to remove a frame that was never inserted - see
            // LevelKeyframeOperation.RemoveKeyframe's list[index] with index == -1.
            if (!ExecuteAdd(track, frame)) return;

            _keySelection.DeselectAll();
            _keySelection.Select(keyId);
        }

        // Vertical drag is disabled at the drawer level (EditorSettings.EventsTimelineItemsDrawerConfig
        // .allowVerticalDrag = false) - lanes here are level-global tracks, not something a keyframe
        // can move between - so drag.deltaLane is always 0 here and only Frame ever needs applying.
        private void OnItemsDragged((int[] ids, int deltaFrame, int deltaLane) drag)
        {
            if (_gameData.Level == null || drag.deltaFrame == 0) return;
            var maxFrame = _gameData.Level.Settings.FrameDuration - 1;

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

        // ==================== ITimelineItemsSource ====================

        int ITimelineItemsSource.Version => unchecked(_dataVersion + _bindings.Version);
        bool ITimelineItemsSource.TryGetItem(int id, out TimelineItem item) => _items.TryGetValue(id, out item);
        string ITimelineItemsSource.GetItemText(int id) => string.Empty; // points don't show inline text, same as LocalTimelineView

        // EventsTimelineItemsDrawerConfig has tintBackgroundColor: false, so this lands on
        // unityBackgroundImageTintColor - it recolors TimelinePoint.uxml's icon instead of covering
        // it, which is exactly what that flag exists for (see TimelineItemsDrawer.Config).
        Color? ITimelineItemsSource.GetItemTint(int id)
        {
            if (!_bindings.TryGet(id, out var keyId) || keyId.Track != (int)KeyTrack.Marker) return null;
            return _markerColors.TryGetValue(keyId.Frame, out var color) ? color : null;
        }

        // ==================== ITimelineLaneSource ====================

        int ITimelineLaneSource.Version => _dataVersion;

        string ITimelineLaneSource.GetLaneText(int lane)
        {
            if (lane < 0 || lane >= _lanes.Count) return string.Empty;

            var info = _lanes[lane];
            return info.IsHeader ? Groups[info.GroupIndex].Name : GetTrackDisplayName(info.Track.Value);
        }
        bool ITimelineLaneSource.IsHeaderLane(int lane) => lane >= 0 && lane < _lanes.Count && _lanes[lane].IsHeader;

        // ==================== ITimelineKeyNavigation (InspectorKeyView's prev/next keyframe buttons) ====================

        public bool TryGetNeighborKey(KeyId current, int direction, out KeyId neighbor)
        {
            neighbor = default;
            if (!_keyIdToTimelineId.TryGetValue(current, out var currentId) || !_items.TryGetValue(currentId, out var currentItem))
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
            if (!_keyIdToTimelineId.TryGetValue(key, out var id) || !_items.TryGetValue(id, out var item)) return false;

            Focus(Mathf.RoundToInt(item.StartX + PointWidthFrames * 0.5f));
            FocusLane(item.Lane);
            return true;
        }
    }
}
