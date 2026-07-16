using System;
using System.Collections.Generic;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Operations.Keyframes;
using BH.GameEditor.Services;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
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
using BH.Shared.Utils;
using UniRx;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Timelines
{
    /// <summary>
    /// Timeline for editing the keyframes of a SINGLE object at a time - Bind/Unbind to the
    /// currently selected object (SelectionService), same lifecycle idea as InspectorView, but
    /// as its own BaseTimelineView instead of a plain View. Reuses the same virtualization/query
    /// machinery as GlobalTimelineView; unlike it, lanes here are field tracks (KeyTrack), not
    /// object layers, and items are small point markers (Width = a fixed small frame constant,
    /// centered on the exact keyframe) rather than clips spanning a duration.
    /// </summary>
    public class LocalTimelineView : BaseTimelineView, ITimelineItemsSource, ITimelineLaneSource
    {
        // Visual width of a point marker, in frame-units — TimelineItemsDrawer sizes/positions
        // items purely in frame-space (pixels = Width/StartX * pixelsPerFrame * scale), so a
        // "point" is just a very narrow clip, geometrically centered on its real Frame via
        // StartX = Frame - PointWidthFrames/2 (zero drawer changes needed for this).
        private const float PointWidthFrames = 1f;

        private static readonly KeyTrack[] RectTracks =
        {
            KeyTrack.Position, KeyTrack.Rotation, KeyTrack.Scale, KeyTrack.Size,
            KeyTrack.AnchorMin, KeyTrack.AnchorMax, KeyTrack.Pivot,
        };
        private static readonly KeyTrack[] TextureTracks =
        {
            KeyTrack.Position, KeyTrack.Rotation, KeyTrack.Scale, KeyTrack.Size,
            KeyTrack.AnchorMin, KeyTrack.AnchorMax, KeyTrack.Pivot, KeyTrack.Color, KeyTrack.UV,
        };
        private static readonly KeyTrack[] TextTracks =
        {
            KeyTrack.Position, KeyTrack.Rotation, KeyTrack.Scale, KeyTrack.Size,
            KeyTrack.AnchorMin, KeyTrack.AnchorMax, KeyTrack.Pivot, KeyTrack.Color, KeyTrack.FontSize,
        };

        // Maps a track to its OpKeyXxx operation type (see GameEditor.Operations.Keyframes) for
        // OperationPool.Get(Type) — KeyTrack.Color is intentionally absent, it's ambiguous
        // (Texture vs Text) and resolved dynamically in GetOperationType instead.
        private static readonly Dictionary<KeyTrack, Type> TrackOperationTypes = new()
        {
            { KeyTrack.Position, typeof(OpKeyPosition) },
            { KeyTrack.Rotation, typeof(OpKeyRotation) },
            { KeyTrack.Scale, typeof(OpKeyScale) },
            { KeyTrack.Size, typeof(OpKeySize) },
            { KeyTrack.AnchorMin, typeof(OpKeyAnchorMin) },
            { KeyTrack.AnchorMax, typeof(OpKeyAnchorMax) },
            { KeyTrack.Pivot, typeof(OpKeyPivot) },
            { KeyTrack.UV, typeof(OpKeyTextureUV) },
            { KeyTrack.FontSize, typeof(OpKeyTextFontSize) },
        };

        private readonly GameData _gameData;
        private readonly KeySelectionService _keySelection;
        private readonly SelectionService _selection;
        private readonly LevelEditor _levelEditor;
        private readonly OperationPool _operationPool;
        private readonly PlayData _playData;
        private readonly PlayerService _playerService;
        private readonly KeybindingsService _keybindings;

        private readonly FrameLinesDrawer _frameLinesDrawer;
        private readonly TimelineItemsDrawer _itemsDrawer;
        private readonly FrameTextDrawer _frameTextDrawer;
        private readonly LaneTextDrawer _laneTextDrawer;
        private readonly TimeArrowDrawer _timeArrowDrawer;

        private readonly Dictionary<int, TimelineItem> _items = new();
        private readonly TimelineBindings<KeyId> _bindings = new();
        private readonly Dictionary<KeyId, int> _keyIdToTimelineId = new();
        private readonly List<int> _frameBuffer = new();

        private ObjectId _boundObjectId = ObjectId.Null;
        private RectObject _boundObject;
        private KeyTrack[] _activeTracks = Array.Empty<KeyTrack>();
        private int _dataVersion;

        private bool IsBound => _boundObjectId.IsValid();

        /// <summary> Current playhead frame. See TimeArrowDrawer.CurrentFrame/SetFrame. </summary>
        public int CurrentFrame => _timeArrowDrawer.CurrentFrame;
        public void SetCurrentFrame(int frame) => _timeArrowDrawer.SetFrame(frame);

        public LocalTimelineView(GameData gameData, KeySelectionService keySelection, SelectionService selection,
            EditorSettings settings, KeybindingsService keybindings, LevelEditor levelEditor, OperationPool operationPool,
            PlayData playData, PlayerService playerService, VisualElement root)
            : base(keybindings, settings.TimelineConfig, root)
        {
            _gameData = gameData;
            _keySelection = keySelection;
            _selection = selection;
            _levelEditor = levelEditor;
            _operationPool = operationPool;
            _playData = playData;
            _playerService = playerService;
            _keybindings = keybindings;

            _frameLinesDrawer = new FrameLinesDrawer(settings.FrameLinesDrawerConfig);
            _itemsDrawer = new TimelineItemsDrawer(settings.LocalTimelineItemsDrawerConfig, this);
            _frameTextDrawer = new FrameTextDrawer(settings.FrameTextDrawerConfig);
            _laneTextDrawer = new LaneTextDrawer(settings.LocalLaneTextDrawerConfig, this);
            _timeArrowDrawer = new TimeArrowDrawer(settings.TimeArrowDrawerConfig, 0);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            RegisterDrawer(_frameLinesDrawer);
            RegisterDrawer(_itemsDrawer);
            RegisterDrawer(_frameTextDrawer);
            RegisterDrawer(_laneTextDrawer);
            RegisterDrawer(_timeArrowDrawer);
            SetTimeArrow(_timeArrowDrawer);

            _bindings.AddTo(Disposables);
            _bindings.OnChanged.Subscribe(_ => MarkDirty()).AddTo(Disposables);

            SetupBinding();
            SetupKeySelection();
            SetupTimeArrowSync();

            SetLaneRange(0, 1); // placeholder until an object is bound, see OnObjectSelected
        }

        // ==================== Bind / Unbind (single selected object) ====================

        private void SetupBinding()
        {
            _selection.OnAdd.Subscribe(OnObjectSelected).AddTo(Disposables);
            _selection.OnRemove.Subscribe(OnObjectDeselected).AddTo(Disposables);

            // Any edit (this object's own fields, OR a keyframe CRUD op from this same view)
            // can change which keyframes exist — full rebuild, same policy as GlobalTimelineView.
            _levelEditor.AnyApplied.Subscribe(_ =>
            {
                if (IsBound) RebuildTracks();
            }).AddTo(Disposables);
            _playerService.LevelInitialized.Subscribe(_ =>
            {
                if (IsBound) RebuildTracks();
            }).AddTo(Disposables);
        }

        private void OnObjectSelected(ObjectId objectId)
        {
            if (_gameData.Level == null || !_gameData.Level.Game.Objects.TryGetValue(objectId, out var obj)) return;

            _boundObjectId = objectId;
            _boundObject = obj;
            _activeTracks = GetTracksFor(obj);

            SetLaneRange(0, _activeTracks.Length);
            RebuildTracks();
        }
        private void OnObjectDeselected(ObjectId objectId)
        {
            if (objectId != _boundObjectId) return;

            _boundObjectId = ObjectId.Null;
            _boundObject = null;
            _activeTracks = Array.Empty<KeyTrack>();

            ClearTimeline();
            _items.Clear();
            _bindings.Clear();
            _keyIdToTimelineId.Clear();
            unchecked { _dataVersion++; }

            SetLaneRange(0, 1);
            _timeArrowDrawer.MaxFrame = 0;
        }

        private static KeyTrack[] GetTracksFor(RectObject obj) => obj switch
        {
            TextureObject => TextureTracks,
            TextObject => TextTracks,
            _ => RectTracks, // RectObject / EffectObject — base tracks only (EffectInstancesGroup has no keyframe tracks yet)
        };

        /// <summary> [0, EndFrame - StartFrame] — the bound object's own local duration, clamped to at least 1 frame. </summary>
        private int GetBoundDurationFrames() => Mathf.Max(_boundObject.EndFrame - _boundObject.StartFrame, FrameRules.MinFrameLength);

        // ==================== Rebuild (one TimelineItem per existing keyframe) ====================

        private void RebuildTracks()
        {
            ClearTimeline();
            _items.Clear();
            _bindings.Clear();
            _keyIdToTimelineId.Clear();

            if (!IsBound || !_gameData.LevelState.Initialized)
            {
                unchecked { _dataVersion++; }
                return;
            }

            // Horizontal content size was never set otherwise (unlike GlobalTimelineView's own
            // RebuildFromLevelState) - without it the container stays 0px wide and the ScrollView
            // clips everything, making the timeline look empty regardless of lanes/keyframes.
            // Local, not global: keyframe Frame values are already relative to the bound
            // object's own StartFrame (see FrameMath.GetGlobalFloat2 -> FrameUtils.ToLocalFrame),
            // so the horizontal axis here runs [0, EndFrame - StartFrame], not [0, level FrameLength].
            SetSizeHorizontal(GetBoundDurationFrames());
            _timeArrowDrawer.MaxFrame = GetBoundDurationFrames();

            var nextId = 0;
            for (var lane = 0; lane < _activeTracks.Length; lane++)
            {
                var track = _activeTracks[lane];
                CollectFramesForTrack(track, _frameBuffer);

                foreach (var frame in _frameBuffer)
                {
                    var id = nextId++;
                    var item = new TimelineItem(id, frame - PointWidthFrames * 0.5f, PointWidthFrames, lane);
                    _items[id] = item;
                    AddTimelineItem(item);
                    BindItem(id, new KeyId(_boundObjectId, track, frame));
                }
            }

            unchecked { _dataVersion++; }
        }

        private void CollectFramesForTrack(KeyTrack track, List<int> buffer)
        {
            buffer.Clear();
            ref var levelState = ref _gameData.LevelState;

            switch (track)
            {
                case KeyTrack.Position: CollectFrames(levelState.Instances.Positions, buffer); break;
                case KeyTrack.Rotation: CollectFrames(levelState.Instances.Rotations, buffer); break;
                case KeyTrack.Scale: CollectFrames(levelState.Instances.Scales, buffer); break;
                case KeyTrack.Size: CollectFrames(levelState.Instances.Sizes, buffer); break;
                case KeyTrack.AnchorMin: CollectFrames(levelState.Instances.AnchorsMin, buffer); break;
                case KeyTrack.AnchorMax: CollectFrames(levelState.Instances.AnchorsMax, buffer); break;
                case KeyTrack.Pivot: CollectFrames(levelState.Instances.Pivots, buffer); break;
                case KeyTrack.Color:
                    if (_boundObject is TextureObject) CollectFrames(levelState.TextureInstances.ColorStates, buffer);
                    else CollectFrames(levelState.TextInstances.ClrStates, buffer);
                    break;
                case KeyTrack.UV: CollectFrames(levelState.TextureInstances.UVStates, buffer); break;
                case KeyTrack.FontSize: CollectFrames(levelState.TextInstances.FontSizeStates, buffer); break;
                default: throw new ArgumentOutOfRangeException(nameof(track), track, null);
            }
        }
        private void CollectFrames<TKeyState>(NativeListedHashMap<ObjectId, TKeyState> group, List<int> buffer)
            where TKeyState : unmanaged, BH.Core.Models.Interfaces.IKeyframeState
        {
            if (!group.TryGetSlice(_boundObjectId, out var slice)) return;
            for (var i = 0; i < slice.Length; i++)
                buffer.Add(slice[i].GetFrame());
        }

        private void BindItem(int id, KeyId keyId)
        {
            _bindings.Bind(id, keyId);
            _keyIdToTimelineId[keyId] = id;
        }

        // ==================== Selection (KeySelectionService, not SelectionService) ====================

        private void SetupKeySelection()
        {
            _itemsDrawer.ItemClicked.Subscribe(OnPointClicked).AddTo(Disposables);
            _itemsDrawer.EmptyAreaClicked.Subscribe(OnEmptyLaneClicked).AddTo(Disposables);
            _itemsDrawer.ItemRightClicked.Subscribe(OnPointRightClicked).AddTo(Disposables);
            _keySelection.OnAdd.Subscribe(OnKeySelectionAdd).AddTo(Disposables);
            _keySelection.OnRemove.Subscribe(OnKeySelectionRemove).AddTo(Disposables);
        }

        private void OnPointClicked(int id)
        {
            if (!_bindings.TryGet(id, out var keyId)) return;

            if (_keybindings.ShiftAction.IsPressed())
            {
                _keySelection.ToggleSelect(keyId);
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
            if (!IsBound) return;
            if (click.lane < 0 || click.lane >= _activeTracks.Length) return;

            var frame = Mathf.Clamp(Mathf.RoundToInt(click.frame), FrameRules.MinFrame, GetBoundDurationFrames());
            var track = _activeTracks[click.lane];
            var keyId = new KeyId(_boundObjectId, track, frame);

            if (_keyIdToTimelineId.ContainsKey(keyId)) return; // already a key there

            ExecuteAdd(track, frame);

            _keySelection.DeselectAll();
            _keySelection.Select(keyId);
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

        // ==================== Keyframe CRUD (one OpKeyXxx per track, see GameEditor.Operations.Keyframes) ====================

        private Type GetOperationType(KeyTrack track)
        {
            if (track == KeyTrack.Color)
                return _boundObject is TextureObject ? typeof(OpKeyTextureColor) : typeof(OpKeyTextColor);
            return TrackOperationTypes[track];
        }

        private void ExecuteAdd(KeyTrack track, int frame)
        {
            var operation = _operationPool.Get(GetOperationType(track));
            ((IKeyframeOperation)operation).InitAdd(_boundObjectId, frame);
            _levelEditor.Execute(operation, _gameData);
        }
        private void ExecuteRemove(KeyTrack track, int frame)
        {
            var operation = _operationPool.Get(GetOperationType(track));
            ((IKeyframeOperation)operation).InitRemove(_boundObjectId, frame);
            _levelEditor.Execute(operation, _gameData);
        }

        // ==================== Time cursor <-> PlayData (same pattern as GlobalTimelineView) ====================

        private const int TimeSyncIntervalMs = 33;

        private void SetupTimeArrowSync()
        {
            _timeArrowDrawer.CurrentFrameChanged.Subscribe(OnArrowFrameChanged).AddTo(Disposables);

            var scheduled = Root.schedule.Execute(SyncArrowFromPlayData).Every(TimeSyncIntervalMs);
            Disposable.Create(() => scheduled.Pause()).AddTo(Disposables);

            SyncArrowFromPlayData();
        }

        // The arrow here is drawn in the SAME local frame-space as everything else on this
        // timeline ([0, EndFrame - StartFrame], see RebuildTracks/GetBoundDurationFrames) -
        // PlayData.timeLevel is always a GLOBAL level time, so it has to be converted through
        // the bound object's own StartFrame each way, same as the runtime itself does (see
        // FrameMath.GetGlobalFloat2 -> FrameUtils.ToLocalFrame/ToGlobalFrame).
        private void OnArrowFrameChanged(int frame)
        {
            if (_gameData.Level == null || !IsBound) return;

            var framerate = _gameData.Level.Settings.Framerate;
            var localFrame = math.clamp(frame, 0, GetBoundDurationFrames()); // FrameUtils.AssertFrame rejects negatives
            var globalFrame = FrameUtils.ToGlobalFrame(localFrame, _boundObject.StartFrame);
            _playData.timeLevel = globalFrame / (float)framerate;
        }
        private void SyncArrowFromPlayData()
        {
            if (_gameData.Level == null || !IsBound) return;

            var framerate = _gameData.Level.Settings.Framerate;
            var globalFrame = (int)math.round(_playData.timeLevel * framerate);
            var frame = math.clamp(FrameUtils.ToLocalFrame(globalFrame, _boundObject.StartFrame), 0, GetBoundDurationFrames());
            if (frame == _timeArrowDrawer.CurrentFrame) return;

            _timeArrowDrawer.SetFrame(frame);
        }

        // ==================== ITimelineItemsSource ====================

        int ITimelineItemsSource.Version => unchecked(_dataVersion + _bindings.Version);
        bool ITimelineItemsSource.TryGetItem(int id, out TimelineItem item) => _items.TryGetValue(id, out item);
        string ITimelineItemsSource.GetItemText(int id) => string.Empty; // points don't show inline text in this pass

        // ==================== ITimelineLaneSource ====================

        int ITimelineLaneSource.Version => _dataVersion;
        string ITimelineLaneSource.GetLaneText(int lane)
            => lane >= 0 && lane < _activeTracks.Length ? _activeTracks[lane].ToString() : string.Empty;
    }
}
