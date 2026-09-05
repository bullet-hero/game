using System.Collections.Generic;
using BH.Core;
using BH.Core.Utils;
using BH.GameEditor;
using BH.GameEditor.Operations;
using BH.GameEditor.Operations.Objects;
using BH.GameEditor.Services;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.Services.GameEditor.Inspector;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Models.Search;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Timelines.Drawers;
using BH.Services.GameEditor.Timelines.Utils;
using BH.Services.GameEditor.Utils;
using BH.Services.GameEditor.ViewsUnmanaged;
using BH.Services.Shared;
using BH.Shared.Collections;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using UniRx;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UIElements;
using BH.Services.Shared.UI;
using BH.Services.Shared.ViewsUnmanaged;

namespace BH.Services.GameEditor.Timelines
{
    /// <summary>
    /// Prefab Mode's own object timeline - a self-contained data editor over
    /// PrefabModeService.ActivePrefab.Objects, deliberately isolated from the rest of the editor:
    /// no shared selection (SelectionService/KeySelectionService are never touched here - a content
    /// row click binds InspectorView/LocalTimelineView DIRECTLY, see Highlight/ClearHighlight), no
    /// live playback preview (no PlayData/time-arrow sync - materialized placements elsewhere in the
    /// level still update live via PrefabMaterializer.Resync, this timeline just doesn't scrub
    /// against that shared clock any more). Prefab Mode does not know or care which specific
    /// placement it was entered through - see PrefabModeService's own doc comment.
    ///
    /// Coordinates here are LOCAL to the template itself, exactly the same relationship a keyframe's
    /// Frame has to its owning object's span start (see FrameUtils.ToLocalFrame/ToGlobalFrame) - a
    /// template's own RectObject.Span IS already stored local (0 = the template's own
    /// start, see PrefabMaterializer.ApplyPlacementFrameOffset's own comment), so item positions are
    /// used as-is. The template's own editable frame range comes from Prefab.FrameDuration (an
    /// authored setting, editable via the right panel's "Prefab" tab - see InspectorPrefabModeView)
    /// instead of any specific placement's own span, since a template can be referenced
    /// by many/zero placements and has no live one to derive a range from any more.
    ///
    /// Layer is local to a RectObject's immediate parent everywhere in the project (see
    /// BH.Core.Utils.LayerMath), not baked/offset like Frame - a template's own top-level object (no
    /// parent inside the template) naturally resolves to an effective layer equal to its own raw
    /// Layer, i.e. "root = 0" falls out of LayerMath.GetGlobalLayer for free when the scope passed in
    /// is the active Prefab template itself, with zero special-casing needed here. The root anchor
    /// (PlacementRowId) is a purely VIRTUAL row - it has no backing ObjectId at all inside Prefab
    /// Mode (its id "isn't even known" here, by design): every object with an unset/PrefabRoot parent
    /// is automatically its child, it's always drawn pinned at lane 0/frame 0, and clicking it jumps
    /// to the right panel's "Prefab" tab (InspectorPrefabModeView, the template's own resource-level
    /// settings) instead of selecting anything.
    ///
    /// Creating/moving objects here works entirely through the SAME operations LevelTimelineView
    /// uses (OpLevelCreateRectObject, OpLevelObjectMove, ...) with zero special-casing - see
    /// LevelEditorOperation.TargetScope/EditorExtensions.Execute, which already redirect them at
    /// GameData.ActiveObjectScope (== ActivePrefab while Prefab Mode is active).
    /// </summary>
    public class PrefabTimelineView : BaseTimelineView, ITimelineItemsSource, ITimelineLaneSource
    {
        private readonly GameData _gameData;
        private readonly EditorSettings _editorSettings;
        private readonly LevelEditor _levelEditor;
        private readonly OperationPool _operationPool;
        private readonly PrefabModeService _prefabModeService;
        private readonly InspectorView _inspectorView;
        private readonly LocalTimelineView _localTimeline;
        private readonly EditorPanelsService _panels;

