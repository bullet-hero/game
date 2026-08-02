using System.Collections.Generic;
using BH.Core;
using BH.Core.Utils;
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
using BH.Shared.Utils;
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
    /// instead of Level.Game.Objects.
    ///
    /// Coordinates here are LOCAL to the active placement, exactly the same relationship a
    /// keyframe's Frame has to its owning object's StartFrame (see FrameUtils.ToLocalFrame/
    /// ToGlobalFrame, and LocalTimelineView which does the analogous thing per-object) - a
    /// template's own RectObject.StartFrame/EndFrame ARE already stored local (0 = the prefab's own
    /// start, see PrefabMaterializer.ApplyPlacementFrameOffset's own comment), so item positions are
    /// used as-is; only the placement's OWN row (in absolute/host-scope coordinates) and the time
    /// arrow (driven by PlayData's absolute simulation clock) need converting.
    ///
    /// Layer is local to a RectObject's immediate parent everywhere in the project now (see
    /// BH.Core.Utils.LayerMath), not baked/offset like Frame - a template's own top-level object
    /// (no parent inside the template) naturally resolves to an effective layer equal to its own
    /// raw Layer, i.e. "root = 0" falls out of LayerMath.GetGlobalLayer for free when the scope
    /// passed in is the active Prefab template itself, with zero special-casing needed here.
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

        // "timeline-container" wraps the whole breadcrumb+toolbar+scrollviews block - swapped out
        // for _placeholder whenever Prefab Mode isn't active, same pattern as LocalTimelineView's
        // own "Select something" placeholder.
        private readonly VisualElement _content;
        private readonly VisualElement _placeholder;

        private readonly Dictionary<int, TimelineItem> _items = new();
        private readonly TimelineBindings<ObjectId> _bindings = new();
        private readonly Dictionary<ObjectId, int> _objectIdToTimelineId = new();

        // The placement itself is shown as a reference row at this fixed sentinel timelineId, bound
        // (like every content row) to its own REAL ObjectId - clicking it selects the placement
        // exactly like any other object. It lives in whichever scope hosted it, not in
        // ActiveObjectScope (the template being edited here) - GameData.ActivePlacement/
        // ActivePlacementHostScope + IObjectTargetedOperation (see EditorExtensions.Execute) are
        // what let InspectorView/edits resolve and target it correctly regardless.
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
            _content = root.Q<VisualElement>("timeline-container");
            _placeholder = root.Q<VisualElement>("prefab-timeline-placeholder");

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
            else UpdateActiveVisibility();
            return;

            void Close(ClickEvent _) => _prefabModeService.ExitPrefabMode();
        }

        // Swaps the whole timeline (breadcrumb + toolbar + scrollviews) for a "Not editing a
        // Prefab" placeholder while Prefab Mode isn't active - same pattern as LocalTimelineView's
        // own "Select something" placeholder.
        private void UpdateActiveVisibility()
        {
            var active = _prefabModeService.IsActive;
            _content.style.display = active ? DisplayStyle.Flex : DisplayStyle.None;
            _placeholder.style.display = active ? DisplayStyle.None : DisplayStyle.Flex;
        }

        // ==================== Real data ====================

        // Leaves the tab showing nothing (rather than a stale snapshot of whatever was last edited)
        // if the author navigates back to it manually after Exit - Rebuild() already overwrites
        // this the moment Prefab Mode is entered again, for the same or a different placement.
        private void ClearAll()
        {
            UpdateActiveVisibility();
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

            UpdateActiveVisibility();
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

                // Already local (0 = the prefab's own start) - see PrefabMaterializer.
                // ApplyPlacementFrameOffset's comment - used as-is, no conversion needed here.
                var duration = math.max(obj.EndFrame - obj.StartFrame, 1);
                // Resolved WITHIN the template's own scope - a top-level object's parent chain
                // terminates here (Null/PrefabRoot aren't keys in prefab.Objects), so "root = 0"
                // falls out for free, see this type's header comment.
                var globalLayer = LayerMath.GetGlobalLayer(obj, prefab);

                minLane = math.min(minLane, globalLayer);
                maxLane = math.max(maxLane, globalLayer);

                var objectIdValue = obj.ObjectId.value;
                var item = new TimelineItem(objectIdValue, obj.StartFrame, duration, globalLayer);
                _items[objectIdValue] = item;
                AddTimelineItem(item);
                BindItem(objectIdValue, obj.ObjectId);
            }

            // The placement's own row - context/bounds only, see PlacementRowId's own comment. It
            // lives in the host scope's ABSOLUTE coordinates (its own StartFrame IS the local-space
            // anchor, by definition it always starts at local 0) and is shown at its own EFFECTIVE
            // layer resolved in the HOST scope (it may itself have ancestors there) - a content
            // object whose own effective layer (resolved within the template) coincides will
            // visually overlap it, same as it would in GlobalTimelineView for two ordinary objects
            // landing on the same effective layer.
            var placementDuration = math.max(placement.EndFrame - placement.StartFrame, 1);
            var placementLane = LayerMath.GetGlobalLayer(placement, _gameData.Level.Game);
            _items[PlacementRowId] = new TimelineItem(PlacementRowId, 0, placementDuration, placementLane);
            AddTimelineItem(_items[PlacementRowId]);
            // _bindings only (int -> ObjectId, needed for click resolution) - NOT
            // _objectIdToTimelineId (the ObjectId -> int reverse map used for selection highlight):
            // an inner template id and the placement's own host-scope id come from two independent
            // IObjectIdCounters and can coincidentally be numerically equal, which would make that
            // reverse map ambiguous. OnSelectionAdd/OnSelectionRemove special-case the placement's id
            // instead (see below).
            _bindings.Bind(PlacementRowId, placement.ObjectId);
            minLane = math.min(minLane, placementLane);
            maxLane = math.max(maxLane, placementLane);

            minLane = math.max(minLane, ValueRules.MinLayer);
            maxLane = math.min(maxLane, ValueRules.MaxLayer) + 1;

            SetSizeHorizontal(placementDuration, startPadFrames: 1);
            SetLaneRange(minLane, maxLane);
            _timeArrowDrawer.MaxFrame = placementDuration;

            unchecked { _dataVersion++; }
            Focus(0);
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
            if (_prefabModeService.ActivePlacement is { } placement && objectId == placement.ObjectId)
                _itemsDrawer.SetItemSelected(PlacementRowId, true);
            else if (_objectIdToTimelineId.TryGetValue(objectId, out var id))
                _itemsDrawer.SetItemSelected(id, true);
        }
        private void OnSelectionRemove(ObjectId objectId)
        {
            if (_prefabModeService.ActivePlacement is { } placement && objectId == placement.ObjectId)
                _itemsDrawer.SetItemSelected(PlacementRowId, false);
            else if (_objectIdToTimelineId.TryGetValue(objectId, out var id))
                _itemsDrawer.SetItemSelected(id, false);
        }

        // Same shape as GlobalTimelineView.OnItemsDragged, bounded by the active placement's own
        // StartFrame/EndFrame instead of [0, level FrameLength).
        private void OnItemsDragged((int[] ids, int deltaFrame, int deltaLane) drag)
        {
            var placement = _prefabModeService.ActivePlacement;
            var prefab = _prefabModeService.ActivePrefab;
            if (placement == null || prefab == null) return;

            var placementDuration = math.max(placement.EndFrame - placement.StartFrame, 1);

            foreach (var id in drag.ids)
            {
                if (!_bindings.TryGet(id, out var objectId)) continue;
                if (!prefab.Objects.TryGetValue(objectId, out var obj)) continue;

                var deltaFrame = drag.deltaFrame;
                var deltaLane = drag.deltaLane;

                // Objects here are already in the placement's own local space (0 = its start) - see
                // PrefabMaterializer.ApplyPlacementFrameOffset's comment - clamp against
                // [0, placementDuration], not the placement's own absolute StartFrame/EndFrame.
                var newStart = obj.StartFrame + deltaFrame;
                if (newStart < 0) deltaFrame -= newStart;
                var newEnd = obj.EndFrame + deltaFrame;
                if (newEnd > placementDuration) deltaFrame -= newEnd - placementDuration;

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
            if (!TryGetContextFrameLocalLayer(out var frame, out var layer, out var parentId)) return;
            var operation = _operationPool.Get<OpLevelCreateRectObject>();
            operation.Init(frame, layer, parentId);
            _levelEditor.Execute(operation, _gameData);
        }
        private void OnAddTextureFromContext()
        {
            if (!TryGetContextFrameLocalLayer(out var frame, out var layer, out var parentId)) return;
            var operation = _operationPool.Get<OpLevelCreateTextureObject>();
            operation.Init(frame, layer, parentId);
            _levelEditor.Execute(operation, _gameData);
        }
        private void OnAddEffectFromContext()
        {
            if (!TryGetContextFrameLocalLayer(out var frame, out var layer, out var parentId)) return;
            var operation = _operationPool.Get<OpLevelCreateEffectObject>();
            operation.Init(frame, layer, parentId);
            _levelEditor.Execute(operation, _gameData);
        }
        private void OnAddTextFromContext()
        {
            if (!TryGetContextFrameLocalLayer(out var frame, out var layer, out var parentId)) return;
            var operation = _operationPool.Get<OpLevelCreateTextObject>();
            operation.Init(frame, layer, parentId);
            _levelEditor.Execute(operation, _gameData);
        }
        // Nested prefab placement - bounded by Prefabs_MaxInheritanceLevel and cycle-checked (see
        // PrefabSelectorView) once the author picks its PrefabId via the Inspector afterward.
        private void OnAddPrefabFromContext()
        {
            if (!TryGetContextFrameLocalLayer(out var frame, out var layer, out var parentId)) return;
            var operation = _operationPool.Get<OpLevelCreatePrefabObject>();
            operation.Init(frame, layer, parentId);
            _levelEditor.Execute(operation, _gameData);
        }

        // The clicked lane is a GLOBAL/effective position resolved WITHIN the template's own scope
        // (see this type's header comment) - clamped as a global value, then converted to local by
        // subtracting the selected parent's own effective layer within that same scope, same
        // approach as GlobalTimelineView.TryGetContextFrameLocalLayer.
        private bool TryGetContextFrameLocalLayer(out int frame, out int layer, out ObjectId parentId)
        {
            frame = 0;
            layer = ValueRules.DefaultLayer;
            parentId = ObjectId.Null;
            var placement = _prefabModeService.ActivePlacement;
            var prefab = _prefabModeService.ActivePrefab;
            if (placement == null || prefab == null) return false;
            if (!_itemsDrawer.TryContentToFrameLane(ContextMenuClickPosition, out var frameFloat, out var lane)) return false;

            // New objects are created directly into the template (TargetScope == the Prefab), so
            // their StartFrame/EndFrame are stored LOCAL to the placement - clamp to [0, duration],
            // not the placement's own absolute StartFrame/EndFrame.
            var placementDuration = math.max(placement.EndFrame - placement.StartFrame, 1);
            frame = Mathf.Clamp(Mathf.RoundToInt(frameFloat), FrameRules.MinFrame, placementDuration);
            var globalLayer = math.clamp(lane, ValueRules.MinLayer, ValueRules.MaxLayer);

            parentId = GetSelectedParentId();
            layer = globalLayer - LayerMath.GetGlobalLayer(parentId, prefab);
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
        // The arrow is drawn in the SAME local frame-space as everything else on this timeline
        // ([0, placement duration]) - PlayData.timeLevel is always a GLOBAL level time, so it has to
        // be converted through the active placement's own StartFrame each way, same pattern as
        // LocalTimelineView's OnArrowFrameChanged/SyncArrowFromPlayData.
        private void OnArrowFrameChanged(int frame)
        {
            if (_gameData.Level == null) return;
            var placement = _prefabModeService.ActivePlacement;
            if (placement == null) return;

            var framerate = _gameData.Level.Settings.Framerate;
            var placementDuration = math.max(placement.EndFrame - placement.StartFrame, 1);
            var localFrame = math.clamp(frame, 0, placementDuration);
            var globalFrame = FrameUtils.ToGlobalFrame(localFrame, placement.StartFrame);
            _playData.timeLevel = globalFrame / (float)framerate;
        }
        private void SyncArrowFromPlayData()
        {
            if (_gameData.Level == null) return;
            var placement = _prefabModeService.ActivePlacement;
            if (placement == null) return;

            var framerate = _gameData.Level.Settings.Framerate;
            var placementDuration = math.max(placement.EndFrame - placement.StartFrame, 1);
            var globalFrame = (int)math.round(_playData.timeLevel * framerate);
            // ToLocalFrame asserts its RESULT isn't negative, so clamp the global playhead up to the
            // placement's own StartFrame BEFORE subtracting - mirrors LocalTimelineView's own guard.
            var clampedGlobalFrame = math.max(globalFrame, placement.StartFrame);
            var frame = math.clamp(FrameUtils.ToLocalFrame(clampedGlobalFrame, placement.StartFrame), 0, placementDuration);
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

        // Everything shown here - root row included - lives inside a Prefab template, so every
        // item gets the same tint unconditionally (unlike GlobalTimelineView, which only tints the
        // subset of level-scope clips actually sourced from a prefab).
        Color? ITimelineItemsSource.GetItemTint(int id) => _editorSettings.PrefabItemTintColor;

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
