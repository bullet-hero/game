using System.Collections.Generic;
using BH.Core;
using BH.GameEditor;
using BH.GameEditor.Operations;
using BH.GameEditor.Operations.Objects;
using BH.GameEditor.Services;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Timelines.Drawers;
using BH.Services.GameEditor.Timelines.Utils;
using BH.Services.GameEditor.Utils;
using BH.Services.Root.Models;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Shared.Collections;
using BH.Shared.Extensions;
using UniRx;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Timelines
{
    /// <summary>
    /// Prefab Mode's own object timeline - same clip-per-object/lane-per-Layer shape as
    /// GlobalTimelineView (copied from it, not reused directly - see the type's own header comment
    /// in root CLAUDE.md's Prefab Mode plan), but reads PrefabModeService.ActivePrefab.Objects
    /// instead of Level.Game.Objects, and its visible/addable frame range is bounded by
    /// PrefabModeService.ActivePlacement's own StartFrame/EndFrame rather than the whole level's
    /// FrameLength - "local" the same way the author described it: like LocalTimelineView, scoped
    /// to one specific object's own range, not the whole level.
    ///
    /// Reuses PlayData/PlayerService for its time arrow exactly like GlobalTimelineView, on purpose:
    /// materialized placements are already live, real LevelState objects (see PrefabMaterializer),
    /// so previewing a Prefab's content against the SAME live clock the rest of the editor uses is
    /// both correct and free live preview, not a separate concern that would justify its own clock.
    ///
    /// Creating/moving objects here works entirely through the SAME operations GlobalTimelineView
    /// uses (OpLevelCreateRectObject, OpLevelObjectMove, ...) with zero special-casing - see
    /// LevelEditorOperation.TargetScope/EditorExtensions.Execute, which already redirect them at
    /// GameData.ActiveObjectScope (== ActivePrefab while Prefab Mode is active).
    /// </summary>
    public class PrefabTimelineView : BaseTimelineView, ITimelineItemsSource, ITimelineLaneSource
    {
        private readonly GameData _gameData;
        private readonly PlayData _playData;
        private readonly SelectionService _selection;
        private readonly EditorSettings _editorSettings;
        private readonly LevelEditor _levelEditor;
        private readonly OperationPool _operationPool;
        private readonly PlayerService _playerService;
        private readonly PrefabModeService _prefabModeService;
        private readonly KeybindingsService _keybindings;

        private readonly FrameLinesDrawer _frameLinesDrawer;
        private readonly LaneLinesDrawer _laneLinesDrawer;
        private readonly TimelineItemsDrawer _itemsDrawer;
        private readonly FrameTextDrawer _frameTextDrawer;
        private readonly LaneTextDrawer _laneTextDrawer;
        private readonly TimeArrowDrawer _timeArrowDrawer;

        private readonly Label _title;
        private readonly Button _close;

        private readonly Dictionary<int, TimelineItem> _items = new();
        private readonly TimelineBindings<ObjectId> _bindings = new();
        private readonly Dictionary<ObjectId, int> _objectIdToTimelineId = new();

        // The placement itself is shown (per the author's own description of this timeline) as a
        // non-interactive reference row, at this fixed sentinel timelineId - never added to
        // _bindings, so a click on it silently resolves to nothing (see OnTimelineItemClicked)
        // instead of trying to select an id that doesn't exist in ActiveObjectScope (the placement
        // lives in whichever scope hosted it, not in the template being edited here).
        private const int PlacementRowId = int.MinValue;

        private int _dataVersion;

        public PrefabTimelineView(GameData gameData, PlayData playData, SelectionService selection,
            EditorSettings settings, KeybindingsService keybindings, PrefabModeService prefabModeService,
            LevelEditor levelEditor, OperationPool operationPool, PlayerService playerService, VisualElement root)
            : base(keybindings, settings.TimelineConfig, root)
        {
            _gameData = gameData;
            _playData = playData;
            _selection = selection;
            _editorSettings = settings;
            _levelEditor = levelEditor;
            _operationPool = operationPool;
            _playerService = playerService;
            _prefabModeService = prefabModeService;
            _keybindings = keybindings;

            _title = root.Q<Label>("prefab-timeline-title");
            _close = root.Q<Button>("prefab-timeline-close");

            _frameLinesDrawer = new FrameLinesDrawer(settings.FrameLinesDrawerConfig);
            _laneLinesDrawer = new LaneLinesDrawer(settings.LaneLinesDrawerConfig);
            _itemsDrawer = new TimelineItemsDrawer(settings.TimelineItemsDrawerConfig, this);
            _frameTextDrawer = new FrameTextDrawer(settings.FrameTextDrawerConfig);
            _laneTextDrawer = new LaneTextDrawer(settings.LaneTextDrawerConfig, this);
            _timeArrowDrawer = new TimeArrowDrawer(settings.TimeArrowDrawerConfig, 42);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            RegisterDrawer(_frameLinesDrawer);
            RegisterDrawer(_laneLinesDrawer);
            RegisterDrawer(_itemsDrawer);
            RegisterDrawer(_frameTextDrawer);
            RegisterDrawer(_laneTextDrawer);
            RegisterDrawer(_timeArrowDrawer);
            SetTimeArrow(_timeArrowDrawer);

            _bindings.AddTo(Disposables);
            _bindings.OnChanged.Subscribe(_ => MarkDirty()).AddTo(Disposables);

            _close.SubscribeCallback<ClickEvent>(Close).AddTo(Disposables);

            SetupSelection();
            SetupTimeArrowSync();
            SetupContextMenu();

            _prefabModeService.ModeChanged.Subscribe(active =>
            {
                if (active) Rebuild();
                else ClearAll();
            }).AddTo(Disposables);
            _levelEditor.AnyApplied.Subscribe(_ =>
            {
                if (_prefabModeService.IsActive) Rebuild();
            }).AddTo(Disposables);

            if (_prefabModeService.IsActive) Rebuild();
            return;

            void Close(ClickEvent _) => _prefabModeService.ExitPrefabMode();
        }

        // ==================== Real data ====================

        // Leaves the tab showing nothing (rather than a stale snapshot of whatever was last edited)
        // if the author navigates back to it manually after Exit - Rebuild() already overwrites
        // this the moment Prefab Mode is entered again, for the same or a different placement.
        private void ClearAll()
        {
            ClearTimeline();
            _items.Clear();
            _bindings.Clear();
            _objectIdToTimelineId.Clear();
            _title.text = string.Empty;
            unchecked { _dataVersion++; }
        }

        private void Rebuild()
        {
            var placement = _prefabModeService.ActivePlacement;
            var prefab = _prefabModeService.ActivePrefab;
            if (placement == null || prefab == null) return;

            ClearTimeline();
            _items.Clear();
            _bindings.Clear();
            _objectIdToTimelineId.Clear();

            _title.text = $"Editing Prefab '{(string.IsNullOrEmpty(prefab.Name) ? prefab.PrefabId.ToString() : prefab.Name)}'";

            var minLane = _editorSettings.DefaultMinLayer;
            var maxLane = _editorSettings.DefaultMaxLayer;

            foreach (var pair in prefab.Objects)
            {
                var obj = pair.Value;
                if (!obj.ObjectId.IsValid()) continue;

                var duration = math.max(obj.EndFrame - obj.StartFrame, 1);

                minLane = math.min(minLane, obj.Layer);
                maxLane = math.max(maxLane, obj.Layer);

                var objectIdValue = obj.ObjectId.value;
                var item = new TimelineItem(objectIdValue, obj.StartFrame, duration, obj.Layer);
                _items[objectIdValue] = item;
                AddTimelineItem(item);
                BindItem(objectIdValue, obj.ObjectId);
            }

            // The placement's own row - context/bounds only, see PlacementRowId's own comment.
            var placementDuration = math.max(placement.EndFrame - placement.StartFrame, 1);
            var placementLane = math.min(minLane, placement.Layer) - 1;
            _items[PlacementRowId] = new TimelineItem(PlacementRowId, placement.StartFrame, placementDuration, placementLane);
            AddTimelineItem(_items[PlacementRowId]);
            minLane = math.min(minLane, placementLane);
            maxLane = math.max(maxLane, placementLane);

            minLane = math.max(minLane, ValueRules.MinLayer);
            maxLane = math.min(maxLane, ValueRules.MaxLayer) + 1;

            SetSizeHorizontal(math.max(placement.EndFrame, 1), startPadFrames: 1);
            SetLaneRange(minLane, maxLane);
            _timeArrowDrawer.MaxFrame = placement.EndFrame;

            unchecked { _dataVersion++; }
            Focus(placement.StartFrame);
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

        private void OnTimelineItemClicked(int id)
        {
            if (!_bindings.TryGet(id, out var objectId)) return; // includes the placement's own row

            if (_keybindings.ShiftAction.IsPressed())
            {
                _selection.ToggleSelect(objectId);
            }
            else
            {
                _selection.DeselectAll();
                _selection.Select(objectId);
            }
        }
        private void OnSelectionAdd(ObjectId objectId)
        {
            if (_objectIdToTimelineId.TryGetValue(objectId, out var id))
                _itemsDrawer.SetItemSelected(id, true);
        }
        private void OnSelectionRemove(ObjectId objectId)
        {
            if (_objectIdToTimelineId.TryGetValue(objectId, out var id))
                _itemsDrawer.SetItemSelected(id, false);
        }

        // Same shape as GlobalTimelineView.OnItemsDragged, bounded by the active placement's own
        // StartFrame/EndFrame instead of [0, level FrameLength).
        private void OnItemsDragged((int[] ids, int deltaFrame, int deltaLane) drag)
        {
            var placement = _prefabModeService.ActivePlacement;
            var prefab = _prefabModeService.ActivePrefab;
            if (placement == null || prefab == null) return;

            foreach (var id in drag.ids)
            {
                if (!_bindings.TryGet(id, out var objectId)) continue;
                if (!prefab.Objects.TryGetValue(objectId, out var obj)) continue;

                var deltaFrame = drag.deltaFrame;
                var deltaLane = drag.deltaLane;

                var newStart = obj.StartFrame + deltaFrame;
                if (newStart < placement.StartFrame) deltaFrame -= newStart - placement.StartFrame;
                var newEnd = obj.EndFrame + deltaFrame;
                if (newEnd > placement.EndFrame) deltaFrame -= newEnd - placement.EndFrame;

                var newLayer = obj.Layer + deltaLane;
                if (newLayer < ValueRules.MinLayer) deltaLane -= newLayer - ValueRules.MinLayer;
                newLayer = obj.Layer + deltaLane;
                if (newLayer > ValueRules.MaxLayer) deltaLane -= newLayer - ValueRules.MaxLayer;

                if (deltaFrame == 0 && deltaLane == 0) continue;

                var operation = _operationPool.Get<OpLevelObjectMove>();
                operation.Init(objectId, deltaFrame, deltaLane);
                _levelEditor.Execute(operation, _gameData);
            }
        }

        // ==================== Context menu ====================

        private void SetupContextMenu()
        {
            AddContextMenuButton("Add Rect", OnAddRectFromContext);
            AddContextMenuButton("Add Texture", OnAddTextureFromContext);
            AddContextMenuButton("Add Effect", OnAddEffectFromContext);
            AddContextMenuButton("Add Text", OnAddTextFromContext);
            AddContextMenuButton("Add Prefab", OnAddPrefabFromContext);
        }

        private void OnAddRectFromContext()
        {
            if (!TryGetContextFrameLayer(out var frame, out var layer)) return;
            var operation = _operationPool.Get<OpLevelCreateRectObject>();
            operation.Init(frame, layer, GetSelectedParentId());
            _levelEditor.Execute(operation, _gameData);
        }
        private void OnAddTextureFromContext()
        {
            if (!TryGetContextFrameLayer(out var frame, out var layer)) return;
            var operation = _operationPool.Get<OpLevelCreateTextureObject>();
            operation.Init(frame, layer, GetSelectedParentId());
            _levelEditor.Execute(operation, _gameData);
        }
        private void OnAddEffectFromContext()
        {
            if (!TryGetContextFrameLayer(out var frame, out var layer)) return;
            var operation = _operationPool.Get<OpLevelCreateEffectObject>();
            operation.Init(frame, layer, GetSelectedParentId());
            _levelEditor.Execute(operation, _gameData);
        }
        private void OnAddTextFromContext()
        {
            if (!TryGetContextFrameLayer(out var frame, out var layer)) return;
            var operation = _operationPool.Get<OpLevelCreateTextObject>();
            operation.Init(frame, layer, GetSelectedParentId());
            _levelEditor.Execute(operation, _gameData);
        }
        // Nested prefab placement - bounded by Prefabs_MaxInheritanceLevel and cycle-checked (see
        // PrefabSelectorView) once the author picks its PrefabId via the Inspector afterward.
        private void OnAddPrefabFromContext()
        {
            if (!TryGetContextFrameLayer(out var frame, out var layer)) return;
            var operation = _operationPool.Get<OpLevelCreatePrefabObject>();
            operation.Init(frame, layer, GetSelectedParentId());
            _levelEditor.Execute(operation, _gameData);
        }

        private bool TryGetContextFrameLayer(out int frame, out int layer)
        {
            frame = 0;
            layer = ValueRules.DefaultLayer;
            var placement = _prefabModeService.ActivePlacement;
            if (placement == null) return false;
            if (!_itemsDrawer.TryContentToFrameLane(ContextMenuClickPosition, out var frameFloat, out var lane)) return false;

            frame = Mathf.Clamp(Mathf.RoundToInt(frameFloat), placement.StartFrame, placement.EndFrame);
            layer = math.clamp(lane, ValueRules.MinLayer, ValueRules.MaxLayer);
            return true;
        }

        private ObjectId GetSelectedParentId()
        {
            if (_selection.SelectedCount != 1) return ObjectId.Null;

            using var ids = _selection.SelectedIds.ToNativeArray(Allocator.Temp);
            return ids[0];
        }

        // ==================== Time cursor <-> PlayData ====================

        // Identical mechanism to GlobalTimelineView's own - see this type's header comment for why
        // sharing PlayData's live clock (rather than a separate local one) is the correct choice
        // here, not just a shortcut.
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

            _timeArrowDrawer.SetFrame(frame);
        }

        // ==================== ITimelineItemsSource ====================

        int ITimelineItemsSource.Version => unchecked(_dataVersion + _bindings.Version);

        bool ITimelineItemsSource.TryGetItem(int id, out TimelineItem item) => _items.TryGetValue(id, out item);

        string ITimelineItemsSource.GetItemText(int id)
        {
            if (id == PlacementRowId)
                return _prefabModeService.ActivePlacement is { } placement
                    ? $"{placement.Name} ({placement.ObjectId.value}) [placement]" : "[placement]";

            return _bindings.TryGet(id, out var objectId) && _prefabModeService.ActivePrefab is { } prefab
                && prefab.Objects.TryGetValue(objectId, out var obj)
                ? $"{obj.Name} ({obj.ObjectId.value})" : id.ToString();
        }

        Color? ITimelineItemsSource.GetItemTint(int id) =>
            id == PlacementRowId ? _editorSettings.PrefabItemTintColor : null;

        // ==================== ITimelineLaneSource ====================

        int ITimelineLaneSource.Version => _dataVersion;
        string ITimelineLaneSource.GetLaneText(int lane) => $"Layer {lane}";

        private void BindItem(int id, ObjectId objectId)
        {
            _bindings.Bind(id, objectId);
            _objectIdToTimelineId[objectId] = id;
        }
    }
}