        private readonly FrameLinesDrawer _frameLinesDrawer;
        private readonly TimelineTimeFormatBinding _timeFormat;
        private readonly LaneLinesDrawer _laneLinesDrawer;
        private readonly TimelineItemsDrawer _itemsDrawer;
        private readonly FrameTextDrawer _frameTextDrawer;
        private readonly LaneTextDrawer _laneTextDrawer;

        private readonly Label _title;
        private readonly Button _close;

        // "timeline-container" wraps the whole breadcrumb+toolbar+scrollviews block - swapped out
        // for _placeholder whenever Prefab Mode isn't active, same pattern as LocalTimelineView's
        // own "Select something" placeholder.
        private readonly VisualElement _content;
        private readonly VisualElement _breadcrumb;
        private readonly VisualElement _placeholder;

        private readonly Dictionary<int, TimelineItem> _items = new();
        private readonly TimelineBindings<ObjectId> _bindings = new();
        private readonly Dictionary<ObjectId, int> _objectIdToTimelineId = new();
        // Nested PrefabObject placements (and their own already-flattened materialized children) -
        // mirrors LevelTimelineView's own _prefabTaggedIds pass exactly, so tinting stays consistent
        // between the two timelines (only genuinely prefab-sourced rows get tinted, not everything).
        private readonly HashSet<ObjectId> _prefabTaggedIds = new();

        // The root anchor - a purely visual/virtual row, see this type's own header comment. Never
        // added to _bindings (it has no ObjectId), never draggable, never selectable.
        private const int PlacementRowId = int.MinValue;

        // The one thing bound in the Inspector/Keyframe tabs at a time, driven entirely locally -
        // Prefab Mode never touches SelectionService/KeySelectionService (see this type's own header
        // comment). Exposed read-only for DeleteSelectionService's own prefab-scoped delete branch.
        private ObjectId? _highlightedId;
        public ObjectId? HighlightedObjectId => _highlightedId;

        private int _dataVersion;

        private readonly ILocalizedText _text;

        private readonly EditorCommandRegistry _commands;

        // Rebuilt per opening, like every other context menu here (see ContextMenuItem's header).
        private readonly List<ContextMenuItem> _addMenuItems = new(5);

        public PrefabTimelineView(GameData gameData, EditorSettings settings, KeybindingsService keybindings,
            TimelineToolModeService toolMode, PrefabModeService prefabModeService, LevelEditor levelEditor,
            OperationPool operationPool, InspectorView inspectorView, LocalTimelineView localTimeline,
            EditorPanelsService panels, ContextMenuView contextMenu, EditorAvatarService avatar,
            ILocalizedText text, EditorCommandRegistry commands, VisualElement root)
            : base(keybindings, toolMode, contextMenu, avatar, settings.Timeline.Config,
                gameData.Settings.GameEditor.Timeline.SnapThresholdPx, gameData.Settings.GameEditor.Selection.LongPressMoveThreshold, root)
        {
            _text = text;
            _gameData = gameData;
            _editorSettings = settings;
            _levelEditor = levelEditor;
            _operationPool = operationPool;
            _prefabModeService = prefabModeService;
            _inspectorView = inspectorView;
            _localTimeline = localTimeline;
            _panels = panels;
            _commands = commands;

            _title = root.Q<Label>("prefab-timeline-title");
            _close = root.Q<Button>("prefab-timeline-close");
            // "timeline-body", not "timeline-container": the latter names the inner scroll content
            // as well, and a Q for it resolves to whichever the pre-order walk reaches first.
            _content = root.Q<VisualElement>("timeline-body");
            _breadcrumb = root.Q<VisualElement>("prefab-timeline-breadcrumb");
            _placeholder = root.Q<VisualElement>("prefab-timeline-placeholder");

            // No bar index here, and that is the same call the missing beat-snap button makes: a
            // template's timeline is its own time, unrelated to the level's music, so BarsBeats has
            // no tempo map to resolve against and falls back to the plain time ruler.
            _timeFormat = new TimelineTimeFormatBinding(gameData);

            _frameLinesDrawer = new FrameLinesDrawer(settings.Timeline.FrameLines, _timeFormat);
            _laneLinesDrawer = new LaneLinesDrawer(settings.Timeline.LaneLines);
            _itemsDrawer = new TimelineItemsDrawer(settings.Timeline.Items, this);
            _frameTextDrawer = new FrameTextDrawer(settings.Timeline.FrameText, _timeFormat);
            _laneTextDrawer = new LaneTextDrawer(settings.Timeline.LaneText, this);
        }

