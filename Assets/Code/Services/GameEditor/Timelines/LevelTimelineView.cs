using System;
using System.Collections.Generic;
using BH.Core;
using BH.Core.Services;
using BH.Core.Utils;
using BH.GameEditor;
using BH.GameEditor.Operations;
using BH.GameEditor.Operations.Objects;
using BH.GameEditor.Services;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.SettingGroups.GameEditor;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.SDK.Utils;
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
using BH.Services.Shared.UI;
using BH.Services.Shared.ViewsUnmanaged;
using BH.Shared.Collections;
using BH.Shared.Logging;
using BH.Shared.Utils;
using UniRx;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Timelines
{
    public class LevelTimelineView : BaseTimelineView, ITimelineItemsSource, ITimelineLaneSource,
        ITimelineMarkerSource
    {
        private readonly GameData _gameData;
        private readonly PlayData _playData;
        private readonly SelectionService _selection;
        private readonly EditorSettings _editorSettings;
        private readonly LevelEditor _levelEditor;
        private readonly OperationPool _operationPool;
        private readonly PlayerService _playerService;
        private readonly MultiSelectModeService _multiSelectMode;
        private readonly SelectionSummaryService _selectionSummary;
        private readonly SelectionRevealService _selectionReveal;
        private readonly ExpansionService _expansions;
        private readonly ExpansionMaskView _expansionMask;
        private readonly EditorCommandRegistry _commands;

        // Rebuilt per opening, like every other context menu here (see ContextMenuItem's header).
        private readonly List<ContextMenuItem> _addMenuItems = new(5);

        private readonly FrameLinesDrawer _frameLinesDrawer;
        /// <summary> The first lane drawn IN FRONT of the avatar - its top edge is the boundary
        /// the two lane-line drawers below accent. </summary>
        private const int AvatarLane = 1;

        private readonly LaneLinesDrawer _laneLinesDrawer;
        private readonly LaneLinesDrawer _laneAccentDrawer;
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

        // objectId -> TimelineItem as stored in the tree, which is keyed by objectId directly; _bindings
        // keeps a (id, id) pass-through.
        private readonly Dictionary<int, TimelineItem> _items = new();
        private readonly TimelineBindings<ObjectId> _bindings = new();
        private readonly Dictionary<ObjectId, int> _objectIdToTimelineId = new();

        // Every object that came from a placed PrefabObject instance - the placement itself, or one
        // of its materialized children (see BH.Core.Services.PrefabMaterializer) - rebuilt alongside
        // everything else in RebuildFromLevelState, consumed by GetItemTint.
        private readonly HashSet<ObjectId> _prefabTaggedIds = new();

        // Objects the level does not draw (own checkbox or an ancestor's, ActiveMath), collected in the
        // rebuild pass rather than asked per clip in GetItemTint.
        private readonly HashSet<ObjectId> _inactiveIds = new();

        // A drag's own working sets, reused rather than allocated per gesture: the dragged objects
        // in the order the drawer named them, and what those drags carry (see CollectCarriedItems).
        private readonly List<ObjectId> _draggedObjects = new();
        private readonly List<ObjectId> _carriedBuffer = new();
        private readonly HashSet<ObjectId> _carriedObjects = new();
        private readonly List<int> _carriedItems = new();

        // Folding (TimelineCollapseRules owns both answers): ids a collapsed ancestor hides (no clip at all)
        // and ids that are somebody's parent (they get a fold arrow).
        private readonly HashSet<ObjectId> _hiddenIds = new();
        private readonly HashSet<ObjectId> _parentIds = new();

        // Reused rather than allocated per rebuild - it holds one entry per object in the level,
        // and a rebuild runs after every applied operation (see RebuildFromLevelState).
        private readonly Dictionary<ObjectId, FrameSpan> _spanResolveCache = new();

        // Level frames ARE this timeline's frames, so markers land here unconverted - see
        // LocalTimelineView for the case that isn't true.
        private readonly List<TimelineMarker> _markers = new();

        private int _dataVersion;

        /// <summary> Current playhead frame. See TimeArrowDrawer.CurrentFrame/SetFrame. </summary>
        public int CurrentFrame => _timeArrowDrawer.CurrentFrame;

        public void SetCurrentFrame(int frame) => _timeArrowDrawer.SetFrame(frame);

        public LevelTimelineView(GameData gameData, PlayData playData, SelectionService selection,
            EditorSettings settings, KeybindingsService keybindings, MultiSelectModeService multiSelectMode,
            TimelineToolModeService toolMode, LevelEditor levelEditor, OperationPool operationPool,
            PlayerService playerService, ContextMenuView contextMenu, EditorAvatarService avatar,
            SelectionSummaryService selectionSummary, SelectionRevealService selectionReveal,
            ExpansionService expansions, ExpansionMaskView expansionMask,
            EditorCommandRegistry commands, PlayheadScrubTracker scrubTracker, VisualElement root)
            : base(keybindings, toolMode, contextMenu, avatar, settings.Timeline.Config,
                settings.Timeline,
                gameData.Settings.GameEditor.Timeline.SnapThresholdPx,
                gameData.Settings.GameEditor.Selection.LongPressMoveThreshold, root)
        {
            _gameData = gameData;
            _playData = playData;
            _selection = selection;
            _editorSettings = settings;
            _levelEditor = levelEditor;
            _operationPool = operationPool;
            _playerService = playerService;
            _multiSelectMode = multiSelectMode;
            _selectionSummary = selectionSummary;
            _selectionReveal = selectionReveal;
            _expansions = expansions;
            _expansionMask = expansionMask;
            _commands = commands;

            // Level frames ARE this timeline's frames, so the grid needs no conversion either - see
            // LocalTimelineView for the one where it does.
            _beats = new TimelineBeatBinding(gameData, toolMode);
            _barIndex = new TimelineBarIndex(_beats);
            _timeFormat = new TimelineTimeFormatBinding(gameData);

            _frameLinesDrawer = new FrameLinesDrawer(settings.Timeline.FrameLines, _timeFormat, _barIndex);
            // Lane 1's top edge is where the avatar sits - see LaneLinesDrawer's own header. Two
            // instances of one drawer: the content's own boundary line, accented, and the same edge
            // restated in the lane strip beside it.
            _laneLinesDrawer = new LaneLinesDrawer(settings.Timeline.LaneLines, accentLane: AvatarLane);
            _laneAccentDrawer = new LaneLinesDrawer(settings.Timeline.LaneLines, accentLane: AvatarLane,
                accentOnly: true);
            _itemsDrawer = new TimelineItemsDrawer(settings.Timeline.Items, this, null,
                gameData.Settings.GameEditor.Timeline.EdgeHandlePx,
                settings.Timeline.EdgeScrollDelaySeconds);
            _frameTextDrawer = new FrameTextDrawer(settings.Timeline.FrameText, _timeFormat, _barIndex);
            _laneTextDrawer = new LaneTextDrawer(settings.Timeline.LaneText, this);
            _timeArrowDrawer = new TimeArrowDrawer(settings.Timeline.TimeArrow, FrameRules.MinFrame);
            Disposables.Add(scrubTracker.Bind(this, _timeArrowDrawer));
            _markersDrawer = new MarkersDrawer(settings.Timeline.Markers, this);

            _beatGridDrawer = new BeatGridDrawer(settings.Timeline.BeatGrid, _beats);

            // WithGrid, not the settings' own two numbers: the box has to be drawn on the same grid
            // as the clips it catches, and this timeline's grid is Timeline.Items'.
            _marqueeDrawer = new TimelineMarqueeDrawer(settings.Timeline.Marquee
                .WithGrid(settings.Timeline.Items.pixelsPerFrame, settings.Timeline.Items.laneHeight));
        }

        protected override ITimelineTimeFormatSource TimeFormat => _timeFormat;

        protected override ExpansionService Expansions => _expansions;

        // The LEVEL's own instance, not the active scope's: this timeline always draws Level.Game while
        // ExpansionService.Timeline follows ActivePrefabId, so a rebuild with a template open folded the
        // level by exceptions that are ids of another scope.
        protected override HierarchyExpansion Expansion => _expansions.LevelTimeline;

        /// <summary> What answers a row's KIND, which is what its fold state resolves against.
        /// Null between levels, exactly as every other read of Level here is. </summary>
        private IObjectScope Scope => _gameData.Level?.Game;

        protected override ExpansionMaskView MaskWindow => _expansionMask;

        protected override EditorSelectionSettings SelectionSettings
            => _gameData.Settings.GameEditor.Selection;

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            // Registration order is z-order: main = FrameLines < LaneLines < Markers.line < Items <
            // TimeArrow.line; ruler = Markers.flag < FrameText < TimeArrow.handle (see MarkersDrawer for the
            // flag's band).
            RegisterDrawer(_frameLinesDrawer);
            RegisterDrawer(_laneLinesDrawer);
            RegisterDrawer(_laneAccentDrawer);
            // Below the markers: a marker is one thing an author placed, the grid is context behind
            // everything, and a full-height marker line has to stay readable across it.
            RegisterDrawer(_beatGridDrawer);
            RegisterDrawer(_markersDrawer);
            RegisterDrawer(_itemsDrawer);
            RegisterDrawer(_frameTextDrawer);
            RegisterDrawer(_laneTextDrawer);
            RegisterDrawer(_timeArrowDrawer);
            // Last of all, so the box draws over the clips AND over the playhead - it is the only
            // layer here that reports a gesture rather than the level's own content.
            RegisterMarquee(_marqueeDrawer);
            SetTimeArrow(_timeArrowDrawer);

            _bindings.AddTo(Disposables);
            _bindings.OnChanged.Subscribe(_ => MarkDirty()).AddTo(Disposables);

            SetupSelection();
            SetupToolGestures();
            SetupTimeArrowSync();

            // Only a fresh load resets the scroll, on both axes (MinLane tracks the lowest authored layer,
            // so vertical 0 is not Layer 0); an AnyApplied rebuild must not yank the view back on undo/redo.
            _playerService.LevelInitialized.Subscribe(_ =>
            {
                RebuildFromLevelState();
                Focus(0);
                FocusLaneTop(0);
            }).AddTo(Disposables);
            _levelEditor.AnyApplied.Subscribe(_ => RebuildOrDefer()).AddTo(Disposables);
            // A fold changes which objects get a row at all, so it is a full rebuild rather than
            // a MarkDirty - the same call every applied operation makes.
            _expansions.Changed.Subscribe(_ => RebuildFromLevelState()).AddTo(Disposables);

            RebuildFromLevelState(); // in case a level is already loaded by the time this view initializes
            Focus(0);
            FocusLaneTop(0);
        }

        // ==================== Real data (point 1 & 2) ====================

        protected override void RebuildData() => RebuildFromLevelState();

        /// <summary> Full rebuild of items and lanes from LevelState on load and every OperationBuffer
        /// change; the index is filled by a batch Build, so a diff would not pay. </summary>
        private void RebuildFromLevelState()
        {
            if (_gameData.Level == null || !_gameData.LevelState.Initialized) return;

            ClearTimeline();
            _items.Clear();
            _bindings.Clear();
            _objectIdToTimelineId.Clear();
            _prefabTaggedIds.Clear();
            _inactiveIds.Clear();

            var minLane = _editorSettings.Timeline.DefaultMinLayer;
            var maxLane = _editorSettings.Timeline.DefaultMaxLayer;

            // Prefab-sourced tagging (see GetItemTint), answered by PrefabTintRules so this view
            // and the Prefab timeline cannot drift apart on what the tint means.
            PrefabTintRules.CollectPrefabSourced(_gameData.Level.Game, _prefabTaggedIds);

            // Which rows a fold takes away, and which rows can fold. Two passes over the scope
            // rather than a test inside the loop below, for CollectPrefabSourced's own reason:
            // a parent can be reached before or after its children in dictionary order.
            TimelineCollapseRules.CollectHidden(_gameData.Level.Game, Expansion, _hiddenIds);
            TimelineCollapseRules.CollectParents(_gameData.Level.Game, _parentIds);

            // Clips are drawn over the RESOLVED span (what the object plays as); the authored one stays in
            // the inspector's FrameSpanView. An object clipped away entirely gets no clip.
            _spanResolveCache.Clear();
            foreach (var pair in _gameData.Level.Game.Objects)
            {
                var obj = pair.Value;
                if (!obj.ObjectId.IsValid()) continue;
                // user objects only - camera/local-player/inframes aren't written via AddDefault anyway

                // Folded away by an ancestor: no clip, exactly as for an object a parent has
                // clipped out of existence below. Both are rows this timeline does not have, so
                // neither contributes a lane, a snap candidate or an arrow-navigation target.
                if (_hiddenIds.Contains(obj.ObjectId)) continue;

                if (!FrameSpanFitMath.TryResolve(_gameData.Level.Game, obj.ObjectId, _spanResolveCache,
                        out var played)) continue;

                var duration = played.FrameDuration;
                var globalLayer = LayerMath.GetGlobalLayer(obj, _gameData.Level.Game);

                // INHERITED, like the layer beside it: an object whose own Active is ticked is
                // still absent from the level when an ancestor's is not, and a row saying otherwise
                // would be the timeline disagreeing with the canvas.
                if (!ActiveMath.IsActiveInHierarchy(obj, _gameData.Level.Game))
                    _inactiveIds.Add(obj.ObjectId);

                minLane = math.min(minLane, globalLayer);
                maxLane = math.max(maxLane, globalLayer);

                var objectIdValue = obj.ObjectId.value;
                var item = new TimelineItem(objectIdValue, played.StartFrame, duration, globalLayer);
                _items[objectIdValue] = item;

                // objectId doubles as timelineId for real data - see field comments above
                BindItem(objectIdValue, obj.ObjectId);
            }

            RebuildTimeline(_items.Values);

            // Clamp to the level's actual Layer bounds (ValueRules.MinLayer/MaxLayer), expand
            // maxLane by one since SetLaneRange's upper bound is exclusive (last real lane is
            // maxLane - 1, see BaseTimelineView.SetLaneRange doc).
            minLane = math.max(minLane, ValueRules.MinLayer);
            maxLane = math.min(maxLane, ValueRules.MaxLayer) + 1;

            // StartPadFrames=1 keeps the time-arrow handle unclipped on the first frame. The cursor's upper
            // bound is FrameDuration - 1: FrameDuration is the end boundary, not a frame anyone can sit on.
            SetSizeHorizontal(_gameData.Level.Settings.FrameDuration, startPadFrames: 1, endPadFrames: 1);
            SetLaneRange(minLane, maxLane);
            _timeArrowDrawer.MaxFrame = FrameRules.LastFrameOf(_gameData.Level.Settings.FrameDuration);

            TimelineMarkerMath.CollectGlobal(_gameData.Level.Game.Events.Markers, _markers);
            _beats.RebuildGlobal();

            unchecked
            {
                _dataVersion++;
            }
        }

        // ==================== Selection ====================

        // A plain click selects exactly this object, shift+click toggles; a selection change from ANY source
        // drives the :focus highlight on its clip.
        private void SetupSelection()
        {
            _itemsDrawer.ItemClicked.Subscribe(OnTimelineItemClicked).AddTo(Disposables);
            _itemsDrawer.ItemDoubleClicked.Subscribe(OnTimelineItemDoubleClicked).AddTo(Disposables);
            _itemsDrawer.EmptyAreaClicked.Subscribe(_ => _selection.DeselectAll()).AddTo(Disposables);
            _itemsDrawer.ItemsDragged.Subscribe(OnItemsDragged).AddTo(Disposables);
            _selection.OnAdd.Subscribe(OnSelectionAdd).AddTo(Disposables);
            _selection.OnReaffirm.Subscribe(OnSelectionAdd).AddTo(Disposables);
            _selection.OnRemove.Subscribe(OnSelectionRemove).AddTo(Disposables);
            _selection.OnSceneSelected.Subscribe(OnSceneObjectSelected).AddTo(Disposables);
            _selectionReveal.Revealed.Subscribe(OnSelectionRevealed).AddTo(Disposables);
        }

        // ==================== Edges / Scissors / snapping ====================

        protected override TimelineToolModeMask SupportedModes => TimelineToolModeMask.All;

        protected override TimelineToolScope ToolScope => TimelineToolScope.Level;

        protected override void OnToolChanged(TimelineToolMode tool) => _itemsDrawer.ToolMode = tool;

        // A BOX ONLY EVER ADDS. Nothing is deselected here and DeselectAll is deliberately not
        // called first: the author draws one box, then another, and the second must not throw away
        // the first. Clearing is a click on empty space, Escape, or leaving the tool.
        protected override void OnMarqueeSelected(IReadOnlyList<int> ids)
        {
            if (!SelectionApplies) return;
            for (var i = 0; i < ids.Count; i++)
            {
                if (!_bindings.TryGet(ids[i], out var objectId)) continue;
                if (_selection.IsSelected(objectId)) continue;
                _selection.Select(objectId);
            }

            // The same Enter() a ctrl-click makes, and for the same reason: without the sticky mode
            // the next plain click would replace everything the box just collected.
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
            _itemsDrawer.CollectCarriedItems = CollectCarriedItems;
            _itemsDrawer.SnapFrame = SnapFrame;
            _itemsDrawer.SnapSpanStart = SnapSpanStart;

            _itemsDrawer.ItemEdgeDragged.Subscribe(OnItemEdgeDragged).AddTo(Disposables);
            _itemsDrawer.ItemsSlipped.Subscribe(OnItemsSlipped).AddTo(Disposables);
            _itemsDrawer.ItemCut.Subscribe(OnItemCut).AddTo(Disposables);
        }

        // The dragged clip and the clips it carries contribute nothing: an edge cannot snap to itself (the
        // drawer asks before GestureStarted, so _carriedObjects is already this gesture's answer).
        protected override void CollectSnapFrames(List<int> buffer)
        {
            base.CollectSnapFrames(buffer);
            if (_gameData.Level == null) return;

            foreach (var pair in _items)
            {
                if (SelectionApplies && _selection.SelectedCount > 0
                                     && _bindings.TryGet(pair.Key, out var objectId)
                                                 && (_selection.IsSelected(objectId)
                                                     || _carriedObjects.Contains(objectId))) continue;

                TimelineSnapMath.AddCandidate(buffer, (int)math.round(pair.Value.StartX));
                TimelineSnapMath.AddCandidate(buffer, (int)math.round(pair.Value.EndX));
            }

            var markers = _gameData.Level.Game.Events.Markers;
            for (var i = 0; i < markers.Count; i++)
                TimelineSnapMath.AddCandidate(buffer, markers[i].Frame);

            _beats.CollectSnapFrames(buffer);

            TimelineSnapMath.AddCandidate(buffer, _gameData.Level.Settings.FrameDuration);
        }

        // Resizes the authored span via OpLevelObjectSpan (a drag and a typed number are one edit). A start
        // trim retimes the content (Docs/Editor/TIMELINES.md), EXCEPT a placement: its content is the shared
        // template's, so the in-point moves by the same delta (PlacementTrimMath).
        private void OnItemEdgeDragged((int id, TimelineItemEdge edge, int deltaFrame) drag)
        {
            if (_gameData.Level == null) return;
            if (!_bindings.TryGet(drag.id, out var objectId)) return;
            if (!_gameData.Level.Game.Objects.TryGetValue(objectId, out var obj)) return;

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

        // A placement slips by its in-point rather than by its keyframes - see
        // OpLevelObjectPlacementOffset. A materialized CHILD slips by neither and is dropped here
        // rather than inside the operation, so the gesture costs no empty undo step.
        private void OnItemsSlipped((int[] ids, int deltaFrame) slip)
        {
            if (_gameData.Level == null) return;

            var scope = _gameData.Level.Game;

            using var group = _levelEditor.BeginGroup(_operationPool, _gameData, "op_level_object_slip");
            for (var i = 0; i < slip.ids.Length; i++)
            {
                if (!_bindings.TryGet(slip.ids[i], out var objectId)) continue;
                if (!scope.Objects.TryGetValue(objectId, out var obj)) continue;
                if (PrefabMaterializer.TryFindOwningPlacement(scope, objectId, out _)) continue;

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

        private void OnItemCut((int id, int frame) cut)
        {
            if (_gameData.Level == null) return;
            if (!_bindings.TryGet(cut.id, out var objectId)) return;

            // Declined here rather than only inside the operation, for the reason OpLevelObjectSplit
            // .CanCut states: a refusal that has already been executed is an empty undo step.
            if (!OpLevelObjectSplit.CanCut(_gameData.Level.Game, objectId))
            {
                BHLogger.LogError(OpLevelObjectSplit.PrefabRefusal);
                return;
            }

            var operation = _operationPool.Get<OpLevelObjectSplit>();
            operation.Init(objectId, cut.frame);
            _levelEditor.Execute(operation, _gameData);
        }

        protected override void CancelItemGestures() => _itemsDrawer.CancelGesture();

        protected override bool IsOverItem(float2 contentPosition)
            => _itemsDrawer.TryGetItemAt(contentPosition, out _);

        // A LEVEL SURFACE: while a template is open it neither reads nor writes the selection, whose ids
        // then mean template ids (Docs/Editor/TIMELINES.md, "A LEVEL SURFACE MUST GUARD ITSELF").
        private bool SelectionApplies => _gameData.ActivePrefabId == null;

        private void OnTimelineItemClicked(int id)
        {
            if (!SelectionApplies) return;
            if (!_bindings.TryGet(id, out var objectId)) return;

            // Ctrl-clicking is also how the sticky mode is ENTERED, not just how one click is
            // made additive - after this, plain clicks keep adding until the mode is left.
            if (_multiSelectMode.ModifierHeld) _multiSelectMode.Enter();

            if (EditorInputRoles.ResolveSelectionClick(_multiSelectMode.AdditiveClick) == SelectionClickAction.Toggle)
            {
                _selection.ToggleSelect(objectId);
            }
            else if (_selection.IsSelected(objectId))
            {
                // Clicking the already-selected clip again drops it, exactly as the keyframe
                // timelines have always done. Re-selecting it instead left the author with no way to
                // clear a selection by clicking the thing they were looking at.
                _selection.Deselect(objectId);
            }
            else
            {
                _selection.DeselectAll();
                _selection.Select(objectId);
            }
        }

        // Timeline-native fold, and not an edit: no undo step, no busy slot. A leaf is left alone, as it
        // carries no arrow.
        private void OnTimelineItemDoubleClicked(int id)
        {
            if (_gameData.Level == null) return;
            if (!_bindings.TryGet(id, out var objectId)) return;
            if (!_parentIds.Contains(objectId)) return;

            var scope = _gameData.Level.Game;
            var expansion = Expansion;
            var expanded = TimelineCollapseRules.IsExpandedRow(scope, expansion, objectId);

            if (scope.TryGetObject(objectId, out var obj)) expansion.Set(objectId, obj.GetModelType(), !expanded);
            else expansion.Set(objectId, !expanded);

            _expansions.Notify();
        }

        // Always a LEVEL-scope id: SelectionService is a no-op while Prefab Mode is active.
        private void OnSelectionAdd(ObjectId objectId)
        {
            if (!SelectionApplies) return;
            if (_objectIdToTimelineId.TryGetValue(objectId, out var id))
                _itemsDrawer.SetItemSelected(id, true);
        }

        // The scroll half of a selection, however made: minimal, not centring, over the CLIP rather than the
        // authored span, so what is scrolled to is what is drawn.
        private void OnSelectionRevealed(ObjectId objectId)
        {
            // A reveal unfolds an earlier fold (a span clipped away by a parent cannot be shown at all). The
            // rebuild is synchronous, so the clip exists below.
            if (_hiddenIds.Contains(objectId)
                && TimelineCollapseRules.ExpandAncestors(_gameData.Level?.Game, objectId,
                    Expansion))
            {
                RebuildFromLevelState();
                _expansions.Notify();
            }

            if (!_objectIdToTimelineId.TryGetValue(objectId, out var id)) return;
            if (!_items.TryGetValue(id, out var item)) return;

            RequestScrollIntoView(item);
        }

        // Centres the Layer row only for a selection made in the scene (see OnSceneSelected for why not for
        // the other sources).
        private void OnSceneObjectSelected(ObjectId objectId)
        {
            if (_gameData.Level != null && _gameData.Level.Game.Objects.TryGetValue(objectId, out var obj))
                FocusLane(LayerMath.GetGlobalLayer(obj, _gameData.Level.Game));
        }

        private void OnSelectionRemove(ObjectId objectId)
        {
            if (!SelectionApplies) return;
            if (_objectIdToTimelineId.TryGetValue(objectId, out var id))
                _itemsDrawer.SetItemSelected(id, false);
        }

        // ==================== Arrow navigation (see BaseTimelineView) ====================

        protected override void CollectNavigationItems(List<TimelineItem> buffer)
        {
            foreach (var pair in _items)
                buffer.Add(pair.Value);
        }

        // An object selected somewhere this timeline doesn't draw it (clipped away entirely by its
        // parent, so it has no clip at all) contributes no origin - the same absence a click on it
        // could never produce.
        protected override void CollectNavigationOrigins(List<TimelineItem> buffer)
        {
            if (!SelectionApplies) return;
            foreach (var objectId in _selection.SelectedIds)
            {
                if (_objectIdToTimelineId.TryGetValue(objectId, out var id) && _items.TryGetValue(id, out var item))
                    buffer.Add(item);
            }
        }

        // Replaces rather than toggles: unlike a click, an arrow press can never mean "and this one
        // too", and landing on a clip that happens to be selected already must not deselect it.
        protected override void NavigateToItem(int id)
        {
            if (!SelectionApplies) return;
            if (!_bindings.TryGet(id, out var objectId)) return;

            _selection.DeselectAll();
            _selection.Select(objectId);
        }

        // One OpLevelObjectMove per dragged ROOT (each carries its descendants, so a dragged child is
        // skipped). The delta is clamped per root: no upper frame bound, layer within [MinLayer, MaxLayer].
        private void OnItemsDragged((int[] ids, int deltaFrame, int deltaLane) drag)
        {
            if (_gameData.Level == null) return;

            // One undo step; an object left with nothing to do is discarded rather than a no-op child.
            using var group = _levelEditor.BeginGroup(_operationPool, _gameData, "op_level_object_move");

            var scope = _gameData.Level.Game;
            var draggedIds = ResolveDraggedObjects(drag.ids);

            foreach (var objectId in draggedIds)
            {
                if (!scope.Objects.TryGetValue(objectId, out var obj)) continue;

                // An object some other dragged clip already carries gets no operation of its own -
                // see OpLevelObjectMove.IsCarried. Two of them would shift it twice.
                if (OpLevelObjectMove.IsCarried(scope, objectId, draggedIds)) continue;

                var deltaFrame = drag.deltaFrame;
                var deltaLane = drag.deltaLane;

                // Only the lower bound (can't start before frame 0) is enforced - dragging past
                // the level's own FrameDuration on the other end is intentionally allowed. The
                // clamp spans the whole carried subtree, so the offsets inside it survive the drag.
                deltaFrame = OpLevelObjectMove.ClampDelta(scope, objectId, deltaFrame,
                    FrameRules.MinFrame, int.MaxValue);

                var newLayer = obj.Layer + deltaLane;
                if (newLayer < ValueRules.MinLayer) deltaLane -= newLayer - ValueRules.MinLayer;
                newLayer = obj.Layer + deltaLane;
                if (newLayer > ValueRules.MaxLayer) deltaLane -= newLayer - ValueRules.MaxLayer;

                if (deltaFrame == 0 && deltaLane == 0) continue;

                var operation = group.Add<OpLevelObjectMove>();
                operation.Init(objectId, deltaFrame, deltaLane);
            }

            group.Commit();
        }

        private List<ObjectId> ResolveDraggedObjects(int[] ids)
        {
            _draggedObjects.Clear();
            foreach (var id in ids)
                if (_bindings.TryGet(id, out var objectId))
                    _draggedObjects.Add(objectId);
            return _draggedObjects;
        }

        // Clips the CURRENT gesture drags without them being selected (what the roots carry): previewed with
        // the selection, and dropped by CollectSnapFrames, since a moving clip cannot be its own magnet.
        private List<int> CollectCarriedItems()
        {
            _carriedItems.Clear();
            _carriedObjects.Clear();
            if (!SelectionApplies || _gameData.Level == null) return _carriedItems;

            var scope = _gameData.Level.Game;
            foreach (var objectId in _selection.SelectedIds)
            {
                OpLevelObjectMove.CollectCarried(scope, objectId, _carriedBuffer);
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

        // ==================== Context menu (right-click -> create object here) ====================

        // Same four types and "single selection becomes the parent" rule as the toolbar's add buttons,
        // seeded from the right-click's (frame, layer) instead of the playhead.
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

            // The same one selection control the toolbar and the viewport's menu carry, shown only
            // when it would do something - see EditorView.OpenViewportContextMenu.
            if (_selectionSummary.HasSelection)
            {
                items.Add(ContextMenuItem.Separator());
                items.Add(EditorContextMenuItems.OfCommand(_commands,
                    EditorCommandIds.SelectionSummary, "ctx-icon--info"));
            }
        }

        // The "+" has no press behind it: it creates at the playhead under the single selection, through the
        // REGISTERED COMMANDS (EditorView.OnAddObject's reason). Audio is the Audio tab's own "+".
        protected override void OnAddClicked()
        {
            if (_gameData.Level == null) return;

            _addMenuItems.Clear();
            EditorContextMenuItems.AppendAddObjectRows(_addMenuItems, _commands);
            OpenAddMenu(_addMenuItems);
        }

        // All five hand over _hiddenIds: folded rows are not drawn, and a free-layer search that counted
        // them would drop the new object below a folded prefab in blank space.
        private void OnAddRectFromContext()
        {
            if (!TryGetContextFrameLocalLayer(out var frame, out var layer, out var parentId)) return;
            var operation = _operationPool.Get<OpLevelCreateRectObject>();
            operation.Init(frame, layer, parentId, _hiddenIds);
            _levelEditor.Execute(operation, _gameData);
        }

        // Created empty (PrefabId.Null) - pick which Prefab it references afterward via the
        // Inspector's PrefabSelectorView (see InspectorPrefabView/OpLevelObjectPrefabId).
        private void OnAddPrefabFromContext()
        {
            if (!TryGetContextFrameLocalLayer(out var frame, out var layer, out var parentId)) return;
            var operation = _operationPool.Get<OpLevelCreatePrefabObject>();
            operation.Init(frame, layer, parentId, _hiddenIds);
            _levelEditor.Execute(operation, _gameData);
        }

        private void OnAddShapeFromContext()
        {
            if (!TryGetContextFrameLocalLayer(out var frame, out var layer, out var parentId)) return;
            var operation = _operationPool.Get<OpLevelCreateShapeObject>();
            operation.Init(frame, layer, parentId, _hiddenIds);
            _levelEditor.Execute(operation, _gameData);
        }

        private void OnAddEffectFromContext()
        {
            if (!TryGetContextFrameLocalLayer(out var frame, out var layer, out var parentId)) return;
            var operation = _operationPool.Get<OpLevelCreateEffectObject>();
            operation.Init(frame, layer, parentId, _hiddenIds);
            _levelEditor.Execute(operation, _gameData);
        }

        private void OnAddTextFromContext()
        {
            if (!TryGetContextFrameLocalLayer(out var frame, out var layer, out var parentId)) return;
            var operation = _operationPool.Get<OpLevelCreateTextObject>();
            operation.Init(frame, layer, parentId, _hiddenIds);
            _levelEditor.Execute(operation, _gameData);
        }

        // Resolves the saved context position into a clamped frame and a LOCAL layer: the clicked lane is a
        // global one, clamped, then reduced by the parent's effective layer (LayerMath) so the new object
        // lands where the author clicked.
        private bool TryGetContextFrameLocalLayer(out int frame, out int layer, out ObjectId parentId)
        {
            frame = 0;
            layer = ValueRules.DefaultLayer;
            parentId = ObjectId.Null;
            if (_gameData.Level == null) return false;
            if (!_itemsDrawer.TryContentToFrameLane(ContextMenuClickPosition, out var frameFloat, out var lane))
                return false;

            frame = Mathf.Clamp(TimelineItemGeometry.ToFrameCell(frameFloat), FrameRules.MinFrame,
                FrameRules.LastFrameOf(_gameData.Level.Settings.FrameDuration));
            var globalLayer = math.clamp(lane, ValueRules.MinLayer, ValueRules.MaxLayer);

            parentId = GetSelectedParentId();
            layer = globalLayer - LayerMath.GetGlobalLayer(parentId, _gameData.Level.Game);
            return true;
        }

        // Only unambiguous with exactly one object selected - mirrors EditorView.GetSelectedParentId.
        private ObjectId GetSelectedParentId()
        {
            if (!SelectionApplies) return ObjectId.Null;
            if (_selection.SelectedCount != 1) return ObjectId.Null;

            using var ids = _selection.SelectedIds.ToNativeArray(Allocator.Temp);
            return ids[0];
        }

        // ==================== Time cursor <-> PlayData ====================

        private const int
            TimeSyncIntervalMs = 33; // ~30Hz - PlayData.timeLevel changes every simulation Tick, outside any UI event

        private void SetupTimeArrowSync()
        {
            _timeArrowDrawer.CurrentFrameChanged.Subscribe(OnArrowFrameChanged).AddTo(Disposables);

            var scheduled = Root.schedule.Execute(SyncArrowFromPlayData).Every(TimeSyncIntervalMs);
            Disposable.Create(() => scheduled.Pause()).AddTo(Disposables);

            SyncArrowFromPlayData(); // reflect the current time immediately, don't wait for the first poll tick
        }

        private void OnArrowFrameChanged(int frame)
        {
            if (_gameData.Level == null) return; // no level loaded yet - nothing to write into

            var framerate = _gameData.Level.Settings.Fps;
            _playData.timeLevel = FrameUtils.ToTime(frame, framerate);
        }

        private void SyncArrowFromPlayData()
        {
            if (_gameData.Level == null) return;

            var frame = _playData.frameLevel;
            if (frame == _timeArrowDrawer.CurrentFrame)
                return; // already correct - SetFrame() below would also no-op, but skip the call entirely for clarity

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
            return _bindings.TryGet(id, out var objectId)
                ? GetObjectText(objectId)
                : id.ToString();
        }

        private string GetObjectText(ObjectId objectId)
        {
            // An id and nothing else: this row belongs to an object the level no longer holds, so
            // there is no name to show and the number is the only thing that identifies it. Left
            // untranslated for the reason every other bare id is - it is not a sentence.
            if (!_gameData.Level.Game.Objects.TryGetValue(objectId, out var obj))
                return $"Object {objectId.value}";

            return $"{TimelineFoldGlyph.For(_parentIds, Scope, Expansion, objectId)}"
                   + $"{obj.Name} ({obj.ObjectId.value})";
        }

        // A fold WARMS the row's own colour (TimelineCollapseTint) so its kind stays readable. Inactive
        // (TimelineInactiveTint) is a fifth answer laid over all four, washing an untinted row from the copy
        // of its USS colour.
        Color? ITimelineItemsSource.GetItemTint(int id)
        {
            if (!_bindings.TryGet(id, out var objectId)) return null;

            var prefab = _prefabTaggedIds.Contains(objectId);
            var folded = _parentIds.Contains(objectId)
                         && !TimelineCollapseRules.IsExpandedRow(Scope, Expansion, objectId);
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

        // ==================== ITimelineLaneSource ====================

        int ITimelineLaneSource.Version => _dataVersion;

        // The label is the bare number: a "Layer" prefix spent the narrow gutter and truncated the number on
        // a phone.
        string ITimelineLaneSource.GetLaneText(int lane) => lane.ToString();

        bool ITimelineLaneSource.CenterLaneText => true;

        // ==================== Data mutations (contract sample, unrelated to real-data rebuild) ====================

        public void UpdateTestItem(in TimelineItem item)
        {
            RemoveTimelineItem(item.Id);
            AddTimelineItem(item);
            _items[item.Id] = item;
            unchecked
            {
                _dataVersion++;
            }
        }

        private void BindItem(int id, ObjectId objectId)
        {
            _bindings.Bind(id, objectId);
            _objectIdToTimelineId[objectId] = id;
        }
    }
}