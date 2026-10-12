using BH.SDK.Models.SettingGroups.GameEditor;
using System;
using System.Collections.Generic;
using System.Linq;
using BH.Core.Models.Instances;
using BH.Core.Models.Primitives;
using BH.GameEditor;
using BH.GameEditor.Operations;
using BH.GameEditor.Operations.Objects;
using BH.GameEditor.Services;
using BH.GamePlayer;
using BH.SDK.Models;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Enums.Settings;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.SDK.Utils;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Models.Search;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.Root;
using BH.Services.Root.Models;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.UI;
using BH.Services.Shared.Keybindings;
using BH.Services.Shared.Utils;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using BH.Shared.Profiling;
using BH.Shared.Utils;
using UnityEngine.UIElements;
using SimpleUITK;
using UniRx;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Pool;
using Entry = BH.Services.GameEditor.ViewsUnmanaged.FrameHierarchyEntry;
using ItemData = UnityEngine.UIElements.TreeViewItemData<BH.Services.GameEditor.ViewsUnmanaged.FrameHierarchyEntry>;
using BH.Services.Shared.ViewsUnmanaged;
using BH.Services.Shared.Elements;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    public class FrameHierarchyView : View
    {
        private readonly PlayerService _playerService;
        private readonly LevelPlayer _player;
        private readonly SelectionService _selection;
        private readonly GameData _gameData;

        // Read per gesture rather than captured: the long-press pair is an accessibility setting, so
        // an author who has just lengthened it has to get the longer press on the very next row.
        private EditorSelectionSettings Selection => _gameData.Settings.GameEditor.Selection;
        private readonly PlayData _playData;
        private readonly UserLogger _logger;
        private readonly OperationPool _operationPool;
        private readonly LevelEditor _editor;
        private readonly EditorSettings _editorSettings;
        private readonly MultiSelectModeService _multiSelectMode;

        private readonly KeybindingsService _keybindings;
        private readonly ContextMenuView _contextMenu;
        private readonly SelectionSummaryService _selectionSummary;
        private readonly PrefabFlattenService _prefabFlatten;
        private readonly PrefabPackService _prefabPack;
        private readonly PrefabModeService _prefabModeService;
        private readonly ExpansionService _expansions;
        private readonly ExpansionMaskView _expansionMask;
        private readonly SelectionRevealService _selectionReveal;
        private readonly EditorCommandRegistry _commands;
        private readonly ILocalizedText _text;

        // One per recycled row element, never per bind - the gesture only has to know WHICH row it
        // is on at the moment it fires, and GetRow already answers that.
        private readonly List<LongPressGesture> _rowLongPresses = new();
        private readonly List<SecondaryPressGesture> _rowSecondaryPresses = new();
        private readonly List<ContextMenuItem> _rowMenuItems = new(6);

        private readonly TreeView _treeView;
        private readonly ScrollView _scrollView;
        private readonly Button _expansionCycle;

        // The button's own HOLD opens a window, not a menu. LongPressGesture does not consume the press, so a
        // flag swallows the click behind it (as LevelBrowserView does).
        private LongPressGesture _cycleLongPress;
        private bool _cycleLongPressFired;
        private readonly List<ItemData> _treeSource;
        private readonly Dictionary<ObjectId, Bind> _childrenRegistry;
        private readonly Dictionary<ObjectId, NameCacheEntry> _nameCache;
        private readonly ObjectPool<List<ItemData>> _childrenPool;
        private readonly CompositeDisposable _disposables;

        /// <summary> Cached so the per-frame sort in <see cref="SortRows"/> allocates no delegate. </summary>
        private readonly Comparison<ItemData> _rowOrder;

        // Rebuilt per simulated frame, so gated by a composition signature and actual visibility. What it
        // cannot see (Active) invalidates via LevelEditor.AnyApplied: keep both in lockstep.
        // (real object names, per the TODO in UpdateFramePrePass, would have to join the signature).

        private ulong _lastSignature;
        private bool _signatureValid;
        private bool _rebuildMissed;
        private IVisualElementScheduledItem _hiddenRetry;

        /// <summary> How often a view that skipped a rebuild while hidden re-checks whether it became
        /// visible again. Only walks the parent chain - nothing else. </summary>
        private const long HiddenRetryIntervalMs = 200;

        /// <summary> The camera row's name. Every other row is named after level content, so this is
        /// the only string in this tree the table answers. </summary>
        private const string CameraNameKey = "editor_frame-hierarchy_camera";

        // Guards OnSelectedIndexesChanged against this view's own programmatic TreeView mutations: they raise
        // selectedIndicesChanged synchronously like a click and would loop back into SelectionService. Only a
        // real click may push a change back.
        private bool _suppressSelectionSync;

        // Unfolded state survives the rebuild, so it lives outside the TreeView (SetRootItems resets
        // expansion along with selection); restored in the same suppressed window as ResyncTreeSelection.

        // Owned by ExpansionService, resolved per access and never cached: the active scope decides which
        // instance answers, and a cached one would fold rows of a scope it was never about.

        /// <summary> Which rows the author has unfolded - see <see cref="HierarchyExpansion"/> for
        /// why it is a default plus its exceptions rather than a flag per row. </summary>
        private HierarchyExpansion Expansion => _expansions.Hierarchy;

        // Twin of _suppressSelectionSync: ExpandItem/CollapseItem/ExpandAll raise itemExpandedChanged like an
        // arrow click, so a restore would record itself.
        private bool _suppressExpansionSync;

        /// <summary> Object waiting to be scrolled to, Null when there is none - see TryReveal. </summary>
        private ObjectId _pendingReveal = ObjectId.Null;

        public FrameHierarchyView(PlayerService playerService, LevelPlayer player, SelectionService selection,
            GameData gameData, PlayData playData, UserLogger logger, OperationPool operationPool, LevelEditor editor,
            LevelPlayerSettings playerSettings, EditorSettings editorSettings,
            MultiSelectModeService multiSelectMode, ContextMenuView contextMenu,
            SelectionSummaryService selectionSummary, SelectionRevealService selectionReveal,
            PrefabFlattenService prefabFlatten, PrefabPackService prefabPack,
            PrefabModeService prefabModeService, ExpansionService expansions,
            ExpansionMaskView expansionMask,
            EditorCommandRegistry commands, KeybindingsService keybindings, ILocalizedText text,
            VisualElement root) : base(root)
        {
            _prefabModeService = prefabModeService;
            _expansions = expansions;
            _expansionMask = expansionMask;
            _text = text;
            _keybindings = keybindings;
            _contextMenu = contextMenu;
            _selectionSummary = selectionSummary;
            _prefabFlatten = prefabFlatten;
            _prefabPack = prefabPack;
            _selectionReveal = selectionReveal;
            _commands = commands;
            _playerService = playerService;
            _player = player;
            _selection = selection;
            _gameData = gameData;
            _playData = playData;
            _logger = logger;
            _operationPool = operationPool;
            _editor = editor;
            _editorSettings = editorSettings;
            _multiSelectMode = multiSelectMode;

            _rowOrder = CompareRows;
            _disposables = new CompositeDisposable(8);

            _treeView = Root.Q<TreeView>("frame-hierarchy-tree");
            _expansionCycle = Root.Q<Button>("hierarchy-expansion-cycle");

            // A TreeView builds its own ScrollView, so `scrollview1` cannot be authored in UXML; tagging it
            // reuses Style.uss instead of forking the scrollbar look.
            _scrollView = _treeView.Q<ScrollView>();
            _scrollView?.AddToClassList("scrollview1");
            // Only initial capacities - these collections grow on their own, unlike the per-frame
            // native buffers the same number sizes (see LevelPlayerSettings.Recommended).
            var instancesCapacity = playerSettings.Recommended.Instances;
            _treeSource = new List<ItemData>(instancesCapacity);
            _childrenRegistry = new Dictionary<ObjectId, Bind>(instancesCapacity);
            _nameCache = new Dictionary<ObjectId, NameCacheEntry>(instancesCapacity);
            _childrenPool = ObjectPoolFactory.CreateDefault(CreateList, GetList, null, null,
                instancesCapacity, instancesCapacity);

            _treeView.selectedIndicesChanged += OnSelectedIndexesChanged;
            _treeView.itemsChosen += OnItemsChosen;
            _treeView.bindItem = OnBindItem;
            _treeView.unbindItem = OnUnbindItem;
            _treeView.itemExpandedChanged += OnItemExpandedChanged;
            _treeView.SetRootItems(_treeSource);

            _expansionCycle.clicked += OnExpansionCycleClicked;
            // Captured once rather than read per gesture, unlike the per-row holds below: this
            // button outlives every press, so a lengthened delay reaches it when the editor
            // next opens.
            _cycleLongPress = new LongPressGesture(_expansionCycle, Selection.LongPressDelay,
                Selection.LongPressMoveThreshold, _ => OnExpansionCycleHeld());
            return;

            List<ItemData> CreateList() => new();
            void GetList(List<ItemData> value) => value.Clear();
        }

        // One Row per recycled element, made on first bind and kept in userData: lookups and the change
        // handler are per-ELEMENT work, bind/unbind per REBIND. The handler reads its target off the Row, so
        // it registers once and never holds a stale ObjectId.
        private sealed class Row
        {
            public readonly Label Name;
            public readonly Toggle Active;
            public readonly Image Logo;

            /// <summary> The object this element currently shows, Null while unbound or while it
            /// shows a non-user row (the Active checkbox is hidden for those). </summary>
            public ObjectId Id;

            /// <summary> The TreeView's own expand arrow for this element - a sibling of the row
            /// rather than a part of it, so it is resolved on the first bind and kept. Null until
            /// then, and on a tree whose internals ever stop carrying that class. </summary>
            public Toggle Expand;

            /// <summary> The TreeView's own row element (`unity-tree-view__item`), which holds the
            /// arrow and this template. Resolved once and kept, like <see cref="Expand"/>; it is
            /// what carries the nesting indent. </summary>
            public VisualElement Item;

            public Row(Label name, Toggle active, Image logo)
            {
                Name = name;
                Active = active;
                Logo = logo;
                Id = ObjectId.Null;
            }
        }

        // The CHECKBOX's userData is the source of truth: the handler is registered on that element, and a
        // second registration would toggle two objects per click.
        private Row GetRow(VisualElement element)
        {
            if (element.userData is Row cached) return cached;

            var active = element.Q<Toggle>("active");
            if (active.userData is Row registered)
            {
                element.userData = registered;
                return registered;
            }

            var row = new Row(element.Q<Label>("name"), active, element.Q<Image>("logo"));
            element.userData = row;
            active.userData = row;
            active.RegisterCallback<ChangeEvent<bool>>(OnActiveChanged);

            // Focusable so a click puts keyboard focus in the tab (a TreeView does not take it from a click);
            // otherwise the Root KeyDownEvent handler is off the event path and the arrows do nothing.
            element.focusable = true;

            // Context menu: a hold on touch, the secondary button on a mouse (EditorInputRoles). Trickle-down
            // so the drag candidate is recorded before the tree's own selection handling; the press itself is
            // left alone.
            element.RegisterCallback<PointerDownEvent>(OnRowPointerDown, TrickleDown.TrickleDown);

            _rowLongPresses.Add(new LongPressGesture(element, Selection.LongPressDelay,
                Selection.LongPressMoveThreshold, position => OpenRowMenu(row, position)));
            _rowSecondaryPresses.Add(new SecondaryPressGesture(element,
                Selection.LongPressMoveThreshold, e => OnRowSecondaryPress(row, e)));
            return row;
        }

        private void OnRowSecondaryPress(Row row, PointerUpEvent e)
        {
            if (EditorInputRoles.ResolveSecondaryPress(EditorSurface.Hierarchy, e.pointerType,
                    e.button, avatarActive: false) != PressRole.ContextMenu) return;

            OpenRowMenu(row, e.position);
        }

        // The hierarchy has no second coordinate space of its own - a row IS the object - so the
        // anchor's surface position is simply the press, unused by every item here.
        private void OpenRowMenu(Row row, Vector2 panelPosition)
        {
            var objectId = row.Id;
            if (!objectId.IsValid()) return;
            if (!_gameData.ActiveObjectScope.Objects.TryGetValue(objectId, out var obj)) return;

            _rowMenuItems.Clear();

            // The one selection control every surface carries (SelectionSummaryService), present only when it
            // would do something. No "Select" item: the TreeView selected the row on pointer-down.
            if (_selectionSummary.HasSelection)
            {
                _rowMenuItems.Add(EditorContextMenuItems.OfCommand(_commands,
                    EditorCommandIds.SelectionSummary, "ctx-icon--info"));
                _rowMenuItems.Add(ContextMenuItem.Separator());
            }

            // The eye follows the STATE it will produce, not the one the row is in: pressing a row
            // that reads "Deactivate" hides the object, and the crossed-out eye is what hiding looks
            // like everywhere else in this editor.
            _rowMenuItems.Add(ContextMenuItem.Of(
                _text.Get(obj.Active
                    ? "editor_context-menu_deactivate"
                    : "editor_context-menu_activate"),
                () => SetRowActive(objectId, !obj.Active),
                iconClass: obj.Active ? "ctx-icon--hidden" : "ctx-icon--visible"));
            // Fold for the timeline only while the two are NOT synced (synced, the row's own arrow is that
            // control), and only on an object something hangs off.
            if (!_expansions.Synced &&
                TimelineCollapseRules.HasChildren(_gameData.ActiveObjectScope, objectId))
            {
                var expanded = TimelineCollapseRules.IsExpandedRow(_gameData.ActiveObjectScope,
                    _expansions.LevelTimeline, objectId);
                _rowMenuItems.Add(ContextMenuItem.Of(
                    _text.Get(expanded
                        ? "editor_context-menu_timeline-collapse"
                        : "editor_context-menu_timeline-expand"),
                    () => ToggleTimelineCollapse(objectId),
                    iconClass: expanded ? "ctx-icon--collapse" : "ctx-icon--expand"));
            }

            // Offered on the row rather than on the selection, unlike the command palette entry: the
            // author right-clicked one placement. PrefabFlattenService decides whether it is one at
            // all - a materialized copy of another placement is not the author's to unlink.
            if (_prefabFlatten.CanFlatten(objectId))
                _rowMenuItems.Add(ContextMenuItem.Of(_text.Get("editor_context-menu_flatten-prefab"),
                    () => _prefabFlatten.RequestFlatten(objectId),
                    iconClass: "ctx-icon--prefab"));
            // Its pair, and on the row for the same reason: the author right-clicked one object, so
            // that object and its subtree are what becomes the template - not whatever else happens
            // to be selected.
            if (_prefabPack.CanPack(objectId))
                _rowMenuItems.Add(ContextMenuItem.Of(_text.Get("editor_context-menu_pack-prefab"),
                    () => _prefabPack.Pack(objectId),
                    iconClass: "ctx-icon--prefab"));
            // Complement of the pack row: placements and materialized children cannot be packed
            // (PrefabPackService.CanPack) and already belong to a template, so they are offered the way in.
            else if (_prefabModeService.TryResolveOpenTarget(objectId, out var openTarget, out _)
                     && _prefabModeService.CanEnter(openTarget))
                _rowMenuItems.Add(ContextMenuItem.Of(_text.Get("editor_context-menu_open-prefab"),
                    () => _prefabModeService.OpenAndHighlight(objectId),
                    iconClass: "ctx-icon--prefab"));

            _rowMenuItems.Add(ContextMenuItem.Of(_text.Get("editor_context-menu_delete"),
                () => DeleteRow(objectId),
                shortcut: _keybindings.GetDisplay(ShortcutId.EditorDelete),
                iconClass: "ctx-icon--delete"));

            _contextMenu.Open(new ContextMenuAnchor(panelPosition, panelPosition), _rowMenuItems);
        }

        // The tree's own arrow is not touched: while the surfaces are unsynced these are two
        // different answers, and this row is about the one the TIMELINE reads.
        private void ToggleTimelineCollapse(ObjectId objectId)
        {
            var scope = _gameData.ActiveObjectScope;
            var expansion = _expansions.LevelTimeline;
            var expanded = TimelineCollapseRules.IsExpandedRow(scope, expansion, objectId);

            if (scope != null && scope.TryGetObject(objectId, out var obj))
                expansion.Set(objectId, obj.GetModelType(), !expanded);
            else expansion.Set(objectId, !expanded);

            _expansions.Notify();
        }

        private void SetRowActive(ObjectId objectId, bool active)
        {
            var operation = _operationPool.Get<OpLevelObjectActive>();
            operation.Init(objectId, active);
            _editor.Execute(operation, _gameData);
        }

        private void DeleteRow(ObjectId objectId)
        {
            _selection.Deselect(objectId);

            var operation = _operationPool.Get<OpLevelDeleteObject>();
            operation.Init(objectId);
            _editor.Execute(operation, _gameData);
        }

        // A checkbox rather than the old eye icon: this writes RectObject.Active, which gates
        // rendering AND collision, so a row switched off here can no longer kill the player while
        // looking gone.
        private void OnActiveChanged(ChangeEvent<bool> evt)
        {
            if (evt.currentTarget is not Toggle toggle) return;
            if (toggle.userData is not Row row) return;

            var objectId = row.Id;
            if (!objectId.IsValid()) return; // unbound row, or a non-user one whose checkbox is hidden anyway
            // A row can outlive its object - see OnBindItem. Nothing to toggle, and no operation to
            // run against an id the scope no longer knows.
            if (!_gameData.ActiveObjectScope.Objects.TryGetValue(objectId, out var target)) return;
            if (evt.newValue == target.Active) return;

            var operation = _operationPool.Get<OpLevelObjectActive>();
            operation.Init(objectId, evt.newValue);
            _editor.Execute(operation, _gameData);
        }

        /// <summary> One step of nesting, in panel points. Half the arrow's width - see
        /// <see cref="UpdateNesting"/> - so it has to stay equal to FrameHierarchyStyle.uss'
        /// `--size-hierarchy-indent`, which no stylesheet can hand to C#. </summary>
        private const float IndentWidth = 20f;

        // UI Toolkit reserves -1 as "no parent" and ObjectId.Camera is -1, so camera children measured at
        // depth zero. The camera's ROW id is moved to int.MinValue (the format owns ObjectId); both
        // directions live here so the two ids cannot be swapped.
        private const int CameraRowId = int.MinValue;

        private static int ToRowId(ObjectId objectId)
            => objectId == ObjectId.Camera ? CameraRowId : objectId.value;

        private static ObjectId ToObjectId(int rowId)
            => rowId == CameraRowId ? ObjectId.Camera : new ObjectId(rowId);

        // Arrow and indent are one answer: setting either without the other gave a tree with no visible
        // nesting. The indent is ours (the TreeView writes widths inline from --unity-tree-view-indent). A
        // leaf keeps its arrow's slot, hidden. Docs/Editor/EDITOR_VIEWS.md.
        private void UpdateNesting(Row row, VisualElement element, int index)
        {
            // The template is a grandchild of the row: unity-tree-view__item > __item-content > this.
            row.Item ??= element.parent?.parent;
            if (row.Item == null) return;

            if (_treeView.viewController is not BaseTreeViewController controller) return;

            row.Expand ??= row.Item.Q<Toggle>(className: BaseTreeView.itemToggleUssClassName);
            if (row.Expand != null)
                row.Expand.style.visibility = controller.HasChildrenByIndex(index)
                    ? Visibility.Visible
                    : Visibility.Hidden;

            // On the row rather than on the template, so the arrow moves with the name it belongs to
            // and the selection highlight - which is painted on the collection view's own item, one
            // level further out - still spans the whole panel.
            row.Item.style.paddingLeft = controller.GetIndentationDepthByIndex(index) * IndentWidth;
        }

        private void OnBindItem(VisualElement element, int index)
        {
            var row = GetRow(element);
            var item = _treeView.GetItemDataForIndex<Entry>(index);

            UpdateNesting(row, element, index);

            // Guarded rather than assigned blindly: an unchanged assignment is a no-op inside UI
            // Toolkit too, but text is the one property here whose change costs a re-shape, so the
            // comparison is worth making explicit at the call site.
            if (row.Name.text != item.Name) row.Name.text = item.Name;
            row.Logo.style.backgroundImage = new StyleBackground(
                Background.FromVectorImage(_editorSettings.Icons.ObjectTypeLogos[(int)item.Type]));

            var objectId = item.ObjectId;
            row.Id = objectId;

            if (!objectId.IsValid())
            {
                row.Active.style.display = DisplayStyle.None;
                return; // early quit for non-user objects
            }

            // A valid id is not a promise the model holds it: rows come from the frame state, the checkbox
            // from the live level, one simulation apart (a delete leaves the row until the next frame).
            // Indexing threw KeyNotFoundException.
            if (!_gameData.ActiveObjectScope.Objects.TryGetValue(objectId, out var target))
            {
                row.Active.style.display = DisplayStyle.None;
                return;
            }

            row.Active.style.display = DisplayStyle.Flex;
            // WithoutNotify: a bind is a mirror of the model, never an edit of it - notifying here
            // would run OpLevelObjectActive on every rebuild of every visible row.
            row.Active.SetValueWithoutNotify(target.Active);
        }

        // Deliberately does NOT clear the label: an unbind is always followed by a bind on the same
        // element, so blanking the text here only buys a second re-shape of a row nobody saw empty.
        private void OnUnbindItem(VisualElement element, int index)
        {
            if (element.userData is Row row)
                row.Id = ObjectId.Null;
        }

        // A level surface: rows come from LevelFrameState.FrameIds, but the selection is scope-relative. In
        // Prefab Mode it holds template ids, so this view neither reads nor writes it (a wrong row would
        // light, or a level id enter a template set).
        private bool SelectionApplies => _gameData.ActivePrefabId == null;

        private void OnSelectedIndexesChanged(IEnumerable<int> indexes) // one click, selection
        {
            if (_suppressSelectionSync) return;
            if (!SelectionApplies)
            {
                ResyncTreeSelection(); // drop the highlight the TreeView gave itself
                return;
            }

            var select = indexes.Select(idx => _treeView.GetItemDataForIndex<Entry>(idx).ObjectId);
            var newIds = new HashSet<ObjectId>(select);

            // Ctrl is the ONLY way into multi-select; the TreeView's shift range-select is suppressed
            // (SuppressRangeSelect), so no multi-row report this view did not make can arrive.
            if (_multiSelectMode.ModifierHeld) _multiSelectMode.Enter();

            // A plain click is reported as "exactly this row" (a replace); in the mode it is a toggle, then
            // mirrored back. Gated on IsMultiSelectNow so releasing Ctrl under MultiSelectRequiresHold gives
            // a replacing click.
            if (_multiSelectMode.IsMultiSelectNow && newIds.Count == 1)
            {
                foreach (var clicked in newIds)
                    _selection.ToggleSelect(clicked);
                ResyncTreeSelection();
                return;
            }

            using var selectedIds = _selection.SelectedIds.ToNativeArray(Allocator.Temp);
            foreach (var id in selectedIds)
            {
                if (!newIds.Contains(id))
                    _selection.Deselect(id);
            }

            foreach (var id in newIds)
            {
                if (!_selection.IsSelected(id))
                    _selection.Select(id);
            }
        }

        private void OnItemsChosen(IEnumerable<object> objects) // double click
        {
            var entries = objects.Cast<Entry>().Select(e => e.Name);
            Debug.Log($"DoubleClick={string.Join(" | ", entries)}");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _playerService.LevelSimulated.Subscribe(UpdateFrame).AddTo(_disposables);
            // What the signature cannot see (Active, later names) changes only via an operation; a level load
            // is the other, as a new level's frame can land on the same signature.
            _editor.AnyApplied.Subscribe(_ => ForceUpdateFrame()).AddTo(_disposables);
            // A different level is a different tree, so what was unfolded in the previous one means
            // nothing - and this is also the only sweep the exception set gets, which is what keeps
            // an id whose object was deleted from living forever.
            _playerService.LevelInitialized.Subscribe(_ => OnLevelInitialized()).AddTo(_disposables);
            // The camera row's name is the one string-table text, and a language change moves nothing else
            // (no operation, same signature), so the rebuild is forced here.
            _text.LanguageChanged.Subscribe(_ => ForceUpdateFrame()).AddTo(_disposables);
            // The inframe filter is a preference now (Editor Settings), and nothing simulates a frame
            // while a settings screen is open - without this the tree keeps the rows it was built
            // with until the playhead next moves.
            _gameData.OnSettingsChanged += OnSettingsChanged;
            // The OTHER surface folding the same state: while synced, a timeline fold or reveal shows in this
            // tree's arrows. RestoreExpansion runs in the rebuild; harmless when the write came from here.
            _expansions.Changed.Subscribe(_ => ForceUpdateFrame()).AddTo(_disposables);
            // The button as well as the rows: the mode moves when the TIMELINE cycles it and the
            // two are synced, and what the middle rung means moves when the author edits the mask
            // in the settings screen - which moves no mode at all.
            _expansions.Changed.Subscribe(_ => RefreshExpansionButton()).AddTo(_disposables);
            RefreshExpansionButton();

            _selection.OnAdd.Subscribe(OnAdd).AddTo(_disposables);
            _selection.OnReaffirm.Subscribe(OnAdd).AddTo(_disposables);
            _selection.OnRemove.Subscribe(OnRemove).AddTo(_disposables);
            _selectionReveal.Revealed.Subscribe(OnRevealed).AddTo(_disposables);

            Root.SubscribeCallback<FocusOutEvent>(OnFocusOut).AddTo(_disposables);
            // On the whole tab rather than on the tree, so the arrows work from wherever focus
            // landed inside it, and in the capture phase so nothing swallows them first - the same
            // wiring RawView's own tree carries, guarded by IsEditingText for the same reason.
            Root.SubscribeCallback<KeyDownEvent>(OnKeyDown, TrickleDown.TrickleDown).AddTo(_disposables);

            _treeView.RegisterCallback<PointerDownEvent>(SuppressRangeSelect, TrickleDown.TrickleDown);

            // On the TREE rather than on a row: the drag captures the pointer, so every further
            // event is delivered here anyway, and a row is a recycled element that can be rebound to
            // a different object mid-drag.
            _treeView.RegisterCallback<PointerMoveEvent>(OnTreePointerMove, TrickleDown.TrickleDown);
            _treeView.RegisterCallback<PointerUpEvent>(OnTreePointerUp, TrickleDown.TrickleDown);
            _treeView.RegisterCallback<PointerCaptureOutEvent>(OnTreePointerCaptureOut);
        }

        #region Drag and drop (reparenting)

        // A row dragged onto another reparents it (Utils/HierarchyDropRules decides; this is the pointer
        // state machine and highlight). Mouse and pen only, the press is not consumed, the drop is resolved
        // on every move: Docs/Editor/EDITOR_VIEWS.md.

        /// <summary> A row the drop would land on. </summary>
        private const string DropTargetClass = "hierarchy-row--drop";

        /// <summary> A row the drop is refused on - itself, its own subtree, its current parent. </summary>
        private const string DropRefusedClass = "hierarchy-row--drop-refused";

        /// <summary> A row being carried. </summary>
        private const string DraggingClass = "hierarchy-row--dragging";

        /// <summary> The tree while releasing here would unparent what is being dragged. </summary>
        private const string DropRootClass = "hierarchy-tree--drop-root";

        /// <summary> The row template's own class, which is what makes a row findable by query. </summary>
        private const string RowClass = "hierarchy-row";

        private int _dragPointerId = -1;
        private ObjectId _dragObjectId = ObjectId.Null;
        private Vector2 _dragOrigin;
        private bool _dragging;

        private VisualElement _dropElement;
        private ObjectId _dropTargetId = ObjectId.Null;
        private HierarchyDrop _dropAction = HierarchyDrop.Refused;

        /// <summary> Everything one drop moves - the whole selection when the dragged row is part of
        /// it, that row alone otherwise. Rebuilt per drag, never held between them. </summary>
        private readonly List<ObjectId> _dragPayload = new();

        private void OnRowPointerDown(PointerDownEvent e)
        {
            if (_dragging) return;
            if (e.pointerType == UnityEngine.UIElements.PointerType.touch)
                return; // the list owns a finger's vertical drag
            if (e.button != EditorInputRoles.LeftButton) return;

            var row = FindRow(e.target as VisualElement);
            if (row == null || !row.Id.IsValid()) return; // the camera and the player are not moved

            _dragPointerId = e.pointerId;
            _dragObjectId = row.Id;
            _dragOrigin = e.position;
        }

        private void OnTreePointerMove(PointerMoveEvent e)
        {
            if (_dragPointerId == -1 || e.pointerId != _dragPointerId) return;

            if (!_dragging)
            {
                var travel = (Vector2)e.position - _dragOrigin;
                if (travel.sqrMagnitude < DragThresholdSqr) return;

                BeginDrag();
            }

            UpdateDropTarget(e.position);
        }

        private void OnTreePointerUp(PointerUpEvent e)
        {
            if (e.pointerId != _dragPointerId) return;

            var dragging = _dragging;
            var action = _dropAction;
            var targetId = _dropTargetId;

            EndDrag();
            if (!dragging || action == HierarchyDrop.Refused) return;

            ApplyDrop(action == HierarchyDrop.Unparent ? ObjectId.Null : targetId);

            // The release belongs to the drag, so the click it would otherwise become - which this
            // tree reads as "select the row under the cursor" - never happens.
            e.StopPropagation();
        }

        private void OnTreePointerCaptureOut(PointerCaptureOutEvent e)
        {
            if (e.pointerId != _dragPointerId) return;
            EndDrag();
        }

        /// <summary> Travel that turns a press into a drag, squared. The same number a hold tolerates
        /// before it stops being a hold, so one movement can never be read as both. </summary>
        private float DragThresholdSqr
        {
            get
            {
                var threshold = Selection.LongPressMoveThreshold;
                return threshold * threshold;
            }
        }

        private void BeginDrag()
        {
            _dragging = true;
            BuildDragPayload();

            // Capturing is what makes the rest of the gesture reachable at all: without it the tree
            // scrolls under the drag and the pointer-up lands on whatever row ended up there.
            _treeView.CapturePointer(_dragPointerId);
            MarkDraggedRows(true);
        }

        private void EndDrag()
        {
            if (_dragPointerId != -1 && _treeView.HasPointerCapture(_dragPointerId))
                _treeView.ReleasePointer(_dragPointerId);

            MarkDraggedRows(false);
            ClearDropHighlight();

            _dragging = false;
            _dragPointerId = -1;
            _dragObjectId = ObjectId.Null;
            _dropTargetId = ObjectId.Null;
            _dropAction = HierarchyDrop.Refused;
            _dragPayload.Clear();
        }

        // A MULTI-SELECTION MOVES TOGETHER, and a child dragged alongside its own parent is dropped
        // from the payload rather than moved twice: it travels with that parent already, and
        // reparenting it as well would pull it out of the very subtree this gesture is moving.
        private void BuildDragPayload()
        {
            _dragPayload.Clear();

            if (!SelectionApplies || !_selection.IsSelected(_dragObjectId) || _selection.SelectedCount <= 1)
            {
                _dragPayload.Add(_dragObjectId);
                return;
            }

            var scope = _gameData.ActiveObjectScope;

            foreach (var id in _selection.SelectedIds)
            {
                if (!id.IsValid()) continue;

                var carried = false;
                foreach (var other in _selection.SelectedIds)
                {
                    if (!HierarchyDropRules.IsCarriedBy(scope, id, other)) continue;
                    carried = true;
                    break;
                }

                if (!carried) _dragPayload.Add(id);
            }

            if (_dragPayload.Count == 0) _dragPayload.Add(_dragObjectId);
        }

        // EVERY carried object has to accept the drop, not just the one under the cursor: a
        // selection one member of which would make a cycle is a selection this target cannot take,
        // and moving the rest while silently skipping that one is an edit nobody asked for.
        private void UpdateDropTarget(Vector2 panelPosition)
        {
            var picked = _treeView.panel?.Pick(panelPosition);
            var insideTree = picked != null && (picked == _treeView || _treeView.Contains(picked));
            var row = insideTree ? FindRow(picked) : null;

            var targetId = row?.Id ?? ObjectId.Null;
            var action = insideTree ? ResolveDropForPayload(targetId) : HierarchyDrop.Refused;

            ClearDropHighlight();

            _dropTargetId = targetId;
            _dropAction = action;

            if (row != null)
            {
                _dropElement = row.Item ?? picked;
                _dropElement?.AddToClassList(action == HierarchyDrop.Refused
                    ? DropRefusedClass
                    : DropTargetClass);
                return;
            }

            if (action == HierarchyDrop.Unparent) _treeView.AddToClassList(DropRootClass);
        }

        private HierarchyDrop ResolveDropForPayload(ObjectId targetId)
        {
            var scope = _gameData.ActiveObjectScope;
            var prefabMode = _gameData.ActivePrefabId != null;
            var resolved = HierarchyDrop.Refused;

            foreach (var id in _dragPayload)
            {
                var action = HierarchyDropRules.Resolve(scope, id, targetId, prefabMode);
                if (action == HierarchyDrop.Refused) return HierarchyDrop.Refused;
                resolved = action;
            }

            return resolved;
        }

        private void ClearDropHighlight()
        {
            _dropElement?.RemoveFromClassList(DropTargetClass);
            _dropElement?.RemoveFromClassList(DropRefusedClass);
            _dropElement = null;
            _treeView.RemoveFromClassList(DropRootClass);
        }

        private void MarkDraggedRows(bool dragging)
        {
            foreach (var element in _treeView.Query<VisualElement>(className: RowClass).Build())
            {
                var row = FindRow(element);
                if (dragging && row != null && _dragPayload.Contains(row.Id))
                    element.AddToClassList(DraggingClass);
                else
                    element.RemoveFromClassList(DraggingClass);
            }
        }

        // ONE UNDO STEP FOR THE WHOLE DROP, which is what makes dragging a multi-selection worth
        // offering at all: the alternative is an author pressing undo once per object they moved,
        // with the tree half-reparented in between.
        private void ApplyDrop(ObjectId newParentId)
        {
            if (_dragPayload.Count == 1)
            {
                var operation = _operationPool.Get<OpLevelObjectParent>();
                operation.Init(_dragPayload[0], newParentId);
                _editor.Execute(operation, _gameData);
                return;
            }

            using var builder = _editor.BeginGroup(_operationPool, _gameData, "op_level_object_parent");
            foreach (var id in _dragPayload)
                builder.Add<OpLevelObjectParent>().Init(id, newParentId);
            builder.Commit();
        }

        private static Row FindRow(VisualElement element)
        {
            for (var e = element; e != null; e = e.parent)
                if (e.userData is Row row)
                    return row;

            return null;
        }

        #endregion

        #region Keyboard navigation (arrow keys)

        // Arrows are handled here: EditorScope disables focus navigation for the editor panel
        // (UIFocusUtils.DisableFocusNavigation swallows NavigationMoveEvent, which a TreeView navigates by),
        // as in RawView. Left/right mean fold/unfold.
        private void OnKeyDown(KeyDownEvent evt)
        {
            // A focused text field owns its own caret keys - the same guard every keyboard shortcut
            // in this assembly carries.
            if (UIFocusUtils.IsEditingText(Root)) return;

            if (_keybindings.Matches(evt, ShortcutId.NavigateDown)) MoveSelection(1);
            else if (_keybindings.Matches(evt, ShortcutId.NavigateUp)) MoveSelection(-1);
            else if (_keybindings.Matches(evt, ShortcutId.NavigateRight)) Unfold();
            else if (_keybindings.Matches(evt, ShortcutId.NavigateLeft)) Fold();
            else return;

            evt.StopPropagation();
        }

        /// <summary> Rows currently on screen - the tree flattened by whatever is expanded, which is
        /// the space every arrow below moves through. </summary>
        private int VisibleCount => _treeView.itemsSource?.Count ?? 0;

        private void MoveSelection(int delta)
        {
            var count = VisibleCount;
            if (count == 0) return;

            var index = _treeView.selectedIndex;
            var next = index < 0 ? (delta > 0 ? 0 : count - 1) : index + delta;
            if (next < 0 || next >= count) return;
            SelectIndex(next);
        }

        // Unfold, then step INTO: pressing right on an already-open row walks down to its first
        // child rather than doing nothing.
        private void Unfold()
        {
            var index = _treeView.selectedIndex;
            if (index < 0)
            {
                SelectIndex(0);
                return;
            }

            var controller = _treeView.viewController;
            if (controller.HasChildrenByIndex(index) && !controller.IsExpandedByIndex(index))
            {
                controller.ExpandItemByIndex(index, false);
                return;
            }

            var next = index + 1;
            if (next < VisibleCount &&
                controller.GetIndentationDepthByIndex(next) > controller.GetIndentationDepthByIndex(index))
                SelectIndex(next);
        }

        // Fold, then step OUT: an already-folded row moves to its parent, found by INDENTATION, not id
        // (TreeView's "no parent" sentinel could be mistaken for ObjectId.Camera, -1).
        private void Fold()
        {
            var index = _treeView.selectedIndex;
            if (index < 0) return;

            var controller = _treeView.viewController;
            if (controller.HasChildrenByIndex(index) && controller.IsExpandedByIndex(index))
            {
                controller.CollapseItemByIndex(index, false);
                return;
            }

            var depth = controller.GetIndentationDepthByIndex(index);
            if (depth <= 0) return; // a root row has nowhere further out to go

            for (var i = index - 1; i >= 0; i--)
            {
                if (controller.GetIndentationDepthByIndex(i) >= depth) continue;
                SelectIndex(i);
                return;
            }
        }

        // Deliberately NOT suppressed: a keyboard move is a selection change like a click, and
        // OnSelectedIndexesChanged carries it to SelectionService.
        private void SelectIndex(int index)
        {
            _treeView.SetSelection(index);
            _treeView.ScrollToItem(index);

            // Focus follows the selection: rows are recycled, so the focused element can scroll away and be
            // rebound, taking the keyboard along. Null while the row is not built yet; focus stays.
            _treeView.GetRootElementForIndex(index)?.Focus();
        }

        #endregion

        // Shift-click is UI Toolkit's range select, which this editor lacks: Ctrl is the only selection
        // modifier (MultiSelectModeService) and Shift also dashes the avatar. Swallowed on the way DOWN;
        // undoing it afterwards fights the tree's anchor.
        private static void SuppressRangeSelect(PointerDownEvent e)
        {
            if (!e.shiftKey || e.ctrlKey) return;
            e.StopPropagation();
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            StopHiddenRetry();

            foreach (var gesture in _rowLongPresses)
                gesture.Dispose();
            _rowLongPresses.Clear();

            foreach (var gesture in _rowSecondaryPresses)
                gesture.Dispose();
            _rowSecondaryPresses.Clear();

            _treeView.UnregisterCallback<PointerDownEvent>(SuppressRangeSelect, TrickleDown.TrickleDown);
            _treeView.UnregisterCallback<PointerMoveEvent>(OnTreePointerMove, TrickleDown.TrickleDown);
            _treeView.UnregisterCallback<PointerUpEvent>(OnTreePointerUp, TrickleDown.TrickleDown);
            _treeView.UnregisterCallback<PointerCaptureOutEvent>(OnTreePointerCaptureOut);
            _treeView.itemExpandedChanged -= OnItemExpandedChanged;
            _expansionCycle.clicked -= OnExpansionCycleClicked;
            _cycleLongPress?.Dispose();
            _cycleLongPress = null;
            _gameData.OnSettingsChanged -= OnSettingsChanged;

            _disposables.Dispose();
        }

        protected override void HideImpl()
        {
            base.HideImpl();
            _suppressSelectionSync = true;
            _treeView.ClearSelection();
            _suppressSelectionSync = false;
        }

        // The scroll half of a selection made elsewhere (SelectionRevealService reports only a genuinely new
        // one): scrolls in place, never switches a panel or tab.
        private void OnRevealed(ObjectId objectId)
        {
            _pendingReveal = objectId;
            TryReveal();
        }

        // Three conditions rarely hold at once: the panel is up (a hidden subtree's ScrollToItem lands on a
        // frozen layout), the tree holds a row for the object (rebuilt per frame), the index resolves. The
        // request is kept until then.
        private void TryReveal()
        {
            if (!_pendingReveal.IsNotNull()) return;
            if (!Root.IsDisplayedInHierarchy())
            {
                StartHiddenRetry();
                return;
            }

            if (!_childrenRegistry.TryGetValue(_pendingReveal, out var bind)) return;

            var index = _treeView.viewController.GetIndexForId(bind.Data.id);
            if (index < 0) return;

            _pendingReveal = ObjectId.Null;
            _treeView.ScrollToItem(index);
        }

        private void OnAdd(ObjectId objectId)
        {
            if (!SelectionApplies) return;

            // objectId is always a LEVEL-scope id here (SelectionApplies), but may be outside the CURRENT
            // frame's hierarchy (selected from a timeline), so TryGetValue, never the indexer.
            if (!_childrenRegistry.TryGetValue(objectId, out var bind)) return;
            _suppressSelectionSync = true;
            _treeView.AddToSelectionById(bind.Data.id);
            _suppressSelectionSync = false;
        }

        private void OnRemove(ObjectId objectId)
        {
            if (!SelectionApplies) return;
            if (_pendingReveal == objectId) _pendingReveal = ObjectId.Null; // deselected before it could be shown

            if (!_childrenRegistry.TryGetValue(objectId, out var bind)) return;
            _suppressSelectionSync = true;
            _treeView.RemoveFromSelectionById(bind.Data.id);
            _suppressSelectionSync = false;
        }

        // Whether inframes (objects an effect spawns) get rows: a per-device preference, off by default;
        // those rows are engine-owned, unselectable and come and go with the playhead
        // (Docs/Editor/EDITOR_VIEWS.md).
        private bool RenderInframes => _gameData.Settings.GameEditor.Interface.RenderInframes;

        private void OnSettingsChanged(UserSettings settings) => ForceUpdateFrame();

        // Only clears the tree's own highlight; must NOT flow into SelectionService.Deselect
        // (_suppressSelectionSync), or clicking any unrelated UI would deselect everything everywhere.
        private void OnFocusOut(FocusOutEvent evt)
        {
            // Focus moving INSIDE this tab is not a loss: arrow stepping (SelectIndex) and a row's Active
            // checkbox raise a bubbling FocusOutEvent that would wipe a live highlight.
            if (evt.relatedTarget is VisualElement next && Root.Contains(next)) return;

            _suppressSelectionSync = true;
            _treeView.ClearSelection();
            _suppressSelectionSync = false;
        }

        private void OnLevelInitialized()
        {
            Expansion.Clear();
            ForceUpdateFrame();
        }

        /// <summary> Rebuilds regardless of whether the frame's composition changed - for everything
        /// the signature can't see (an operation's edit, the inframe toggle). </summary>
        private void ForceUpdateFrame()
        {
            _signatureValid = false;
            _nameCache.Clear(); // a name is data too: an edit may have changed one without touching composition
            UpdateFrame(true);
        }

        private void UpdateFrame(bool frameChanged)
        {
            using var _ = Profile.HierarchyRebuild();

            if (!_playData.levelInitialized) return;
            if (!frameChanged) return;

            // A hidden subtree's layout is frozen, so a rebuild done now would be thrown away and
            // repeated anyway; the debt is repaid by CheckBecameVisible.
            if (!Root.IsDisplayedInHierarchy())
            {
                _rebuildMissed = true;
                StartHiddenRetry();
                return;
            }

            var signature = ComputeFrameSignature();
            if (_signatureValid && signature == _lastSignature) return;
            _lastSignature = signature;
            _signatureValid = true;
            _rebuildMissed = false;

            // Clear
            foreach (var kvp in _childrenRegistry)
                _childrenPool.Release(kvp.Value.Children);
            _childrenRegistry.Clear();
            _treeSource.Clear();

            UpdateFramePrePass();
            UpdateFramePass();

            // SetRootItems hands back a collapsed tree, which clamps the scroll before RestoreExpansion
            // grows it again: an edit (an Active toggle) would jump the list to the top.
            var scrollOffset = _scrollView?.scrollOffset ?? Vector2.zero;

            // SetRootItems rebuilds row identities and resets the TreeView's selection, firing
            // selectedIndicesChanged([]) once; unsuppressed, that deselects the real selection in
            // SelectionService. Suppress, then resync the visual selection FROM SelectionService (OnAdd).
            _suppressSelectionSync = true;
            _treeView.SetRootItems(_treeSource);
            RestoreExpansion();
            _treeView.RefreshItems();
            _suppressSelectionSync = false;
            RestoreScrollOffset(scrollOffset);

            ResyncTreeSelection();
            TryReveal(); // the row this was waiting for may only now exist
        }

        // The scrollers' range follows layout, so an offset clamped now is retried once layout has run -
        // unless something (a reveal, the author) moved the list in between.
        private void RestoreScrollOffset(Vector2 offset)
        {
            if (_scrollView == null) return;
            _scrollView.scrollOffset = offset;
            if (_scrollView.scrollOffset == offset) return;

            var clamped = _scrollView.scrollOffset;
            _scrollView.schedule.Execute(() =>
            {
                if (_scrollView.scrollOffset == clamped) _scrollView.scrollOffset = offset;
            });
        }

        // Clears before re-adding, and never early-outs on an empty selection: this now also runs
        // after a toggle, where the row that was just deselected still carries the tree's own
        // highlight. Add-only would leave that highlight behind for good.
        private void ResyncTreeSelection()
        {
            using var selectedIds = SelectionApplies
                ? _selection.SelectedIds.ToNativeArray(Allocator.Temp)
                : new NativeArray<ObjectId>(0, Allocator.Temp);

            _suppressSelectionSync = true;
            _treeView.ClearSelection();
            foreach (var objectId in selectedIds)
            {
                if (_childrenRegistry.TryGetValue(objectId, out var bind))
                    _treeView.AddToSelectionById(bind.Data.id);
            }

            _suppressSelectionSync = false;
        }

        #region Expansion

        // The two END rungs cost O(exceptions): the tree returns collapsed, so only the unfolded handful is
        // touched (Expanded pays one ExpandAll first). PARTIAL must ask every registered row (the base
        // differs per kind) - fine for one panel's rows. Every call passes refresh:false.

        /// <summary> Re-applies <see cref="Expansion"/> to a tree whose rows have just been rebuilt.
        /// Runs between SetRootItems and RefreshItems, exactly like ResyncTreeSelection. </summary>
        private void RestoreExpansion()
        {
            _suppressExpansionSync = true;
            ApplyExpansionToTree();
            _suppressExpansionSync = false;
        }

        // Callers hold _suppressExpansionSync: every Expand/Collapse below raises
        // itemExpandedChanged exactly as an author clicking an arrow does.
        private void ApplyExpansionToTree()
        {
            // Resolved ONCE: Expansion is a service lookup now, and the loop below is the one
            // place the O(exceptions) claim above is actually cashed in.
            var expansion = Expansion;

            if (expansion.Mode == ExpansionMode.Partial)
            {
                ApplyPartialExpansionToTree(expansion);
                return;
            }

            var expanded = expansion.Mode == ExpansionMode.Expanded;
            if (expanded) _treeView.ExpandAll();
            else _treeView.CollapseAll();

            foreach (var objectId in expansion.Exceptions)
            {
                // An exception whose object is not in this frame at all keeps its entry and is
                // simply skipped - the tree has no row to fold, and the object may well be back on
                // the next frame the playhead reaches.
                if (!_childrenRegistry.TryGetValue(objectId, out var bind)) continue;

                if (expanded) _treeView.CollapseItem(bind.Data.id, false, false);
                else _treeView.ExpandItem(bind.Data.id, false, false);
            }
        }

        private void ApplyPartialExpansionToTree(HierarchyExpansion expansion)
        {
            _treeView.CollapseAll();

            foreach (var pair in _childrenRegistry)
            {
                if (!IsRowExpanded(expansion, pair.Key)) continue;

                _treeView.ExpandItem(pair.Value.Data.id, false, false);
            }
        }

        /// <summary> The fold answer for one row: typed off LevelState when the row is an object,
        /// kindless when it is the camera or the local player, which have no ObjectType and never
        /// appear in that map. </summary>
        private bool IsRowExpanded(HierarchyExpansion expansion, ObjectId objectId)
            => _gameData.LevelState.Instances.ObjectTypes.TryGetValue(objectId, out var type)
                ? expansion.IsExpanded(objectId, type)
                : expansion.IsExpanded(objectId);

        // The one capture point, and it covers every gesture that folds a row: the arrow, the
        // left/right keys (Fold/Unfold go through the same controller, which is what raises this)
        // and this view's own two buttons - which is why they have to be suppressed above.
        private void OnItemExpandedChanged(TreeViewExpansionChangedArgs args)
        {
            if (_suppressExpansionSync) return;

            var objectId = ToObjectId(args.id);
            var expansion = Expansion;
            SetRow(expansion, objectId, args.isExpanded);

            // Alt-clicking an arrow folds the whole subtree and reports it as ONE change on its
            // root, so the descendants have to be recorded too or the next rebuild would restore
            // them to whatever the default says and quietly undo half the gesture.
            if (args.isAppliedToAllChildren) SetSubtree(expansion, objectId, args.isExpanded);

            // ONE notification per gesture, raised after the whole subtree is recorded rather
            // than inside Set: an alt-click reports thousands of rows, and a timeline rebuild
            // per row would be a rebuild per object in the level.
            _expansions.Notify();
        }

        // The state is passed down rather than re-resolved per node: one alt-click reaches every
        // descendant, and Expansion is a service lookup now.
        private void SetSubtree(HierarchyExpansion expansion, ObjectId objectId, bool expanded)
        {
            if (!_childrenRegistry.TryGetValue(objectId, out var bind)) return;

            foreach (var child in bind.Children)
            {
                var childId = ToObjectId(child.id);
                SetRow(expansion, childId, expanded);
                SetSubtree(expansion, childId, expanded);
            }
        }

        // The kind is what the value is compared against, so writing one goes through the same
        // lookup reading one does - a Set that skipped it would record an exception against the
        // wrong base and fold the row back on the next rebuild.
        private void SetRow(HierarchyExpansion expansion, ObjectId objectId, bool expanded)
        {
            if (_gameData.LevelState.Instances.ObjectTypes.TryGetValue(objectId, out var type))
                expansion.Set(objectId, type, expanded);
            else expansion.Set(objectId, expanded);
        }

        // Writes the model's mode and mirrors it onto the tree straight away - waiting for the
        // next rebuild would leave the button looking like it did nothing until the playhead moved.
        private void OnExpansionCycleClicked()
        {
            if (_cycleLongPressFired)
            {
                _cycleLongPressFired = false;
                return;
            }

            Expansion.Cycle();

            _suppressExpansionSync = true;
            ApplyExpansionToTree();
            _suppressExpansionSync = false;

            RefreshExpansionButton();
            _expansions.Notify();
        }

        private void OnExpansionCycleHeld()
        {
            _cycleLongPressFired = true;
            _expansionMask.Show();
        }

        // THE CLASS REPORTS THE MODE, not whether any one row happens to be folded - the contract
        // the timeline's own fold button carries, and for the same reason: a button reporting
        // "something, somewhere, is folded" can never be pressed back into an off state.
        private void RefreshExpansionButton()
            => ExpansionButtonClasses.Apply(_expansionCycle, Expansion.Mode);

        #endregion

        private void StartHiddenRetry()
        {
            if (_hiddenRetry != null) return;
            _hiddenRetry = Root.schedule.Execute(CheckBecameVisible).Every(HiddenRetryIntervalMs);
        }

        private void StopHiddenRetry()
        {
            _hiddenRetry?.Pause();
            _hiddenRetry = null;
        }

        private void CheckBecameVisible()
        {
            if (!Root.IsDisplayedInHierarchy()) return;

            StopHiddenRetry();
            if (_rebuildMissed)
            {
                _rebuildMissed = false;
                ForceUpdateFrame(); // rebuilds, and its own TryReveal runs after it
            }
            else TryReveal();
        }

        // FNV-1a over exactly what UpdateFramePrePass/UpdateFramePass read, in that order; 64-bit because a
        // collision is silent. Hashing the RAW order is conservative (SortRows imposes the display order,
        // FrameHierarchyOrder): a reorder rebuilds an identical tree.

        // An id in the frame may be gone from LevelState (the frame is the last simulate's snapshot; overlay
        // services and the avatar destroy inframe objects on their own Tick). Absence is ordinary: the row
        // goes, and a sentinel is folded into the hash so it differs from never-present.

        /// <summary> Cheap fingerprint of the frame's object composition (ids, types, parenting,
        /// inframe filter). Equal signatures mean an identical tree, so the rebuild can be skipped. </summary>
        private ulong ComputeFrameSignature()
        {
            const ulong offsetBasis = 14695981039346656037UL;
            const ulong prime = 1099511628211UL;
            const uint Gone = uint.MaxValue;

            var instanceCount = _player.LevelFrameState.FrameIds.InstanceCount;
            var frameIds = _player.LevelFrameState.FrameIds.Ids;
            var objectTypes = _gameData.LevelState.Instances.ObjectTypes;
            var parentMap = _gameData.LevelState.Ids.Id2ParentId;

            var hash = offsetBasis;
            unchecked
            {
                hash = (hash ^ (RenderInframes ? 1ul : 0ul)) * prime;
                hash = (hash ^ (uint)instanceCount) * prime;

                for (var i = FrameIndex.Reserved; i < instanceCount; i++)
                {
                    var objectId = frameIds[i];
                    hash = (hash ^ (uint)objectId.value) * prime;
                    hash = (hash ^ (objectTypes.TryGetValue(objectId, out var objectType) ? (uint)objectType : Gone)) *
                           prime;
                    hash = (hash ^ (parentMap.TryGetValue(objectId, out var parentId) ? (uint)parentId.value : Gone)) *
                           prime;
                }
            }

            return hash;
        }

        // The authored name deliberately stays OUT of ComputeFrameSignature: renaming touches no
        // composition, so the signature would not see it either way. Renames arrive as an operation,
        // and every operation runs ForceUpdateFrame through AnyApplied, which drops this cache whole.

        /// <summary>
        /// Display name, cached per object: the authored name, else type plus id (also for rows with no
        /// model). The type is part of the key: a reused id of another type must not keep the old name.
        /// </summary>
        private string GetName(ObjectId objectId, FrameHierarchyType type)
        {
            if (_nameCache.TryGetValue(objectId, out var cached) && cached.Type == type)
                return cached.Name;

            var name = TryGetAuthoredName(objectId, out var authored)
                ? authored
                : $"{type.ToString()} - {objectId}";
            _nameCache[objectId] = new NameCacheEntry(type, name);
            return name;
        }

        private bool TryGetAuthoredName(ObjectId objectId, out string name)
        {
            name = null;
            var scope = _gameData.ActiveObjectScope;
            if (scope == null || !objectId.IsValid()) return false;
            if (!scope.Objects.TryGetValue(objectId, out var obj)) return false;
            if (string.IsNullOrWhiteSpace(obj.Name)) return false;

            name = obj.Name;
            return true;
        }

        private void UpdateFramePrePass()
        {
            var instanceCount = _player.LevelFrameState.FrameIds.InstanceCount;
            var frameIds = _player.LevelFrameState.FrameIds.Ids;
            var objectTypes = _gameData.LevelState.Instances.ObjectTypes;

            var renderInframes = RenderInframes;
            for (var i = FrameIndex.Reserved; i < instanceCount; i++)
            {
                var objectId = frameIds[i];
                // Gone since the frame was simulated - no row, exactly like an object that was
                // never there. See ComputeFrameSignature's header for why this is ordinary.
                if (!objectTypes.TryGetValue(objectId, out var objectType)) continue;
                var type = GetType(objectId, objectType);
                if (!renderInframes && IsInframe(type)) continue;

                var entry = new Entry(type, objectId, GetName(objectId, type));

                var children = _childrenPool.Get();
                var data = new ItemData(ToRowId(objectId), entry, children);
                _childrenRegistry[objectId] = new Bind(data, children); // data for children pass
            }

            // additional for camera
            {
                var children = _childrenPool.Get();
                var cameraEntry = Entry.CreateCamera(_text.Get(CameraNameKey));
                var cameraData = new ItemData(ToRowId(ObjectId.Camera), cameraEntry, children);
                _childrenRegistry[ObjectId.Camera] = new Bind(cameraData, children); // data for pass
            }
        }

        private void UpdateFramePass()
        {
            var instanceCount = _player.LevelFrameState.FrameIds.InstanceCount;
            var frameIds = _player.LevelFrameState.FrameIds.Ids;
            var parentMap = _gameData.LevelState.Ids.Id2ParentId;

            for (var i = FrameIndex.Reserved; i < instanceCount; i++)
            {
                var objectId = frameIds[i];
                if (!_childrenRegistry.TryGetValue(objectId, out var bind)) // prepass not include everything
                    continue;

                var parentId = parentMap[objectId];
                if (_childrenRegistry.TryGetValue(parentId, out var bindParent)) // parent is optional
                    bindParent.Children.Add(bind.Data); // update data for parent children
                else _treeSource.Add(bind.Data); // otherwise it's a root element, core data for TreeView
            }

            SortRows();

            // additional for camera - after the sort, so it stays pinned to the bottom
            {
                var bind = _childrenRegistry[ObjectId.Camera];
                _treeSource.Add(bind.Data);
            }
        }

        /// <summary> Puts every sibling group in a stable order that does not depend on how the
        /// interval tree happened to emit this frame - see <see cref="FrameHierarchyOrder"/> for why
        /// the frame's own id order cannot be used as one. </summary>
        private void SortRows()
        {
            _treeSource.Sort(_rowOrder);
            foreach (var kvp in _childrenRegistry)
            {
                var children = kvp.Value.Children;
                if (children.Count > 1) children.Sort(_rowOrder);
            }
        }

        private int CompareRows(ItemData left, ItemData right)
            => FrameHierarchyOrder.Compare(_gameData.LevelState.Instances.Layers, left.id, right.id);


        private static FrameHierarchyType GetType(ObjectId objectId, ObjectType type)
        {
            if (objectId == ObjectId.Camera) return FrameHierarchyType.Camera;
            if (objectId == ObjectId.LocalPlayer) return FrameHierarchyType.Player;
            if (objectId.IsValid()) return Entry.ConvertObject(type);
            if (objectId.IsInframe()) return Entry.ConvertInframe(type);
            throw new ArgumentOutOfRangeException(nameof(objectId));
        }

        private static bool IsInframe(FrameHierarchyType type)
        {
            return type is FrameHierarchyType.Inframe
                or FrameHierarchyType.ShapeInframe
                or FrameHierarchyType.EffectInframe
                or FrameHierarchyType.TextInframe;
        }

        private struct Bind
        {
            public readonly ItemData Data;
            public readonly List<ItemData> Children;

            public Bind(ItemData data, List<ItemData> children)
            {
                Data = data;
                Children = children;
            }
        }

        private readonly struct NameCacheEntry
        {
            public readonly FrameHierarchyType Type;
            public readonly string Name;

            public NameCacheEntry(FrameHierarchyType type, string name)
            {
                Type = type;
                Name = name;
            }
        }
    }

    public enum FrameHierarchyType : byte
    {
        Object = 0,
        ShapeObject = 1,
        EffectObject = 2,
        TextObject = 3,

        Inframe = 4,
        ShapeInframe = 5,
        EffectInframe = 6,
        TextInframe = 7,

        Camera = 8,
        Player = 9,

        // A placement is always a real, persisted object (never created via the Inframe pool - see
        // BH.Core.Services.PrefabMaterializer) so there is no PrefabInframe counterpart.
        PrefabObject = 10,
    }

    public readonly struct FrameHierarchyEntry
    {
        public readonly FrameHierarchyType Type;
        public readonly ObjectId ObjectId;
        public readonly string Name;

        public FrameHierarchyEntry(FrameHierarchyType type, ObjectId objectId, string name)
        {
            Type = type;
            ObjectId = objectId;
            Name = name;
        }

        public static FrameHierarchyType Convert(ObjectType type, bool inframe)
        {
            if (inframe)
            {
                return type switch
                {
                    ObjectType.RectObject => FrameHierarchyType.Inframe,
                    ObjectType.ShapeObject => FrameHierarchyType.ShapeInframe,
                    ObjectType.EffectObject => FrameHierarchyType.EffectInframe,
                    ObjectType.TextObject => FrameHierarchyType.TextInframe,
                    // No PrefabInframe - see the enum's own comment. Falls back to the plain
                    // (non-inframe) row in the unexpected case this is ever hit.
                    ObjectType.PrefabObject => FrameHierarchyType.PrefabObject,
                    _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
                };
            }

            return type switch
            {
                ObjectType.RectObject => FrameHierarchyType.Object,
                ObjectType.ShapeObject => FrameHierarchyType.ShapeObject,
                ObjectType.EffectObject => FrameHierarchyType.EffectObject,
                ObjectType.TextObject => FrameHierarchyType.TextObject,
                ObjectType.PrefabObject => FrameHierarchyType.PrefabObject,
                _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
            };
        }

        public static FrameHierarchyType ConvertObject(ObjectType type)
        {
            return type switch
            {
                ObjectType.RectObject => FrameHierarchyType.Object,
                ObjectType.ShapeObject => FrameHierarchyType.ShapeObject,
                ObjectType.EffectObject => FrameHierarchyType.EffectObject,
                ObjectType.TextObject => FrameHierarchyType.TextObject,
                ObjectType.PrefabObject => FrameHierarchyType.PrefabObject,
                _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
            };
        }

        public static FrameHierarchyType ConvertInframe(ObjectType type)
        {
            return type switch
            {
                ObjectType.RectObject => FrameHierarchyType.Inframe,
                ObjectType.ShapeObject => FrameHierarchyType.ShapeInframe,
                ObjectType.EffectObject => FrameHierarchyType.EffectInframe,
                ObjectType.TextObject => FrameHierarchyType.TextInframe,
                ObjectType.PrefabObject => FrameHierarchyType.PrefabObject,
                _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
            };
        }

        public static Entry CreateObject(ObjectId objectId, ObjectType objectType, string objectName)
        {
            var type = ConvertObject(objectType);
            return new Entry(type, objectId, objectName);
        }

        public static Entry CreateInframe(ObjectId objectId, ObjectType objectType, string objectName)
        {
            var type = ConvertInframe(objectType);
            return new Entry(type, objectId, objectName);
        }

        public static Entry CreateCamera(string cameraName)
        {
            return new Entry(FrameHierarchyType.Camera, ObjectId.Camera, cameraName);
        }
    }
}