        protected override ITimelineTimeFormatSource TimeFormat => _timeFormat;

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            RegisterDrawer(_frameLinesDrawer);
            RegisterDrawer(_laneLinesDrawer);
            RegisterDrawer(_itemsDrawer);
            RegisterDrawer(_frameTextDrawer);
            RegisterDrawer(_laneTextDrawer);

            _bindings.AddTo(Disposables);
            _bindings.OnChanged.Subscribe(_ => MarkDirty()).AddTo(Disposables);

            _close.SubscribeCallback<ClickEvent>(Close).AddTo(Disposables);

            SetupInteraction();

            _prefabModeService.ModeChanged.Subscribe(active =>
            {
                if (active) Rebuild();
                else ClearAll();
            }).AddTo(Disposables);
            _prefabModeService.HighlightClearRequested.Subscribe(_ => ClearHighlight()).AddTo(Disposables);
            _levelEditor.AnyApplied.Subscribe(_ =>
            {
                if (_prefabModeService.IsActive) Rebuild();
            }).AddTo(Disposables);

            if (_prefabModeService.IsActive) Rebuild();
            else UpdateActiveVisibility();
            return;

            void Close(ClickEvent _) => _prefabModeService.ExitPrefabMode();
        }

        // Swaps the whole timeline (breadcrumb + button row + scrollviews) for a "Not editing a
        // Prefab" placeholder while Prefab Mode isn't active - same pattern as LocalTimelineView's
        // own "Select something" placeholder. The breadcrumb and the button row are SIBLINGS of the
        // body rather than children of it, so both have to be hidden explicitly; left alone, "Save
        // & Close" for a Prefab nothing is editing floats above the placeholder.
        private void UpdateActiveVisibility()
        {
            var active = _prefabModeService.IsActive;
            _content.style.display = active ? DisplayStyle.Flex : DisplayStyle.None;
            _placeholder.style.display = active ? DisplayStyle.None : DisplayStyle.Flex;
            SetChromeVisible(active, _breadcrumb);
        }

        // ==================== Real data ====================

        // Leaves the tab showing nothing (rather than a stale snapshot of whatever was last edited)
        // if the author navigates back to it manually after Exit - Rebuild() already overwrites
        // this the moment Prefab Mode is entered again, for the same or a different template.
        private void ClearAll()
        {
            UpdateActiveVisibility();
            ClearHighlight();
            ClearTimeline();
            _items.Clear();
            _bindings.Clear();
            _objectIdToTimelineId.Clear();
            _prefabTaggedIds.Clear();
            _title.text = string.Empty;
            unchecked { _dataVersion++; }
        }

