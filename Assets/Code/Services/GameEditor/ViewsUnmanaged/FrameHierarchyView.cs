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
        private readonly Button _expansionCycle;

        // The button's own hold, not a row's, and the only gesture here that opens a window
        // rather than a menu. LongPressGesture does NOT consume the press, so the click behind it
        // is still coming and would cycle the mode on top of opening the window - the flag is
        // what swallows it, the same shape LevelBrowserView takes.
        private LongPressGesture _cycleLongPress;
        private bool _cycleLongPressFired;
        private readonly List<ItemData> _treeSource;
        private readonly Dictionary<ObjectId, Bind> _childrenRegistry;
        private readonly Dictionary<ObjectId, NameCacheEntry> _nameCache;
        private readonly ObjectPool<List<ItemData>> _childrenPool;
        private readonly CompositeDisposable _disposables;

        /// <summary> Cached so the per-frame sort in <see cref="SortRows"/> allocates no delegate. </summary>
        private readonly Comparison<ItemData> _rowOrder;

        // This view rebuilds on EVERY simulated frame the playhead moves through, which during a
        // timeline scrub is every single Unity frame. A rebuild is SetRootItems + RefreshItems, and
        // RefreshItems rebinds every visible row - each rebind writes a Label's text, so the cost
        // lands as UI Toolkit layout + text shaping, not as anything this file appears to do. Two
        // gates keep that off the scrub path: the frame's own composition signature (an unchanged
        // composition needs no rebuild at all, and consecutive frames are almost always identical),
        // and actual visibility (a collapsed panel / unselected tab still gets ticked here).
        //
        // The signature covers what the TREE is built from - composition, parenting, types. Anything
        // else a row displays (a name, the Active flag its checkbox mirrors) can change with
        // the signature untouched, which is what the LevelEditor.AnyApplied subscription is for: any
        // operation invalidates it outright. Keep both in lockstep if a row ever shows something new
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

        // Guards OnSelectedIndexesChanged against its own programmatic TreeView mutations below
        // (OnAdd/OnRemove/OnFocusOut) - TreeView.AddToSelectionById/RemoveFromSelectionById/
        // ClearSelection all raise selectedIndicesChanged synchronously same as a real user click,
        // so without this a SelectionService-driven update would loop straight back into
        // _selection.Select/Deselect and re-trigger itself. Only a genuine click inside this
        // TreeView (which never sets this flag) should ever push a change back to SelectionService.
        private bool _suppressSelectionSync;

        // WHAT IS UNFOLDED SURVIVES THE REBUILD, and it has to be kept outside the TreeView to do
        // so: SetRootItems rebuilds the row identities from scratch on every simulated frame the
        // composition changes, resetting expansion along with selection, so a tree the author had
        // opened into snapped shut on the next edit. Restored below in the same suppressed window
        // ResyncTreeSelection uses, and for the same reason.

        // OWNED BY ExpansionService NOW, not by this view, and resolved per access rather than
        // cached: the level timeline folds by the same state (TimelineCollapseRules), the active
        // scope decides which instance answers, and the sync setting decides whether the two
        // surfaces share one. A cached reference would survive an entry into Prefab Mode and fold
        // rows of a scope it was never about.

        /// <summary> Which rows the author has unfolded - see <see cref="HierarchyExpansion"/> for
        /// why it is a default plus its exceptions rather than a flag per row. </summary>
        private HierarchyExpansion Expansion => _expansions.Hierarchy;

        // Guards OnItemExpandedChanged against this view's own ExpandItem/CollapseItem/ExpandAll
        // calls, which raise itemExpandedChanged exactly as a click on the arrow does - the same
        // arrangement as _suppressSelectionSync, and without it a restore would record itself and
        // an ExpandAll would fill the exception set with every node in the tree.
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

            // A TreeView builds its own ScrollView, so the shared scrollview1 class cannot be
            // authored on it in the UXML - and without it the tree scrolls with the default runtime
            // theme's near-white scrollbar, which is the one piece of this panel not wearing the
            // project's colours. Tagging the element reuses Style.uss' existing rules; copying them
            // into FrameHierarchyStyle.uss would fork the scrollbar's look for one tree.
            _treeView.Q<ScrollView>()?.AddToClassList("scrollview1");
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

        // One Row per recycled element, created on its first bind and kept in userData: the three
        // Q<> lookups and the change handler registration are per-ELEMENT work, while bind/unbind run
        // per REBIND (every visible row, on every rebuild). The handler reads its target off the Row
        // instead of capturing it, so it registers exactly once and can never be double-registered
        // or left holding a stale ObjectId - the failure mode the previous per-bind lambda had to
        // unregister in three places to avoid.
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

        // The CHECKBOX's userData is the source of truth, the row element's is only a lookup
        // shortcut: registering the change handler twice on one element would toggle two objects per
        // click (the exact bug the previous per-bind lambda existed to work around), so the check
        // that decides whether to register has to sit on the element the handler is registered on.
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

            // Focusable so a click lands keyboard focus inside this tab and the arrows below work
            // straight away - the same reason RawView builds its own rows focusable. A TreeView does
            // NOT take focus from a click by itself, and without this the KeyDownEvent handler on
            // Root is never on the event's path: the arrows silently did nothing.
            element.focusable = true;

            // Both ways into this row's context menu: a hold on touch, the secondary button on a
            // mouse (EditorInputRoles owns which is which). The row itself needs no selecting: the
            // TreeView already selected it on pointer-down, long before either of these fires.
            // Trickle-down, so the drag candidate is recorded before this tree's own selection
            // handling runs. The press itself is left alone - see the drag region's header.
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

            // The same one selection control the toolbar, the viewport and the level timeline carry -
            // one label, one action, decided by SelectionSummaryService rather than by this row, and
            // present only when it would do something. The row itself needs no "Select" item: the
            // TreeView selected it on pointer-down, before this menu existed.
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
            // FOLDING FOR THE TIMELINE, FROM THE TREE, and only while the two are NOT synced:
            // synced, this row's own arrow already is that control, and a second way to press it
            // sitting in the menu beside it explains nothing except that the author forgot the
            // setting. Offered on an object something hangs off, since folding a leaf hides
            // nothing.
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
            // Where that row used to be for a placement and its materialized children: those
            // cannot be packed (PrefabPackService.CanPack) and are exactly the objects that already
            // belong to a template, so what the row offers them is the way in. The two conditions
            // are complementary - no row ever shows both.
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

        // UI TOOLKIT RESERVES -1 AS "NO PARENT", AND ObjectId.Camera IS -1. `BaseTreeViewController`
        // walks `GetParentId` up to -1 to answer how deep a row sits, and it answers -1 for a root -
        // so a row whose OWN id is -1 is indistinguishable from the root, and every object parented
        // to the camera measured at depth zero and drew flush with it. Nothing else collides:
        // LocalPlayer (-2), PrefabRoot (-3) and the inframe ids are all further out.
        //
        // The camera's ROW id is moved rather than its ObjectId, which the format owns and cannot
        // change, and it is moved to a value no id can reach rather than to a neighbouring one. Both
        // directions live here so a row id and an ObjectId can never be swapped by accident.
        private const int CameraRowId = int.MinValue;

        private static int ToRowId(ObjectId objectId)
            => objectId == ObjectId.Camera ? CameraRowId : objectId.value;

        private static ObjectId ToObjectId(int rowId)
            => rowId == CameraRowId ? ObjectId.Camera : new ObjectId(rowId);

        // BOTH HALVES OF "HOW DEEP IS THIS ROW", and they are one method because they are one
        // answer: the arrow says whether this row opens, the indent says what it hangs under, and
        // setting either without the other is what produced a tree with no visible nesting at all.
        //
        // THE INDENT IS OURS, and Unity's own is switched off in the sheet (see
        // `.unity-tree-view__item-indents` there). The TreeView writes the width of its indent
        // elements INLINE, from the `--unity-tree-view-indent` custom property, so a USS rule for
        // them is silently outranked - which is exactly what happened: a `width: 20px` rule sat in
        // the sheet doing nothing and a child row lined up flush with its parent.
        //
        // A LEAF KEEPS ITS ARROW'S SLOT AND ONLY LOSES THE ARROW. Collapsing it outright
        // (`display: none`) was the previous answer and it made the tree unreadable in the one way
        // that matters: an icon's left edge stopped meaning anything, since a leaf spent no arrow
        // and sat a whole glyph left of an expandable sibling at the SAME depth - so a nested leaf
        // could line up left of the thing it hangs under. Reserving the slot makes every icon at one
        // depth share one column, which is the only reason the indent step is then free to be
        // smaller than the arrow: nesting is read off the column, not off the arrow's own width.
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

            // A VALID id is not a promise that the model still holds it. The rows come from the
            // player's frame state and the checkbox from the level model, and the two are one
            // simulation apart: deleting an object removes it from the scope immediately, while it
            // stays in the frame state until the next simulated frame - and a paused editor may not
            // produce one for a while. Until then the row is legitimately still there with nothing
            // behind it, exactly like the camera/player/inframe rows below, and is bound the same
            // way. Indexing here instead threw KeyNotFoundException on the first rebind after any
            // delete (a mouse move over the panel is enough to trigger one).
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

        // THIS TREE IS A LEVEL SURFACE: its rows come from LevelFrameState.FrameIds (see
        // ComputeFrameSignature), and only the NAMES on them are read through ActiveObjectScope. The
        // selection, meanwhile, is scope-relative - inside Prefab Mode it holds the open template's
        // own ids, unique only within it. So this view neither reads nor writes the selection while a
        // template is open: reading it would highlight whichever row happened to share the number,
        // writing it would put a level id into a set that means template ids. The tree stays inert
        // in Prefab Mode exactly as it was before the selection existed there.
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

            // Ctrl is the ONLY way in, here as everywhere else. A multi-row report used to enter the
            // mode too, because the TreeView's own shift range-select could produce one behind this
            // view's back - that gesture is now suppressed outright (see SuppressRangeSelect), so a
            // selection this view did not make one row at a time cannot happen any more.
            if (_multiSelectMode.ModifierHeld) _multiSelectMode.Enter();

            // A TreeView reports a plain click as "the selection is now exactly this one row",
            // which is a replace - the one thing the mode must not do while it applies. Treated as a
            // toggle on top of whatever was already selected instead, then mirrored back into the
            // tree. Gated on IsMultiSelectNow rather than IsActive, so releasing Ctrl under
            // MultiSelectRequiresHold gives back a plain replacing click here too.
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
            // Everything a row shows that the composition signature can't see (Active, and names
            // once they stop being derived from the id) changes only through an operation. A level
            // load is the other one: the frame number can land on the same composition signature the
            // previous level happened to have.
            _editor.AnyApplied.Subscribe(_ => ForceUpdateFrame()).AddTo(_disposables);
            // A different level is a different tree, so what was unfolded in the previous one means
            // nothing - and this is also the only sweep the exception set gets, which is what keeps
            // an id whose object was deleted from living forever.
            _playerService.LevelInitialized.Subscribe(_ => OnLevelInitialized()).AddTo(_disposables);
            // The camera row's name is the one text in this tree that comes from the string table,
            // and a language change moves nothing else - no operation is applied and the composition
            // signature is unchanged - so the rebuild has to be forced from here or the row keeps
            // the previous language until something unrelated invalidates it.
            _text.LanguageChanged.Subscribe(_ => ForceUpdateFrame()).AddTo(_disposables);
            // The inframe filter is a preference now (Editor Settings), and nothing simulates a frame
            // while a settings screen is open - without this the tree keeps the rows it was built
            // with until the playhead next moves.
            _gameData.OnSettingsChanged += OnSettingsChanged;
            // The OTHER surface folding the same state: a timeline collapsed a subtree (or a
            // reveal unfolded one) and, while the two are synced, this tree's own arrows are
            // describing it. RestoreExpansion runs inside the rebuild, so a forced one is the
            // whole of what is needed - and it is harmless when the write came from here, since
            // the tree already shows what it wrote.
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

        // DRAGGING A ROW ONTO ANOTHER CHANGES ITS PARENT, and the whole point of it being a drag is
        // that the tree already draws the answer: a reparent moves a row under another one, so the
        // gesture and its result are the same picture. Everything deciding WHETHER a given drop is
        // allowed is Utils/HierarchyDropRules, which is pure and tested; what lives here is the
        // pointer state machine and the highlight.
        //
        // A MOUSE AND A PEN ONLY, and that is a deliberate hole rather than an omission. A finger has
        // one gesture on this panel and the list already owns it - a touch that moves vertically is
        // how the tree scrolls, and that same movement is what would start a drag. The two cannot be
        // told apart by direction here (the rows ARE the vertical axis), and the hold that could
        // disambiguate them is already the context menu. On a phone the parent is changed from the
        // inspector's own Parent row, which is what it is for.
        //
        // THE PRESS IS NOT CONSUMED. The TreeView selects a row on pointer-down and that has to keep
        // working - a drag that began by clearing the selection would carry whatever was selected
        // BEFORE rather than the row under the cursor. Only movement past the threshold takes the
        // pointer, by capturing it, which is also what stops the tree scrolling under a live drag.
        //
        // THE DROP IS RESOLVED ON EVERY MOVE rather than once at the end, so a cycle, a no-op onto
        // the current parent and a chain past the depth cap all read as "this does nothing" while
        // the button is still down - instead of as silence after it was released.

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
            if (e.pointerType == UnityEngine.UIElements.PointerType.touch) return; // the list owns a finger's vertical drag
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

        // UI Toolkit's own collection navigation is unavailable here, exactly as it is in RawView:
        // EditorScope disables keyboard focus navigation for the whole editor panel
        // (UIFocusUtils.DisableFocusNavigation swallows NavigationMoveEvent, which is what a
        // TreeView's KeyboardNavigationManipulator drives itself off). So all four arrows are
        // handled here, which is also what lets left/right mean fold/unfold rather than "move focus
        // sideways".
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

        // Fold, then step OUT: on an already-folded row the useful move is to its parent, which is
        // how a deep branch is climbed without reaching for the mouse. The parent is found by
        // INDENTATION rather than by id - the ids here are ObjectIds, and TreeView's own "no parent"
        // answer is a sentinel a real ObjectId (Camera is -1) could be mistaken for.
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

        // Deliberately NOT suppressed: a keyboard move is a selection change exactly as a click is,
        // and OnSelectedIndexesChanged is what carries it into SelectionService for the rest of the
        // editor. _suppressSelectionSync exists for this view's own programmatic mirroring of a
        // selection made elsewhere, which this is not.
        private void SelectIndex(int index)
        {
            _treeView.SetSelection(index);
            _treeView.ScrollToItem(index);

            // Focus follows the selection, and it has to: rows are recycled elements, so the one
            // that had focus can be scrolled away and rebound to a different object, taking the
            // keyboard with it - after which the next arrow press would reach nothing. Null while
            // the row for that index has not been built yet, in which case focus stays where it is
            // and the arrows keep working from there.
            _treeView.GetRootElementForIndex(index)?.Focus();
        }

        #endregion

        // Shift-clicking a row is UI Toolkit's own range select, and this editor does not have one:
        // Ctrl is the only modifier that touches a selection anywhere (see MultiSelectModeService),
        // and a key meaning "toggle this one" in five places and "take everything between" in a sixth
        // is worse than one that means the same thing everywhere. Shift additionally dashes the
        // preview avatar, so a range select was one keypress away from moving the player as well.
        //
        // Swallowed on the way DOWN, before the TreeView's own handler sees it - there is no way to
        // ask for a range-less multi selection, and undoing the range afterwards would show it for a
        // frame and fight the tree's internal anchor.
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

        // The scroll half of a selection made ANYWHERE else - a clip clicked on the level timeline,
        // an inspector picker, a search result. Only a genuinely new selection reaches this
        // (SelectionRevealService); the tree is scrolled where it stands and no panel or tab is ever
        // switched, so a hierarchy the author is not looking at is simply already in the right place
        // when they look at it.
        private void OnRevealed(ObjectId objectId)
        {
            _pendingReveal = objectId;
            TryReveal();
        }

        // Three things have to be true at once and rarely are on the same frame: the panel is up
        // (a hidden subtree's ScrollToItem lands on a frozen layout), the tree currently holds a row
        // for the object (it is rebuilt per simulated frame, and the object may not be in this one at
        // all), and the row index is resolvable. So the request is kept until it can be carried out,
        // and dropped only once it has been - or once the object stops being selected.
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

            // Fix: was a direct indexer access (_childrenRegistry[objectId]) - threw
            // KeyNotFoundException whenever SelectionService selected an objectId that isn't
            // part of the CURRENTLY simulated frame's hierarchy (e.g. selected from Timeline,
            // where an object can be selected outside the frame range shown here right now).
            //
            // objectId is always a real LEVEL-scope id here - SelectionApplies above is what makes
            // that true - so it never needs translating (it used to, via the since removed
            // GameData.TryResolveFrameId).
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

        // Whether inframes - the objects an effect spawns while it plays - get rows of their own.
        // A per-device preference (BH.SDK's GameEditorSettings, Editor Settings > Home), off by
        // default: those rows are engine-owned, cannot be selected or edited, and appear and vanish
        // on their own as the playhead moves. It used to be a Toggle inside this panel's own options
        // window, which was the only thing that window - and the tab's whole header - existed for.
        private bool RenderInframes => _gameData.Settings.GameEditor.Interface.RenderInframes;

        private void OnSettingsChanged(UserSettings settings) => ForceUpdateFrame();

        // Only visually clears the TreeView's own highlight when focus moves elsewhere - must NOT
        // flow back into SelectionService.Deselect (see _suppressSelectionSync), otherwise clicking
        // ANY unrelated UI (an Inspector field, a preset button, ...) would silently deselect
        // whatever object/keyframe is currently selected everywhere else in the editor.
        private void OnFocusOut(FocusOutEvent evt)
        {
            // Focus moving INSIDE this tab is not a loss of it. Stepping between rows with the
            // arrows (which focuses the row it lands on, see SelectIndex) and ticking a row's own
            // Active checkbox both produce a FocusOutEvent that bubbles up to here, and clearing on
            // those wipes the highlight of a selection that is still very much made.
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

            // SetRootItems rebuilds the TreeView's row identities from scratch every simulated
            // frame (this runs on basically every edit, not just structural ones) - the TreeView
            // resets ITS OWN selection state as a side effect, firing selectedIndicesChanged([])
            // once. Without suppressing, that one empty-selection notification cascades into
            // OnSelectedIndexesChanged deselecting whatever is actually selected in
            // SelectionService - reproducibly on the very next resimulate after a fresh selection
            // (e.g. right after adding the first Size keyframe on a Text object), never again
            // afterwards (the TreeView's selection is already empty by then, so no further change
            // to notify). Suppress the cascade, then explicitly resync the TreeView's visual
            // selection FROM SelectionService (see OnAdd) since the rebuild just wiped it.
            _suppressSelectionSync = true;
            _treeView.SetRootItems(_treeSource);
            RestoreExpansion();
            _treeView.RefreshItems();
            _suppressSelectionSync = false;

            ResyncTreeSelection();
            TryReveal(); // the row this was waiting for may only now exist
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

        // THE TWO END RUNGS COST O(exceptions) RATHER THAN O(rows), which is the whole point of
        // storing a mode plus its exceptions: the tree comes back from SetRootItems fully collapsed,
        // so the common case (the author has unfolded a handful of branches) touches exactly those,
        // and the Expanded rung pays one ExpandAll before collapsing the handful they closed again.
        //
        // PARTIAL CANNOT, and that is the rung's price rather than an oversight: the base answer
        // differs per row's KIND, so there is no single ExpandAll or CollapseAll to start from and
        // every registered row has to be asked. A hierarchy is one panel's worth of rows plus its
        // registry - not the 19k objects a level timeline folds - so the walk is worth the rung.
        //
        // Every call passes refresh:false - the one RefreshItems the caller already does covers it,
        // and a refresh per item would make this quadratic.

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

        // FNV-1a over exactly what UpdateFramePrePass/UpdateFramePass read, in the order they read
        // it. 64-bit specifically because a collision here is silent: the tree would keep showing
        // the previous frame's composition.
        //
        // Hashing the RAW order is deliberately conservative now that SortRows imposes the displayed
        // one: the query can hand back the same objects in a different order (see FrameHierarchyOrder),
        // and this reads that as a change and rebuilds into an identical tree. Making it
        // order-independent would have to fold Layer in instead - which every layer edit already
        // invalidates through LevelEditor.AnyApplied - to buy the handful of rebuilds it saves.

        // AN ID IN THE FRAME NEED NOT STILL BE IN THE LEVEL STATE, and reading one as if it were is
        // what used to throw here (`Key: ObjectId=-1317 is not present`, from an Active toggle during
        // playback). LevelFrameState is a SNAPSHOT taken by the last simulate, while LevelState is
        // live: every overlay service in this folder creates and destroys inframe objects on its own
        // Tick - the marching ants, the gizmo handles, the grid, the collider fills - and the avatar
        // does the same on every respawn. Between such a destroy and the next simulate the frame goes
        // on listing an id nothing owns any more, and any UI event landing in that window (this one
        // runs from LevelEditor.AnyApplied, i.e. from a click) reads it.
        //
        // So absence is ordinary data, not an error: it means "destroyed after this frame was built",
        // the row goes away, and the signature has to CHANGE when it happens - hence a sentinel
        // folded in rather than the entry being skipped, which would let a vanished object hash
        // identically to one that was never there.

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

        /// <summary> Display name for a row, cached per object so a rebuild allocates nothing.
        /// The object's authored name when it has one; the type plus its id otherwise - which is
        /// also what the rows with no model behind them get (camera, player, inframe spawns).
        /// The type is part of the key's validity: an id reused by a different object type
        /// (e.g. across a level reload) must not keep the previous name. </summary>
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