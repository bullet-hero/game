using System.Collections.Generic;
using BH.Core;
using BH.Core.Utils;
using BH.GameEditor;
using BH.GameEditor.Operations;
using BH.GameEditor.Operations.Objects;
using BH.GameEditor.Services;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.SettingGroups.GameEditor;
using BH.SDK.Models.Primitives;
using BH.SDK.Utils;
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
using BH.Shared.Logging;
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
    /// <summary> Prefab Mode's object timeline: a data editor over the active template's Objects in
    /// template-local frames, bounded by Prefab.Root's span, with no live preview (no time arrow, no
    /// PlayData sync). Selection and operations are the Level ones (TargetScope); the root row is no clip
    /// (PREFAB_MODE.md). </summary>
    public class PrefabTimelineView : BaseTimelineView, ITimelineItemsSource, ITimelineLaneSource
    {
        private readonly GameData _gameData;
        private readonly EditorSettings _editorSettings;
        private readonly LevelEditor _levelEditor;
        private readonly OperationPool _operationPool;
        private readonly PrefabModeService _prefabModeService;
        private readonly SelectionService _selection;
        private readonly MultiSelectModeService _multiSelectMode;

        private readonly FrameLinesDrawer _frameLinesDrawer;
        private readonly TimelineTimeFormatBinding _timeFormat;

        /// <summary> The first lane drawn IN FRONT of the avatar - see LevelTimelineView. </summary>
        private const int AvatarLane = 1;

        private readonly LaneLinesDrawer _laneLinesDrawer;
        private readonly LaneLinesDrawer _laneAccentDrawer;
        private readonly TimelineItemsDrawer _itemsDrawer;
        private readonly FrameTextDrawer _frameTextDrawer;
        private readonly LaneTextDrawer _laneTextDrawer;
        private readonly TimelineMarqueeDrawer _marqueeDrawer;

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

        // What the template does not draw (LevelTimelineView._inactiveIds). The ROOT is folded in by hand:
        // it is a FIELD, so ActiveMath's walk stops one short of it, and a template whose root is off draws
        // nothing.
        private readonly HashSet<ObjectId> _inactiveIds = new();

        // A drag's own working sets, reused rather than allocated per gesture - LevelTimelineView
        // carries the same four for the same reason.
        private readonly List<ObjectId> _draggedObjects = new();
        private readonly List<ObjectId> _carriedBuffer = new();

        // Reused rather than allocated per change: ReportSelection takes a collection and the
        // service copies out of it, so it never outlives the call.
        private readonly List<ObjectId> _selectionBuffer = new();
        private readonly HashSet<ObjectId> _carriedObjects = new();
        private readonly List<int> _carriedItems = new();

        // Folding: LevelTimelineView's two sets, same rules. The ROOT is a parent like any other, so folding
        // it hides the whole template.
        private readonly HashSet<ObjectId> _hiddenIds = new();
        private readonly HashSet<ObjectId> _parentIds = new();

        // The root's row (Prefab.Root): selectable, mapped in _objectIdToTimelineId, never bound in
        // _bindings. Its id is its own: a TimelineItem is keyed by int and -3 is a legal lane, not a legal
        // row id.
        private const int PlacementRowId = int.MinValue;

        // One pass over the template resolves every span, parents before children - see
        // FrameSpanFitMath's own note on why this is a cache rather than an iterative walk.
        private readonly Dictionary<ObjectId, FrameSpan> _spanResolveCache = new();

        private int _dataVersion;

        private readonly ILocalizedText _text;

        private readonly EditorCommandRegistry _commands;

        private readonly ExpansionService _expansions;
        private readonly ExpansionMaskView _expansionMask;

        // Rebuilt per opening, like every other context menu here (see ContextMenuItem's header).
        private readonly List<ContextMenuItem> _addMenuItems = new(5);

        public PrefabTimelineView(GameData gameData, EditorSettings settings, KeybindingsService keybindings,
            TimelineToolModeService toolMode, PrefabModeService prefabModeService, LevelEditor levelEditor,
            SelectionService selection, MultiSelectModeService multiSelectMode,
            OperationPool operationPool, ContextMenuView contextMenu, EditorAvatarService avatar,
            ILocalizedText text, EditorCommandRegistry commands, ExpansionService expansions,
            ExpansionMaskView expansionMask, VisualElement root)
            : base(keybindings, toolMode, contextMenu, avatar, settings.Timeline.Config,
                settings.Timeline,
                gameData.Settings.GameEditor.Timeline.SnapThresholdPx,
                gameData.Settings.GameEditor.Selection.LongPressMoveThreshold, root)
        {
            _text = text;
            _gameData = gameData;
            _editorSettings = settings;
            _levelEditor = levelEditor;
            _operationPool = operationPool;
            _prefabModeService = prefabModeService;
            _selection = selection;
            _multiSelectMode = multiSelectMode;
            _commands = commands;
            _expansions = expansions;
            _expansionMask = expansionMask;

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
            // Same boundary the level timeline accents, for the same reason - a template's content
            // is placed into a level and draws against the same avatar.
            _laneLinesDrawer = new LaneLinesDrawer(settings.Timeline.LaneLines, accentLane: AvatarLane);
            _laneAccentDrawer = new LaneLinesDrawer(settings.Timeline.LaneLines, accentLane: AvatarLane,
                accentOnly: true);
            _itemsDrawer = new TimelineItemsDrawer(settings.Timeline.Items, this,
                edgeScrollDelaySeconds: settings.Timeline.EdgeScrollDelaySeconds);
            _frameTextDrawer = new FrameTextDrawer(settings.Timeline.FrameText, _timeFormat);
            _laneTextDrawer = new LaneTextDrawer(settings.Timeline.LaneText, this);

            // WithGrid for LevelTimelineView's reason: the box has to be drawn on the same grid as
            // the clips it catches, and this timeline's grid is Timeline.Items'.
            _marqueeDrawer = new TimelineMarqueeDrawer(settings.Timeline.Marquee
                .WithGrid(settings.Timeline.Items.pixelsPerFrame, settings.Timeline.Items.laneHeight));
        }

        protected override ITimelineTimeFormatSource TimeFormat => _timeFormat;

        protected override ExpansionService Expansions => _expansions;

        /// <summary> What answers a row's KIND, which is what its fold state resolves against.
        /// Null outside Prefab Mode, like every other read of the active template here. </summary>
        private IObjectScope Scope => _prefabModeService.ActivePrefab;

        protected override ExpansionMaskView MaskWindow => _expansionMask;

        protected override EditorSelectionSettings SelectionSettings
            => _gameData.Settings.GameEditor.Selection;

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            RegisterDrawer(_frameLinesDrawer);
            RegisterDrawer(_laneLinesDrawer);
            RegisterDrawer(_laneAccentDrawer);
            RegisterDrawer(_itemsDrawer);
            RegisterDrawer(_frameTextDrawer);
            RegisterDrawer(_laneTextDrawer);
            // Last of all, so the box draws over the clips - it is the only layer here that reports
            // a gesture rather than the template's own content.
            RegisterMarquee(_marqueeDrawer);

            _bindings.AddTo(Disposables);
            _bindings.OnChanged.Subscribe(_ => MarkDirty()).AddTo(Disposables);

            _close.SubscribeCallback<ClickEvent>(Close).AddTo(Disposables);

            SetupInteraction();

            _prefabModeService.ModeChanged.Subscribe(active =>
            {
                if (active)
                {
                    Rebuild();
                    ResetView();
                }
                else ClearAll();
            }).AddTo(Disposables);
            _prefabModeService.SelectionClearRequested.Subscribe(_ => ClearSelection()).AddTo(Disposables);
            _prefabModeService.SelectionRequested.Subscribe(SelectObjects).AddTo(Disposables);

            // The clip visuals and bound panels hang off the SERVICE, not the click handler, so a marquee, a
            // bridge request and a pop bind identically. OnChanged fires once per real mutation; the
            // highlight follows OnAdd/OnRemove/OnReaffirm.
            _selection.OnAdd.Subscribe(OnSelectionAdd).AddTo(Disposables);
            _selection.OnReaffirm.Subscribe(OnSelectionAdd).AddTo(Disposables);
            _selection.OnRemove.Subscribe(OnSelectionRemove).AddTo(Disposables);
            _selection.OnChanged.Subscribe(_ => OnSelectionChanged()).AddTo(Disposables);
            _levelEditor.AnyApplied.Subscribe(_ => RebuildOrDefer()).AddTo(Disposables);
            // A fold changes which objects get a row at all - a full rebuild, like every
            // applied operation.
            _expansions.Changed.Subscribe(_ =>
            {
                if (_prefabModeService.IsActive) Rebuild();
            }).AddTo(Disposables);

            if (_prefabModeService.IsActive)
            {
                Rebuild();
                ResetView();
            }
            else UpdateActiveVisibility();

            return;

            void Close(ClickEvent _) => _prefabModeService.ExitPrefabMode();
        }

        // Swaps the whole timeline for a "Not editing a Prefab" placeholder. The breadcrumb and button row
        // are SIBLINGS of the body, so both are hidden explicitly.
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
            ClearSelection();
            ClearTimeline();
            _items.Clear();
            _bindings.Clear();
            _objectIdToTimelineId.Clear();
            _prefabTaggedIds.Clear();
            _inactiveIds.Clear();
            _hiddenIds.Clear();
            _parentIds.Clear();
            _title.text = string.Empty;
            unchecked
            {
                _dataVersion++;
            }
        }

        protected override void RebuildData()
        {
            if (_prefabModeService.IsActive) Rebuild();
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
            _inactiveIds.Clear();

            // THE CHAIN, not this template's name alone: sessions nest, and at depth one this reads
            // exactly as it did before nesting landed (PrefabModeNames.Chain), so the string keeps
            // its single {0}.
            _title.text = _text.Get("editor_prefab-timeline_title",
                PrefabModeNames.Chain(_prefabModeService.Frames));

            // The Level timeline's rule from the same place (PrefabTintRules): a nested placement's id plus
            // every id it already flattened into this template.
            PrefabTintRules.CollectPrefabSourced(prefab, _prefabTaggedIds);

            // Its own two passes over the template, for CollectPrefabSourced's reason: a parent
            // can be reached before or after its children in dictionary order.
            TimelineCollapseRules.CollectHidden(prefab, _expansions.Timeline, _hiddenIds);
            TimelineCollapseRules.CollectParents(prefab, _parentIds);

            var minLane = _editorSettings.Timeline.DefaultMinLayer;
            var maxLane = _editorSettings.Timeline.DefaultMaxLayer;

            _spanResolveCache.Clear();

            var rootActive = prefab.Root.Active;
            if (!rootActive) _inactiveIds.Add(ObjectId.PrefabRoot);

            foreach (var pair in prefab.Objects)
            {
                var obj = pair.Value;
                if (!obj.ObjectId.IsValid()) continue;

                // Folded away by an ancestor - no row, exactly as on the level timeline.
                if (_hiddenIds.Contains(obj.ObjectId)) continue;

                // What it PLAYS AS, as LevelTimelineView: a top-level object's parent is the ROOT, whose
                // span is the template's whole timeline, so an anchored child is drawn at the template's
                // length. Spans are already template-local; no conversion.
                if (!FrameSpanFitMath.TryResolve(prefab, obj.ObjectId, _spanResolveCache,
                        out var played)) continue;

                // Resolved WITHIN the template's own scope - a top-level object hangs off the root,
                // whose Layer is pinned at zero, so "root = 0" falls out for free. See this type's
                // header comment.
                var globalLayer = LayerMath.GetGlobalLayer(obj, prefab);

                // Inherited exactly as the layer beside it is - plus the root, which the walk
                // cannot see (see _inactiveIds).
                if (!rootActive || !ActiveMath.IsActiveInHierarchy(obj, prefab))
                    _inactiveIds.Add(obj.ObjectId);

                minLane = math.min(minLane, globalLayer);
                maxLane = math.max(maxLane, globalLayer);

                var objectIdValue = obj.ObjectId.value;
                var item = new TimelineItem(objectIdValue, played.StartFrame, played.FrameDuration,
                    globalLayer);
                _items[objectIdValue] = item;
                BindItem(objectIdValue, obj.ObjectId);
            }

            // The root's own span on lane 0 (its Layer is pinned at zero); RulePrefabRootFixed keeps it
            // starting on FrameRules.MinFrame.
            var rootSpan = prefab.Root.Span;
            var prefabDuration = rootSpan.FrameDuration;
            _items[PlacementRowId] =
                new TimelineItem(PlacementRowId, rootSpan.StartFrame, prefabDuration, 0);

            // MAPPED FOR SELECTION, NOT BOUND: _objectIdToTimelineId feeds highlight and navigation,
            // _bindings feeds every mutating gesture, so drag, resize, slip and cut skip the root by
            // construction.
            _objectIdToTimelineId[ObjectId.PrefabRoot] = PlacementRowId;

            RebuildTimeline(_items.Values);
            minLane = math.min(minLane, 0);
            maxLane = math.max(maxLane, 0);

            minLane = math.max(minLane, ValueRules.MinLayer);
            maxLane = math.min(maxLane, ValueRules.MaxLayer) + 1;

            SetSizeHorizontal(prefabDuration, startPadFrames: 1, endPadFrames: 1);
            SetLaneRange(minLane, maxLane);

            // _itemsDrawer's own per-id selected-state persists across a full item-set rebuild by
            // itself (ids here are stable ObjectId values, not regenerated per rebuild), but
            // reasserting explicitly is cheap and doesn't depend on that implementation detail.
            foreach (var selectedId in _selection.SelectedIds)
                if (_objectIdToTimelineId.TryGetValue(selectedId, out var selectedTimelineId))
                    _itemsDrawer.SetItemSelected(selectedTimelineId, true);

            unchecked
            {
                _dataVersion++;
            }
        }

        // NOT PART OF Rebuild: a rebuild runs on every applied operation, and resetting the scroll inside it
        // yanked the view back to the root row after every edit.
        private void ResetView()
        {
            Focus(0);
            FocusLaneTop(0);
        }

        // ==================== Interaction ====================

        private void SetupInteraction()
        {
            _itemsDrawer.ItemClicked.Subscribe(OnTimelineItemClicked).AddTo(Disposables);
            _itemsDrawer.ItemDoubleClicked.Subscribe(OnTimelineItemDoubleClicked).AddTo(Disposables);
            _itemsDrawer.EmptyAreaClicked.Subscribe(_ => _selection.DeselectAll()).AddTo(Disposables);
            _itemsDrawer.ItemsDragged.Subscribe(OnItemsDragged).AddTo(Disposables);

            _itemsDrawer.ToolMode = ActiveTool;
            _itemsDrawer.GestureStarted = RebuildSnapCandidates;
            _itemsDrawer.CollectCarriedItems = CollectCarriedItems;
            _itemsDrawer.SnapFrame = SnapFrame;
            _itemsDrawer.SnapSpanStart = SnapSpanStart;

            _itemsDrawer.ItemEdgeDragged.Subscribe(OnItemEdgeDragged).AddTo(Disposables);
            _itemsDrawer.ItemsSlipped.Subscribe(OnItemsSlipped).AddTo(Disposables);
            _itemsDrawer.ItemCut.Subscribe(OnItemCut).AddTo(Disposables);
        }

        // ==================== Edges / Scissors / snapping ====================

        /// <summary> All four - a template's clips take the same gestures the level's do. </summary>
        protected override TimelineToolModeMask SupportedModes => TimelineToolModeMask.All;

        protected override TimelineToolScope ToolScope => TimelineToolScope.Prefab;

        // LevelTimelineView's bodies, verbatim: the box ADDS rather than replaces, and catching more
        // than one enters the sticky mode or the next plain click would throw the box away.
        protected override void OnMarqueeSelected(IReadOnlyList<int> ids)
        {
            for (var i = 0; i < ids.Count; i++)
            {
                if (!_bindings.TryGet(ids[i], out var objectId)) continue;
                if (_selection.IsSelected(objectId)) continue;
                _selection.Select(objectId);
            }

            if (_selection.SelectedCount > 1) _multiSelectMode.Enter();
        }

        protected override void ClearMarqueeSelection() => _selection.DeselectAll();

        protected override void CancelItemGestures() => _itemsDrawer.CancelGesture();

        // A press on a clip opens no menu, as on every other timeline (BaseTimelineView
        // .OpenContextMenu) - without this the add menu opened over a template's clips.
        protected override bool IsOverItem(float2 contentPosition)
            => _itemsDrawer.TryGetItemAt(contentPosition, out _);

        protected override void OnToolChanged(TimelineToolMode tool) => _itemsDrawer.ToolMode = tool;

        // The template's own clips and two bounds, in its own frame space. No playhead (no TimeArrowDrawer)
        // and no level markers: a template is not placed anywhere.
        protected override void CollectSnapFrames(List<int> buffer)
        {
            base.CollectSnapFrames(buffer);
            if (_prefabModeService.ActivePrefab is not { } prefab) return;

            foreach (var pair in _items)
            {
                if (pair.Key == PlacementRowId) continue; // the root spans the whole template
                if (_bindings.TryGet(pair.Key, out var objectId)
                    && (_selection.IsSelected(objectId) || _carriedObjects.Contains(objectId))) continue;

                TimelineSnapMath.AddCandidate(buffer, (int)math.round(pair.Value.StartX));
                TimelineSnapMath.AddCandidate(buffer, (int)math.round(pair.Value.EndX));
            }

            TimelineSnapMath.AddCandidate(buffer, prefab.Root.Span.FrameDuration);
        }

        // Same three gestures as the Level timeline, placement branches included (a template holds NESTED
        // placements). Operations carry TargetScope, and the resync fans out to every placement of this
        // template.
        private void OnItemEdgeDragged((int id, TimelineItemEdge edge, int deltaFrame) drag)
        {
            if (_prefabModeService.ActivePrefab is not { } prefab) return;
            if (!_bindings.TryGet(drag.id, out var objectId)) return;
            if (!prefab.Objects.TryGetValue(objectId, out var obj)) return;

            var span = TimelineDragMath.ResizeSpan(obj.Span, drag.edge, drag.deltaFrame);
            if (span.Equals(obj.Span)) return;

            if (obj is PrefabObject placement && drag.edge == TimelineItemEdge.Start)
            {
                var offset = PlacementTrimMath.OffsetAfterStartTrim(placement.PlacementOffset, obj.Span, span);

                using var trim = _levelEditor.BeginGroup(_operationPool, _gameData, "op_level_object_span");
                trim.Add<OpLevelObjectSpan>().Init(objectId, span);
                trim.Add<OpLevelObjectPlacementOffset>().Init(objectId, offset);
                trim.Commit();
                return;
            }

            var operation = _operationPool.Get<OpLevelObjectSpan>();
            operation.Init(objectId, span);
            _levelEditor.Execute(operation, _gameData);
        }

        // ONE GROUP, NOT N EXECUTES. This used to run one operation per item, so a slip of three
        // objects cost three undo presses to take back - the level timeline's own handler has been
        // a group since it was written, and the two say the same thing now.
        private void OnItemsSlipped((int[] ids, int deltaFrame) slip)
        {
            if (_prefabModeService.ActivePrefab is not { } prefab) return;

            using var group = _levelEditor.BeginGroup(_operationPool, _gameData, "op_level_object_slip");
            for (var i = 0; i < slip.ids.Length; i++)
            {
                if (!_bindings.TryGet(slip.ids[i], out var objectId)) continue;
                if (!prefab.Objects.TryGetValue(objectId, out var obj)) continue;

                if (obj is PrefabObject placement)
                {
                    group.Add<OpLevelObjectPlacementOffset>().Init(objectId,
                        PlacementTrimMath.OffsetAfterSlip(placement.PlacementOffset, slip.deltaFrame, obj.Span));
                    continue;
                }

                var operation = group.Add<OpLevelObjectSlip>();
                operation.Init(objectId, slip.deltaFrame);
            }

            group.Commit();
        }

        // The CanCut pre-check the level timeline has and this one did not: a refusal inside Redo
        // still leaves an operation on the undo stack that does nothing.
        private void OnItemCut((int id, int frame) cut)
        {
            if (_prefabModeService.ActivePrefab is not { } prefab) return;
            if (!_bindings.TryGet(cut.id, out var objectId)) return;
            if (!prefab.Objects.ContainsKey(objectId)) return;

            if (!OpLevelObjectSplit.CanCut(prefab, objectId))
            {
                BHLogger.LogError(OpLevelObjectSplit.PrefabRefusal);
                return;
            }

            var operation = _operationPool.Get<OpLevelObjectSplit>();
            operation.Init(objectId, cut.frame);
            _levelEditor.Execute(operation, _gameData);
        }

        // The root's row folds like any other, by the id it stands for - it is the one row here
        // whose object is a FIELD rather than an entry in Objects, so it is addressed through
        // ResolveFoldId rather than through _bindings, which it is deliberately absent from.
        private void OnTimelineItemDoubleClicked(int id)
        {
            if (_prefabModeService.ActivePrefab == null) return;
            if (!TryResolveFoldId(id, out var objectId)) return;
            if (!_parentIds.Contains(objectId)) return;

            var scope = Scope;
            var expansion = _expansions.Timeline;
            var expanded = TimelineCollapseRules.IsExpandedRow(scope, expansion, objectId);

            if (scope.TryGetObject(objectId, out var obj)) expansion.Set(objectId, obj.GetModelType(), !expanded);
            else expansion.Set(objectId, !expanded);

            _expansions.Notify();
        }

        // The root row stands for ObjectId.PrefabRoot; every other row is an ordinary binding.
        private bool TryResolveFoldId(int id, out ObjectId objectId)
        {
            if (id == PlacementRowId)
            {
                objectId = ObjectId.PrefabRoot;
                return true;
            }

            return _bindings.TryGet(id, out objectId);
        }

        // OnTimelineItemClicked's structure as on the Level timeline: ctrl-click toggles AND enters sticky
        // mode, a plain click on a selected clip drops it, any other replaces. The ROOT row is an ordinary
        // target, resolved separately since it is not in _bindings.
        private void OnTimelineItemClicked(int id)
        {
            var objectId = id == PlacementRowId ? ObjectId.PrefabRoot : ObjectId.Null;
            if (objectId == ObjectId.Null && !_bindings.TryGet(id, out objectId)) return;

            if (_multiSelectMode.ModifierHeld) _multiSelectMode.Enter();

            if (EditorInputRoles.ResolveSelectionClick(_multiSelectMode.AdditiveClick) == SelectionClickAction.Toggle)
            {
                _selection.ToggleSelect(objectId);
            }
            else if (_selection.IsSelected(objectId))
            {
                _selection.Deselect(objectId);
            }
            else
            {
                _selection.DeselectAll();
                _selection.Select(objectId);
            }
        }

        // ==================== Arrow navigation (see BaseTimelineView) ====================

        // The root row is included, since it is an ordinary selection target now - an arrow landing
        // there selects the template's root exactly as clicking it does.
        protected override void CollectNavigationItems(List<TimelineItem> buffer)
        {
            foreach (var pair in _items)
                buffer.Add(pair.Value);
        }

        protected override void CollectNavigationOrigins(List<TimelineItem> buffer)
        {
            foreach (var objectId in _selection.SelectedIds)
                if (_objectIdToTimelineId.TryGetValue(objectId, out var id) && _items.TryGetValue(id, out var item))
                    buffer.Add(item);
        }

        // Replaces rather than toggles, exactly as it does on the level timeline: an arrow press can
        // never mean "and this one too".
        protected override void NavigateToItem(int id)
        {
            var objectId = id == PlacementRowId ? ObjectId.PrefabRoot : ObjectId.Null;
            if (objectId == ObjectId.Null && !_bindings.TryGet(id, out objectId)) return;

            _selection.DeselectAll();
            _selection.Select(objectId);
        }

        /// <summary> Direct entry point for InspectorPrefabModeView's own object list and for
        /// ClipboardService - selects objectId exactly as if its own row had been clicked. </summary>
        public void SelectObject(ObjectId objectId)
        {
            _selection.DeselectAll();
            _selection.Select(objectId);
        }

        /// <summary> Selects a whole set at once - what a pop restoring an outer template needs. </summary>
        public void SelectObjects(IReadOnlyCollection<ObjectId> objectIds)
        {
            _selection.DeselectAll();
            if (objectIds == null) return;
            foreach (var objectId in objectIds)
                _selection.Select(objectId);
        }

        public void ClearSelection() => _selection.DeselectAll();

        // Only unambiguous with exactly one object selected - LevelTimelineView.GetSelectedParentId.
        private ObjectId GetSelectedParentId()
        {
            if (_selection.SelectedCount != 1) return ObjectId.Null;

            foreach (var objectId in _selection.SelectedIds)
                return objectId;
            return ObjectId.Null;
        }

        private void OnSelectionAdd(ObjectId objectId)
        {
            if (!_prefabModeService.IsActive) return;
            if (_objectIdToTimelineId.TryGetValue(objectId, out var timelineId))
                _itemsDrawer.SetItemSelected(timelineId, true);
        }

        private void OnSelectionRemove(ObjectId objectId)
        {
            if (!_prefabModeService.IsActive) return;
            if (_objectIdToTimelineId.TryGetValue(objectId, out var timelineId))
                _itemsDrawer.SetItemSelected(timelineId, false);
        }

        // Reported unconditionally: whether a report counts is PrefabModeService's decision (it drops
        // transition-caused ones), and a pop restores the outer template from it.
        private void OnSelectionChanged()
        {
            if (!_prefabModeService.IsActive) return;

            _selectionBuffer.Clear();
            foreach (var objectId in _selection.SelectedIds)
                _selectionBuffer.Add(objectId);

            _prefabModeService.ReportSelection(_selectionBuffer);
        }

        // As LevelTimelineView.OnItemsDragged, bounded by the template's timeline (root span). The root row
        // is never draggable by construction: it is not in _bindings, so the TryGet below skips it.
        private void OnItemsDragged((int[] ids, int deltaFrame, int deltaLane) drag)
        {
            var prefab = _prefabModeService.ActivePrefab;
            if (prefab == null) return;

            var prefabDuration = prefab.Root.Span.FrameDuration;

            var draggedIds = ResolveDraggedObjects(drag.ids);

            foreach (var objectId in draggedIds)
            {
                if (!prefab.Objects.TryGetValue(objectId, out var obj)) continue;

                // Carried by another dragged clip - see OpLevelObjectMove.IsCarried. Prefab Mode
                // selects one object at a time today, so this only triggers once multiselect lands
                // here; it costs nothing and stops the double shift by construction.
                if (OpLevelObjectMove.IsCarried(prefab, objectId, draggedIds)) continue;

                var deltaFrame = drag.deltaFrame;
                var deltaLane = drag.deltaLane;

                // Template-local frames: clamp against the template's duration, not a placement's span. The
                // clamp covers everything the move carries.
                deltaFrame = OpLevelObjectMove.ClampDelta(prefab, objectId, deltaFrame, 0, prefabDuration);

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

        private List<ObjectId> ResolveDraggedObjects(int[] ids)
        {
            _draggedObjects.Clear();
            foreach (var id in ids)
                if (_bindings.TryGet(id, out var objectId))
                    _draggedObjects.Add(objectId);
            return _draggedObjects;
        }

        // The rows the drag moves unselected: LevelTimelineView.CollectCarriedItems over the template's
        // scope; the root has no clip to move.
        private List<int> CollectCarriedItems()
        {
            _carriedItems.Clear();
            _carriedObjects.Clear();
            if (_prefabModeService.ActivePrefab is not { } prefab) return _carriedItems;

            foreach (var objectId in _selection.SelectedIds)
            {
                OpLevelObjectMove.CollectCarried(prefab, objectId, _carriedBuffer);
                foreach (var carriedId in _carriedBuffer)
                {
                    if (_selection.IsSelected(carriedId)) continue;
                    if (!_carriedObjects.Add(carriedId)) continue;
                    if (_objectIdToTimelineId.TryGetValue(carriedId, out var itemId))
                        _carriedItems.Add(itemId);
                }
            }

            return _carriedItems;
        }

        // ==================== Context menu ====================

        protected override void BuildContextMenu(List<ContextMenuItem> items)
        {
            // The rows cannot BE the commands (each needs the pressed point, see EditorCommand), so they
            // borrow the commands' keys: one name per action.
            items.Add(ContextMenuItem.Of(_commands.GetLabel(EditorCommandIds.AddRect),
                OnAddRectFromContext, iconClass: "ctx-icon--rect"));
            items.Add(ContextMenuItem.Of(_commands.GetLabel(EditorCommandIds.AddShape),
                OnAddShapeFromContext, iconClass: "ctx-icon--shape"));
            items.Add(ContextMenuItem.Of(_commands.GetLabel(EditorCommandIds.AddEffect),
                OnAddEffectFromContext, iconClass: "ctx-icon--effect"));
            items.Add(ContextMenuItem.Of(_commands.GetLabel(EditorCommandIds.AddText),
                OnAddTextFromContext, iconClass: "ctx-icon--text"));
            items.Add(ContextMenuItem.Of(_commands.GetLabel(EditorCommandIds.AddPrefab),
                OnAddPrefabFromContext, iconClass: "ctx-icon--prefab"));
        }

        // The "+" creates at the playhead, in the placement's OWN local frames
        // (EditorFrameUtils.GetActiveFrame). Its rows are the registered commands, which land in this
        // template because EditorExtensions.Execute pins TargetScope to ActiveObjectScope.
        protected override void OnAddClicked()
        {
            if (_prefabModeService.ActivePrefab == null) return;

            _addMenuItems.Clear();
            EditorContextMenuItems.AppendAddObjectRows(_addMenuItems, _commands);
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

        // A nested placement is created pointing at NO template; depth (PrefabMaterializer.RefuseTooDeep)
        // and cycle (OpLevelObjectPrefabId, the one place an edge is added) are checked when its PrefabId is
        // picked. The picker's filter (PrefabSearchProvider) is an affordance, not the check.
        private void OnAddPrefabFromContext()
        {
            if (!TryGetContextFrameLocalLayer(out var frame, out var layer, out var parentId)) return;
            var operation = _operationPool.Get<OpLevelCreatePrefabObject>();
            operation.Init(frame, layer, parentId);
            _levelEditor.Execute(operation, _gameData);
        }

        // The lane is resolved WITHIN the template's scope, as
        // LevelTimelineView.TryGetContextFrameLocalLayer: clamped as a global, then made local by the
        // parent's effective layer.
        private bool TryGetContextFrameLocalLayer(out int frame, out int layer, out ObjectId parentId)
        {
            frame = 0;
            layer = ValueRules.DefaultLayer;
            parentId = ObjectId.Null;
            var prefab = _prefabModeService.ActivePrefab;
            if (prefab == null) return false;
            if (!_itemsDrawer.TryContentToFrameLane(ContextMenuClickPosition, out var frameFloat, out var lane))
                return false;

            // New objects are created directly into the template (TargetScope == the Prefab), so
            // their span is stored LOCAL to it - clamp to the template's own timeline.
            var prefabDuration = prefab.Root.Span.FrameDuration;
            frame = Mathf.Clamp(TimelineItemGeometry.ToFrameCell(frameFloat), FrameRules.MinFrame,
                FrameRules.LastFrameOf(prefabDuration));
            var globalLayer = math.clamp(lane, ValueRules.MinLayer, ValueRules.MaxLayer);

            // The selected object when there is exactly one, nothing otherwise: "parent this under
            // what I am pointing at" has no answer for a selection of five, and Null drops the new
            // object at the template's top level, which is the same fallback the level side takes.
            parentId = GetSelectedParentId();
            layer = globalLayer - LayerMath.GetGlobalLayer(parentId, prefab);
            return true;
        }

        // ==================== ITimelineItemsSource ====================

        int ITimelineItemsSource.Version => unchecked(_dataVersion + _bindings.Version);

        bool ITimelineItemsSource.TryGetItem(int id, out TimelineItem item) => _items.TryGetValue(id, out item);

        string ITimelineItemsSource.GetItemText(int id)
        {
            // The root's OWN name (editable in the inspector, so a fixed label would be a silent edit);
            // "[root]" is the fallback for an unnamed template.
            if (id == PlacementRowId)
            {
                var rootName = _prefabModeService.ActivePrefab?.Root?.Name;
                return FoldGlyph(ObjectId.PrefabRoot)
                       + (string.IsNullOrEmpty(rootName) ? "[root]" : rootName);
            }

            return _bindings.TryGet(id, out var objectId) && _prefabModeService.ActivePrefab is { } prefab
                                                          && prefab.Objects.TryGetValue(objectId, out var obj)
                ? $"{FoldGlyph(objectId)}{obj.Name} ({obj.ObjectId.value})"
                : id.ToString();
        }

        // Only nested-prefab-sourced rows get tinted (mirrors LevelTimelineView.GetItemTint exactly
        // - see _prefabTaggedIds above), not every row unconditionally - the root anchor is never in
        // _bindings so it naturally falls through to null (no tint) here too.
        Color? ITimelineItemsSource.GetItemTint(int id)
        {
            // The root row reaches this too, unlike before: it is not in _bindings, but it does
            // fold, and a folded row that did not say so would be a template drawing as one
            // empty clip with no explanation. It is never prefab-sourced.
            if (!TryResolveFoldId(id, out var objectId)) return null;

            var prefab = _prefabTaggedIds.Contains(objectId);
            var folded = _parentIds.Contains(objectId)
                         && !TimelineCollapseRules.IsExpandedRow(Scope, _expansions.Timeline, objectId);
            var inactive = _inactiveIds.Contains(objectId);

            Color? tint;
            if (folded)
                tint = prefab
                    ? TimelineCollapseTint.ForCollapsedPrefab(_editorSettings.Timeline.PrefabItemTintColor)
                    : TimelineCollapseTint.ForCollapsed();
            else
                tint = prefab ? _editorSettings.Timeline.PrefabItemTintColor : null;

            if (!inactive) return tint;

            return tint.HasValue
                ? TimelineInactiveTint.Apply(tint.Value)
                : TimelineInactiveTint.ForInactive();
        }

        private string FoldGlyph(ObjectId objectId)
            => TimelineFoldGlyph.For(_parentIds, Scope, _expansions.Timeline, objectId);

        // ==================== ITimelineLaneSource ====================

        int ITimelineLaneSource.Version => _dataVersion;

        // THE LANE IS A LAYER, AND A LAYER IS A NUMBER. The label used to read "Layer 3", which
        // spent the whole gutter on a word that is the same on every row - and on a phone the word
        // is all that fit, so the number it was labelling was the part that got truncated away.
        string ITimelineLaneSource.GetLaneText(int lane) => lane.ToString();

        bool ITimelineLaneSource.CenterLaneText => true;

        private void BindItem(int id, ObjectId objectId)
        {
            _bindings.Bind(id, objectId);
            _objectIdToTimelineId[objectId] = id;
        }
    }
}