        private void Rebuild()
        {
            var prefab = _prefabModeService.ActivePrefab;
            if (prefab == null) return;

            UpdateActiveVisibility();
            ClearTimeline();
            _items.Clear();
            _bindings.Clear();
            _objectIdToTimelineId.Clear();
            _prefabTaggedIds.Clear();

            _title.text = _text.Get("editor_prefab-timeline_title",
                string.IsNullOrEmpty(prefab.Name) ? prefab.PrefabId.ToString() : prefab.Name);

            // Mirrors LevelTimelineView's own pass exactly (see that view's _prefabTaggedIds) - a
            // nested placement's own id, plus every id it already flattened into this template.
            foreach (var obj in prefab.Objects.Values)
            {
                if (obj is not PrefabObject nestedPlacement) continue;
                _prefabTaggedIds.Add(nestedPlacement.ObjectId);
                foreach (var outerId in nestedPlacement.ObjectIds.Values)
                    _prefabTaggedIds.Add(outerId);
            }

            var minLane = _editorSettings.Timeline.DefaultMinLayer;
            var maxLane = _editorSettings.Timeline.DefaultMaxLayer;

            foreach (var pair in prefab.Objects)
            {
                var obj = pair.Value;
                if (!obj.ObjectId.IsValid()) continue;

                // Already local (0 = the template's own start) - see PrefabMaterializer.
                // ApplyPlacementFrameOffset's comment - used as-is, no conversion needed here.
                var duration = obj.Span.FrameDuration;
                // Resolved WITHIN the template's own scope - a top-level object's parent chain
                // terminates here (Null/PrefabRoot aren't keys in prefab.Objects), so "root = 0"
                // falls out for free, see this type's header comment.
                var globalLayer = LayerMath.GetGlobalLayer(obj, prefab);

                minLane = math.min(minLane, globalLayer);
                maxLane = math.max(maxLane, globalLayer);

                var objectIdValue = obj.ObjectId.value;
                var item = new TimelineItem(objectIdValue, obj.Span.StartFrame, duration, globalLayer);
                _items[objectIdValue] = item;
                BindItem(objectIdValue, obj.ObjectId);
            }

            // The virtual root anchor - context only, see PlacementRowId's own comment and this
            // type's header comment. Always pinned at frame 0/lane 0 - it has no real object, no
            // span or Layer of its own to draw at.
            var prefabDuration = math.max(prefab.FrameDuration, FrameRules.MinFrameDuration);
            _items[PlacementRowId] = new TimelineItem(PlacementRowId, 0, prefabDuration, 0);

            RebuildTimeline(_items.Values);
            minLane = math.min(minLane, 0);
            maxLane = math.max(maxLane, 0);

            minLane = math.max(minLane, ValueRules.MinLayer);
            maxLane = math.min(maxLane, ValueRules.MaxLayer) + 1;

            SetSizeHorizontal(prefabDuration, startPadFrames: 1);
            SetLaneRange(minLane, maxLane);

            // _itemsDrawer's own per-id selected-state persists across a full item-set rebuild by
            // itself (ids here are stable ObjectId values, not regenerated per rebuild), but
            // reasserting explicitly is cheap and doesn't depend on that implementation detail.
            if (_highlightedId is { } highlightedId && _objectIdToTimelineId.TryGetValue(highlightedId, out var highlightedTimelineId))
                _itemsDrawer.SetItemSelected(highlightedTimelineId, true);

            unchecked { _dataVersion++; }
            Focus(0);
            FocusLaneTop(0);
        }

        // ==================== Interaction (local highlight, no SelectionService) ====================

        private void SetupInteraction()
        {
            _itemsDrawer.ItemClicked.Subscribe(OnTimelineItemClicked).AddTo(Disposables);
            _itemsDrawer.EmptyAreaClicked.Subscribe(_ => ClearHighlight()).AddTo(Disposables);
            _itemsDrawer.ItemsDragged.Subscribe(OnItemsDragged).AddTo(Disposables);

            _itemsDrawer.ToolMode = ActiveTool;
            _itemsDrawer.GestureStarted = RebuildSnapCandidates;
            _itemsDrawer.SnapFrame = SnapFrame;
            _itemsDrawer.SnapSpanStart = SnapSpanStart;

            _itemsDrawer.ItemEdgeDragged.Subscribe(OnItemEdgeDragged).AddTo(Disposables);
            _itemsDrawer.ItemsSlipped.Subscribe(OnItemsSlipped).AddTo(Disposables);
            _itemsDrawer.ItemBladed.Subscribe(OnItemBladed).AddTo(Disposables);
        }

        // ==================== Trim / Blade / snapping ====================

        protected override TimelineToolModeMask SupportedModes => TimelineToolModeMask.All;

        protected override void CancelPointerGestures() => _itemsDrawer.CancelGesture();

        protected override void OnToolChanged(TimelineToolMode tool) => _itemsDrawer.ToolMode = tool;

        // Everything on this timeline lives in the TEMPLATE's own frame space, so the candidates are
        // its own clips and its own two bounds. There is no playhead here (this view registers no
        // TimeArrowDrawer - see this type's header) and no level markers either: a template is not
        // placed anywhere yet, so a level frame means nothing to it.
        protected override void CollectSnapFrames(List<int> buffer)
        {
            base.CollectSnapFrames(buffer);
            if (_prefabModeService.ActivePrefab is not { } prefab) return;

            foreach (var pair in _items)
            {
                if (pair.Key == PlacementRowId) continue; // the virtual root spans the whole template
                if (_highlightedId is { } highlighted && _bindings.TryGet(pair.Key, out var objectId)
                                                      && objectId == highlighted) continue;

                TimelineSnapMath.AddCandidate(buffer, (int)math.round(pair.Value.StartX));
                TimelineSnapMath.AddCandidate(buffer, (int)math.round(pair.Value.EndX));
            }

            TimelineSnapMath.AddCandidate(buffer, math.max(prefab.FrameDuration, FrameRules.MinFrameDuration));
        }

        private void OnItemEdgeDragged((int id, TimelineItemEdge edge, int deltaFrame) drag)
        {
            if (_prefabModeService.ActivePrefab is not { } prefab) return;
            if (!_bindings.TryGet(drag.id, out var objectId)) return;
            if (!prefab.Objects.TryGetValue(objectId, out var obj)) return;

            var span = TimelineDragMath.ResizeSpan(obj.Span, drag.edge, drag.deltaFrame);
            if (span.Equals(obj.Span)) return;

            var operation = _operationPool.Get<OpLevelObjectSpan>();
            operation.Init(objectId, span);
            _levelEditor.Execute(operation, _gameData);
        }

        private void OnItemsSlipped((int[] ids, int deltaFrame) slip)
        {
            if (_prefabModeService.ActivePrefab is not { } prefab) return;

            for (var i = 0; i < slip.ids.Length; i++)
            {
                if (!_bindings.TryGet(slip.ids[i], out var objectId)) continue;
                if (!prefab.Objects.ContainsKey(objectId)) continue;

                var operation = _operationPool.Get<OpLevelObjectSlip>();
                operation.Init(objectId, slip.deltaFrame);
                _levelEditor.Execute(operation, _gameData);
            }
        }

        private void OnItemBladed((int id, int frame) cut)
        {
            if (_prefabModeService.ActivePrefab is not { } prefab) return;
            if (!_bindings.TryGet(cut.id, out var objectId)) return;
            if (!prefab.Objects.ContainsKey(objectId)) return;

            var operation = _operationPool.Get<OpLevelObjectSplit>();
            operation.Init(objectId, cut.frame);
            _levelEditor.Execute(operation, _gameData);
        }

        private void OnTimelineItemClicked(int id)
        {
            if (id == PlacementRowId)
            {
                // No object to select (see this type's own header comment on the virtual root) -
                // clears whatever was highlighted (clicking root is a deselect, same as clicking
                // empty space) and jumps to the "Prefab" Inspector tab (InspectorPrefabModeView)
                // instead, which shows the template's own resource-level settings.
                ClearHighlight();
                _panels.SetRightPanelTab(RightPanelTab.Prefab);
                return;
            }

            if (!_bindings.TryGet(id, out var objectId)) return;
            if (_prefabModeService.ActivePrefab is not { } prefab || !prefab.Objects.TryGetValue(objectId, out var obj)) return;

            Highlight(objectId, obj);
        }

        // ==================== Arrow navigation (see BaseTimelineView) ====================

        // The virtual root row is skipped outright: it stands for the placement itself rather than
        // for an object, and a click on it CLEARS the highlight - an arrow that landed there would
        // read as "navigation deselected everything" instead of as a move.
        protected override void CollectNavigationItems(List<TimelineItem> buffer)
        {
            foreach (var pair in _items)
            {
                if (pair.Key == PlacementRowId) continue;
                buffer.Add(pair.Value);
            }
        }
        protected override void CollectNavigationOrigins(List<TimelineItem> buffer)
        {
            if (_highlightedId is not { } objectId) return;
            if (_objectIdToTimelineId.TryGetValue(objectId, out var id) && _items.TryGetValue(id, out var item))
                buffer.Add(item);
        }
        protected override void NavigateToItem(int id)
        {
            if (!_bindings.TryGet(id, out var objectId)) return;
            HighlightObject(objectId);
        }

        /// <summary> Direct entry point for InspectorPrefabModeView's own object list - highlights
        /// objectId exactly as if its own row had been clicked here. </summary>
        public void HighlightObject(ObjectId objectId)
        {
            if (_prefabModeService.ActivePrefab is not { } prefab || !prefab.Objects.TryGetValue(objectId, out var obj)) return;
            Highlight(objectId, obj);
        }

        private void Highlight(ObjectId objectId, RectObject obj)
        {
            if (_highlightedId == objectId) return;
            ClearHighlight();

            _highlightedId = objectId;
            if (_objectIdToTimelineId.TryGetValue(objectId, out var timelineId))
                _itemsDrawer.SetItemSelected(timelineId, true);

            _inspectorView.BindPrefabObject(obj);
            _localTimeline.BindPrefabObject(obj);
            // Mirrors EditorPanelsService.OnObjectSelectionAdd's own auto-tab-switch for normal
            // SelectionService-driven selection - Prefab Mode's highlight bypasses that service
            // entirely (see this type's own header comment), so it needs to switch tabs itself.
            _panels.SetRightPanelTab(RightPanelTab.Object);
        }

        public void ClearHighlight()
        {
            if (_highlightedId is { } oldId && _objectIdToTimelineId.TryGetValue(oldId, out var oldTimelineId))
                _itemsDrawer.SetItemSelected(oldTimelineId, false);
            _highlightedId = null;

            _inspectorView.UnbindPrefabObject();
            _localTimeline.UnbindPrefabObject();
        }

        // Same shape as LevelTimelineView.OnItemsDragged, bounded by the template's own
        // Prefab.FrameDuration instead of the active placement's own span. The root
        // anchor is never draggable - it's never in _bindings, so TryGet below simply skips it.
        private void OnItemsDragged((int[] ids, int deltaFrame, int deltaLane) drag)
        {
            var prefab = _prefabModeService.ActivePrefab;
            if (prefab == null) return;

            var prefabDuration = math.max(prefab.FrameDuration, FrameRules.MinFrameDuration);

            foreach (var id in drag.ids)
            {
                if (!_bindings.TryGet(id, out var objectId)) continue;
                if (!prefab.Objects.TryGetValue(objectId, out var obj)) continue;

                var deltaFrame = drag.deltaFrame;
                var deltaLane = drag.deltaLane;

                // Objects here are already in the template's own local space (0 = its start) - see
                // PrefabMaterializer.ApplyPlacementFrameOffset's comment - clamp against
                // [0, prefabDuration), not any specific placement's absolute span.
                var newStart = obj.Span.StartFrame + deltaFrame;
                if (newStart < 0) deltaFrame -= newStart;
                var newEnd = obj.Span.EndFrame + deltaFrame;
                if (newEnd > prefabDuration) deltaFrame -= newEnd - prefabDuration;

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

        // No Multi Select entry, unlike every other timeline: Prefab Mode never shares
        // SelectionService (see this type's own header), so there is no multi-selection here to enter.
        protected override void BuildContextMenu(List<ContextMenuItem> items)
        {
            items.Add(ContextMenuItem.Of("Add Rect", OnAddRectFromContext, iconClass: "ctx-icon--rect"));
            items.Add(ContextMenuItem.Of("Add Texture", OnAddShapeFromContext, iconClass: "ctx-icon--shape"));
            items.Add(ContextMenuItem.Of("Add Effect", OnAddEffectFromContext, iconClass: "ctx-icon--effect"));
            items.Add(ContextMenuItem.Of("Add Text", OnAddTextFromContext, iconClass: "ctx-icon--text"));
            items.Add(ContextMenuItem.Of("Add Prefab", OnAddPrefabFromContext, iconClass: "ctx-icon--prefab"));
        }

        // The "+" has no press behind it, so it creates at the playhead instead of at a clicked
        // (frame, layer) - which inside a template means the playhead converted into the placement's
        // OWN local frames (EditorFrameUtils.GetActiveFrame). Nothing here has to arrange that:
        // these rows are the REGISTERED COMMANDS, the same five the toolbar's own "+" offers, and
        // they already land in this template because EditorExtensions.Execute pins TargetScope to
        // GameData.ActiveObjectScope - which Prefab Mode repointed at it.
        protected override void OnAddClicked()
        {
            if (_prefabModeService.ActivePrefab == null) return;

            _addMenuItems.Clear();
            _addMenuItems.Add(EditorContextMenuItems.OfCommand(_commands, EditorCommandIds.AddRect, "ctx-icon--rect"));
            _addMenuItems.Add(EditorContextMenuItems.OfCommand(_commands, EditorCommandIds.AddShape, "ctx-icon--shape"));
            _addMenuItems.Add(EditorContextMenuItems.OfCommand(_commands, EditorCommandIds.AddEffect, "ctx-icon--effect"));
            _addMenuItems.Add(EditorContextMenuItems.OfCommand(_commands, EditorCommandIds.AddText, "ctx-icon--text"));
            _addMenuItems.Add(EditorContextMenuItems.OfCommand(_commands, EditorCommandIds.AddPrefab, "ctx-icon--prefab"));
            OpenAddMenu(_addMenuItems);
        }

        private void OnAddRectFromContext()
        {
            if (!TryGetContextFrameLocalLayer(out var frame, out var layer, out var parentId)) return;
            var operation = _operationPool.Get<OpLevelCreateRectObject>();
            operation.Init(frame, layer, parentId);
            _levelEditor.Execute(operation, _gameData);
        }
        private void OnAddShapeFromContext()
        {
            if (!TryGetContextFrameLocalLayer(out var frame, out var layer, out var parentId)) return;
            var operation = _operationPool.Get<OpLevelCreateShapeObject>();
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
        // approach as LevelTimelineView.TryGetContextFrameLocalLayer.
        private bool TryGetContextFrameLocalLayer(out int frame, out int layer, out ObjectId parentId)
        {
            frame = 0;
            layer = ValueRules.DefaultLayer;
            parentId = ObjectId.Null;
            var prefab = _prefabModeService.ActivePrefab;
            if (prefab == null) return false;
            if (!_itemsDrawer.TryContentToFrameLane(ContextMenuClickPosition, out var frameFloat, out var lane)) return false;

            // New objects are created directly into the template (TargetScope == the Prefab), so
            // their span is stored LOCAL to it - clamp to [0, Prefab.FrameDuration).
            var prefabDuration = math.max(prefab.FrameDuration, FrameRules.MinFrameDuration);
            frame = Mathf.Clamp(Mathf.RoundToInt(frameFloat), FrameRules.MinFrame, prefabDuration);
            var globalLayer = math.clamp(lane, ValueRules.MinLayer, ValueRules.MaxLayer);

            parentId = _highlightedId ?? ObjectId.Null;
            layer = globalLayer - LayerMath.GetGlobalLayer(parentId, prefab);
            return true;
        }

        // ==================== ITimelineItemsSource ====================

        int ITimelineItemsSource.Version => unchecked(_dataVersion + _bindings.Version);

        bool ITimelineItemsSource.TryGetItem(int id, out TimelineItem item) => _items.TryGetValue(id, out item);

        string ITimelineItemsSource.GetItemText(int id)
        {
            // No backing object at all (see this type's header comment) - a fixed label.
            if (id == PlacementRowId) return "[root]";

            return _bindings.TryGet(id, out var objectId) && _prefabModeService.ActivePrefab is { } prefab
                && prefab.Objects.TryGetValue(objectId, out var obj)
                ? $"{obj.Name} ({obj.ObjectId.value})" : id.ToString();
        }

        // Only nested-prefab-sourced rows get tinted (mirrors LevelTimelineView.GetItemTint exactly
        // - see _prefabTaggedIds above), not every row unconditionally - the root anchor is never in
        // _bindings so it naturally falls through to null (no tint) here too.
        Color? ITimelineItemsSource.GetItemTint(int id) =>
            _bindings.TryGet(id, out var objectId) && _prefabTaggedIds.Contains(objectId)
                ? _editorSettings.Timeline.PrefabItemTintColor : null;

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
