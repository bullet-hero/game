using System;
using System.Collections.Generic;
using System.Threading;
using BH.GameEditor.Raw;
using BH.SDK.Serialization;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Utils;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.Keybindings;
using BH.Services.Shared.Utils;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged.Raw
{
    // THE RAW TAB IS ENGLISH BY DESIGN, and so are the errors it prints. It shows the saved model
    // exactly as the file stores it - member names, enum members, json shapes - so its own messages
    // name those things rather than describing them. Translating half of it would leave a sentence
    // in one language pointing at an identifier in another. Existing project policy; the glossary
    // entry `raw` is what an author reads instead.

    // The Level Settings "Raw" tab: the whole persisted model as one tree of [JsonProperty] slots,
    // read-only by default and editable as a session (RawEditService owns the draft and the commit).
    //
    // It is a ListView over a FLAT list of visible rows rather than a TreeView, and that is not a
    // style choice: TreeView.SetRootItems wants the whole tree materialized up front, and the Raw tree
    // over a real level is every field of every keyframe of every object - millions of nodes.
    // FrameHierarchyView can afford a TreeView because it only ever shows one frame's objects. Here
    // both the reflection work and the element count stay proportional to what is on screen, which is
    // the same rule the timeline drawers follow.
    //
    // Rows are hand-built rather than cloned from a .uxml template on purpose (LevelRulesView's own
    // journal rows do the same): the row is assembled once per POOLED element, so there is nothing to
    // lay out in UI Builder, and a template would need a serialized slot on EditorSettings that has to
    // be assigned by hand before the tab works at all.
    //
    // Everything expensive yields. The first chunk of an expansion runs inline so a five-field object
    // opens in the same frame; a dictionary of a hundred thousand objects walks chunk by chunk with a
    // frame between each, and stops after ChunksPerExpansion, leaving the rest behind a "load more"
    // row. Taking the draft copy is the other half of it and lives in RawEditService, on a pool thread.

    /// <summary> The Raw tree: browse the level file, and edit it as a session. </summary>
    public class RawView : View
    {
        private const int IndentStep = 26;
        private const int ValueMaxLength = 160;
        private const int RowFontSize = 32;
        private const int ValueFontSize = 30;
        private const int ButtonSize = 44;
        private const int ButtonFontSize = 28;
        private const int NameMinWidth = 280;
        private const int DotSize = 14;

        private readonly KeybindingsService _keybindings;
        private readonly RawEditService _rawEdit;
        private readonly PlayerService _playerService;
        private readonly SerializationService _serialization;
        private readonly UserLogger _logger;
        private readonly RawAddView _addView;

        private readonly Button _enter;
        private readonly Button _apply;
        private readonly Button _discard;
        private readonly Label _status;
        private readonly ListView _list;

        private readonly RawTreeBuilder _builder = new();
        private readonly List<RawNode> _roots = new();
        private readonly List<RawRowItem> _visible = new();
        private readonly CompositeDisposable _disposables = new(8);

        private CancellationTokenSource _cancellation;
        private IVisualElementScheduledItem _scheduled;

        // The model instance the current tree was built over. Comparing against it is what tells a
        // session event that changed WHAT the tree reads (entering or leaving Edit Mode swaps the live
        // level for a draft) from one that only changed what it should DRAW - a single edited field
        // must not collapse the whole tree.
        private object _builtModel;
        private int _builtVersion;
        private bool _treeValid;

        // The selection is remembered as the NODE, never as the row index: every expand, collapse and
        // structural edit renumbers the visible list, and an index survives none of them.
        private RawNode _selectedNode;
        private bool _selectedMore;
        private bool _suppressSelectionSync;

        private readonly ILocalizedText _text;

        public RawView(RawEditService rawEdit, PlayerService playerService, SerializationService serialization,
            UserLogger logger, RawAddView addView, KeybindingsService keybindings,
            ILocalizedText text, VisualElement root) : base(root)
        {
            _text = text;
            _keybindings = keybindings;
            _rawEdit = rawEdit;
            _playerService = playerService;
            _serialization = serialization;
            _logger = logger;
            _addView = addView;

            _enter = Root.Q<Button>("raw-enter");
            _apply = Root.Q<Button>("raw-apply");
            _discard = Root.Q<Button>("raw-discard");
            _status = Root.Q<Label>("raw-status");
            _list = Root.Q<ListView>("raw-list");

            _list.itemsSource = _visible;
            _list.makeItem = MakeRow;
            _list.bindItem = BindRow;
            _list.unbindItem = UnbindRow;
            _list.selectionType = SelectionType.Single;
            _list.selectedIndicesChanged += OnSelectedIndicesChanged;
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            _enter.SubscribeCallback<ClickEvent>(OnEnterClicked).AddTo(_disposables);
            _apply.SubscribeCallback<ClickEvent>(OnApplyClicked).AddTo(_disposables);
            _discard.SubscribeCallback<ClickEvent>(OnDiscardClicked).AddTo(_disposables);

            // On the whole tab rather than on the list, so the arrows work from wherever focus landed
            // inside it, and in the capture phase so nothing swallows them first - guarded by
            // IsEditingText, which is what leaves the caret keys to a focused field.
            Root.SubscribeCallback<KeyDownEvent>(OnKeyDown, TrickleDown.TrickleDown).AddTo(_disposables);

            _rawEdit.Changed.Subscribe(_ => OnSessionChanged()).AddTo(_disposables);
            // A level load collapses everything back to the two roots: a path that led into an object
            // this level does not have is a tree with a ghost in it, not a restored view.
            _playerService.LevelInitialized.Subscribe(_ => InvalidateTree()).AddTo(_disposables);
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            StopWork();
            _disposables.Dispose();
        }

        protected override void ShowImpl()
        {
            base.ShowImpl();
            _cancellation = new CancellationTokenSource();
            Refresh();
        }

        // A tab: ButtonMaskGroupWrapper hides it whenever another one is picked, so it leaves the
        // panel while unselected, and anything it schedules waits for the next show.
        // Docs/Plans/UI_PANEL_COST_PLAN.md sets the conditions.
        protected override bool DetachWhenHidden => true;

        protected override void HideImpl()
        {
            base.HideImpl();
            StopWork();
        }

        private void StopWork()
        {
            _scheduled?.Pause();
            _scheduled = null;

            _cancellation?.Cancel();
            _cancellation?.Dispose();
            _cancellation = null;
        }

        #region Session

        private void OnEnterClicked(ClickEvent evt)
        {
            if (!_rawEdit.CanEdit)
            {
                _logger.WarnKey("editor_raw_unavailable");
                return;
            }
            if (_cancellation == null) return;

            _rawEdit.EnterAsync(_cancellation.Token).Forget();
        }

        private void OnApplyClicked(ClickEvent evt) => _rawEdit.Apply();
        private void OnDiscardClicked(ClickEvent evt) => _rawEdit.Discard();

        // Two different questions, and only the second one is answered by the instance. Entering or
        // leaving Edit Mode SWAPS the model the tree reads; an operation applied from elsewhere
        // rewrites the same instance in place, which leaves every node addressing a slot that may no
        // longer be there. A committed field edit inside the session is neither, and must not collapse
        // the tree the author is working in.
        private void OnSessionChanged()
        {
            if (!ReferenceEquals(_rawEdit.Model, _builtModel) || _rawEdit.ModelVersion != _builtVersion)
            {
                InvalidateTree();
                return;
            }
            MarkDirty();
        }

        private bool IsEditing => _rawEdit.CurrentState == RawEditService.State.Editing;

        #endregion

        #region Tree

        private void InvalidateTree()
        {
            _roots.Clear();
            _visible.Clear();
            _selectedNode = null;
            _selectedMore = false;
            _treeValid = false;
            MarkDirty();
        }

        private void MarkDirty()
        {
            if (_scheduled != null) return;
            _scheduled = Root.schedule.Execute(() =>
            {
                _scheduled = null;
                Refresh();
            });
        }

        private void Refresh()
        {
            if (!IsVisible) return;

            if (!_treeValid) BuildRoots();
            RebuildVisible();
            _list.RefreshItems();
            RestoreSelection();
            UpdateChrome();
        }

        private void BuildRoots()
        {
            _roots.Clear();
            _treeValid = true;

            var level = _rawEdit.Model;
            var meta = _rawEdit.Meta;
            _builtModel = level;
            _builtVersion = _rawEdit.ModelVersion;

            if (level != null)
                _roots.Add(_builder.BuildRoot(RawRules.LevelRootName, RawRules.LevelRootPath, level));
            if (meta != null)
                _roots.Add(_builder.BuildRoot(RawRules.MetaRootName, RawRules.MetaRootPath, meta));
        }

        private void RebuildVisible()
        {
            _visible.Clear();
            for (var i = 0; i < _roots.Count; i++)
                AppendNode(_roots[i]);
        }

        private void AppendNode(RawNode node)
        {
            _visible.Add(new RawRowItem(node, false));
            if (!node.Expanded || node.Children == null) return;

            for (var i = 0; i < node.Children.Count; i++)
                AppendNode(node.Children[i]);

            if (node.HasMore) _visible.Add(new RawRowItem(node, true));
        }

        private void ToggleExpand(RawNode node)
        {
            if (node == null || !node.IsExpandable || node.Loading) return;

            if (node.Expanded)
            {
                node.Expanded = false;
                MarkDirty();
                return;
            }

            node.Expanded = true;
            if (node.Children != null)
            {
                MarkDirty();
                return;
            }
            StartLoad(node);
        }

        private void StartLoad(RawNode node)
        {
            if (node.Loading || _cancellation == null) return;
            LoadAsync(node, _cancellation.Token).Forget();
        }

        private async UniTaskVoid LoadAsync(RawNode node, CancellationToken token)
        {
            node.Loading = true;
            var model = _builtModel;
            try
            {
                for (var chunk = 0; chunk < RawRules.ChunksPerExpansion; chunk++)
                {
                    var added = _builder.ExpandChunk(node, RawRules.ChildrenChunk);
                    if (added == 0 || !node.HasMore) break;

                    Refresh();
                    await UniTask.Yield(PlayerLoopTiming.Update, token);

                    // The tree can be dropped out from under a running expansion - a level load, an
                    // operation from elsewhere, entering Edit Mode. The node being filled is then part
                    // of a tree nothing shows any more.
                    if (!ReferenceEquals(model, _builtModel)) return;
                }
            }
            catch (OperationCanceledException)
            {
                return;
            }
            finally
            {
                node.Loading = false;
            }

            Refresh();
        }

        /// <summary> Drops everything under a node and rebuilds it, keeping it open. Every structural
        /// edit goes through this: a removed item shifts every index after it, so patching the nodes
        /// one by one is how a raw editor grows a stale-cache bug. </summary>
        private void ReloadChildren(RawNode node)
        {
            if (node == null) return;

            var wasExpanded = node.Expanded;
            RawTreeBuilder.Invalidate(node);
            if (!wasExpanded)
            {
                MarkDirty();
                return;
            }

            node.Expanded = true;
            StartLoad(node);
            MarkDirty();
        }

        #endregion

        #region Keyboard and selection

        // UI Toolkit's own collection navigation is unavailable here: EditorScope disables keyboard
        // focus navigation for the whole editor panel (UIFocusUtils.DisableFocusNavigation swallows
        // NavigationMoveEvent, which is exactly what ListView's KeyboardNavigationManipulator drives
        // itself off). So all four arrows are handled here, which is also what lets left/right mean
        // fold/unfold rather than "move focus sideways".
        private void OnKeyDown(KeyDownEvent evt)
        {
            // A focused text field owns its own caret keys - this is the same guard every raw
            // InputSystem shortcut in this assembly carries.
            if (UIFocusUtils.IsEditingText(Root)) return;
            if (_visible.Count == 0) return;

            if (_keybindings.Matches(evt, ShortcutId.NavigateDown)) MoveSelection(1);
            else if (_keybindings.Matches(evt, ShortcutId.NavigateUp)) MoveSelection(-1);
            else if (_keybindings.Matches(evt, ShortcutId.NavigateRight)) Unfold();
            else if (_keybindings.Matches(evt, ShortcutId.NavigateLeft)) Fold();
            else return;

            evt.StopPropagation();
        }

        private void MoveSelection(int delta)
        {
            var index = SelectedIndex();
            var next = index < 0 ? (delta > 0 ? 0 : _visible.Count - 1) : index + delta;
            if (next < 0 || next >= _visible.Count) return;
            SelectIndex(next);
        }

        // Unfold, then step INTO: pressing right on an open node walks down rather than doing nothing,
        // which is what every tree the author already uses does.
        private void Unfold()
        {
            var index = SelectedIndex();
            if (index < 0)
            {
                SelectIndex(0);
                return;
            }

            var item = _visible[index];
            if (item.More)
            {
                StartLoad(item.Node);
                return;
            }

            var node = item.Node;
            if (node.IsExpandable && !node.Expanded)
            {
                ToggleExpand(node);
                return;
            }
            if (index + 1 < _visible.Count && _visible[index + 1].Node.Parent == node)
                SelectIndex(index + 1);
        }

        // Fold, then step OUT: on an already-folded node the useful move is to its parent, which is
        // how a deep branch is climbed without reaching for the mouse.
        private void Fold()
        {
            var index = SelectedIndex();
            if (index < 0) return;

            var item = _visible[index];
            var node = item.Node;
            if (!item.More && node.IsExpandable && node.Expanded)
            {
                ToggleExpand(node);
                return;
            }

            var parent = item.More ? node : node.Parent;
            if (parent == null) return;
            SelectNode(parent, false);
        }

        private int SelectedIndex()
        {
            if (_selectedNode == null) return -1;
            for (var i = 0; i < _visible.Count; i++)
            {
                if (_visible[i].Node == _selectedNode && _visible[i].More == _selectedMore) return i;
            }
            return -1;
        }

        private void SelectIndex(int index)
        {
            if (index < 0 || index >= _visible.Count) return;
            var item = _visible[index];
            _selectedNode = item.Node;
            _selectedMore = item.More;
            ApplySelection(index, scroll: true);
        }

        private void SelectNode(RawNode node, bool more)
        {
            _selectedNode = node;
            _selectedMore = more;
            ApplySelection(SelectedIndex(), scroll: true);
        }

        // Scrolling is the KEYBOARD's, never a refresh's: a chunked expansion refreshes on every chunk,
        // and following the selection there would yank the view back under a reader scrolling through
        // the rows the load is producing.
        private void ApplySelection(int index, bool scroll)
        {
            _suppressSelectionSync = true;
            if (index >= 0)
            {
                _list.SetSelectionWithoutNotify(new[] { index });
                if (scroll) _list.ScrollToItem(index);
            }
            else _list.ClearSelection();
            _suppressSelectionSync = false;
        }

        private void RestoreSelection()
        {
            if (_selectedNode == null) return;

            var index = SelectedIndex();
            if (index < 0)
            {
                _selectedNode = null;
                _selectedMore = false;
            }
            ApplySelection(index, scroll: false);
        }

        private void OnSelectedIndicesChanged(IEnumerable<int> indices)
        {
            if (_suppressSelectionSync) return;

            _selectedNode = null;
            _selectedMore = false;
            foreach (var index in indices)
            {
                if (index < 0 || index >= _visible.Count) break;
                _selectedNode = _visible[index].Node;
                _selectedMore = _visible[index].More;
                break;
            }
        }

        #endregion


        #region Editing

        private void Commit(Row row, string text)
        {
            if (!IsEditing || row.More) return;

            var node = row.Node;
            if (node == null) return;

            if (!RawWriter.TryWrite(node, text, _serialization.Serializer, out var error))
            {
                _logger.WarnKey("editor_raw_field-error", node.Path, error);
                return;
            }

            _rawEdit.MarkTouched(node.Path);
            // The written value can be a different shape entirely - a polymorphic variant swapped, a
            // null filled in - so whatever was built under this slot describes something else now.
            ReloadChildren(node);
        }

        private void AddElement(RawNode node)
        {
            if (!IsEditing || node == null) return;
            if (node.Kind is not (RawNodeKind.List or RawNodeKind.Dictionary)) return;

            _addView.Open(node, () =>
            {
                _rawEdit.MarkTouched(node.Path);
                ReloadChildren(node);
            });
        }

        private void RemoveElement(RawNode node)
        {
            if (!IsEditing || node == null || !node.IsRemovable) return;

            if (!RawCollectionOps.TryRemove(node, out var error))
            {
                _logger.Warn($"Raw: {node.Path} - {error}");
                return;
            }

            var parent = node.Parent;
            _rawEdit.MarkTouched(parent?.Path);
            ReloadChildren(parent);
        }

        #endregion

        #region Chrome

        private void UpdateChrome()
        {
            var state = _rawEdit.CurrentState;
            var editing = state == RawEditService.State.Editing;
            var preparing = state == RawEditService.State.Preparing;

            _enter.style.display = editing || preparing ? DisplayStyle.None : DisplayStyle.Flex;
            _enter.SetEnabled(_rawEdit.CanEdit);

            _discard.style.display = editing ? DisplayStyle.Flex : DisplayStyle.None;
            // A commit with nothing to commit is a button that pushes an empty level swap onto the
            // undo stack, so it is absent rather than disabled.
            _apply.style.display = editing && _rawEdit.HasChanges ? DisplayStyle.Flex : DisplayStyle.None;

            _status.text = state switch
            {
                RawEditService.State.Preparing => _text.Get("editor_raw-status_preparing"),
                RawEditService.State.Editing => _rawEdit.HasChanges
                    ? _text.Get("editor_raw-status_editing-changes", _rawEdit.Touched.Count)
                    : _text.Get("editor_raw-status_editing"),
                _ => _rawEdit.CanEdit
                    ? _text.Get("settings_level-settings_raw-status")
                    : _text.Get("editor_raw-status_read-only-unavailable"),
            };
        }

        #endregion

        #region Rows

        // Everything a row can ever show is built HERE, once per pooled element - the three editing
        // controls included, even though only one of them is ever visible at a time. Creating the
        // matching control on demand was the first shape and the wrong one: a ListView recycles its
        // elements, so leaving Edit Mode, entering it again, or simply scrolling past would rebuild
        // controls that had no reason to change. A mode switch now only flips `display`.
        //
        // Every glyph here is plain ASCII, matching the toolbar's own text buttons ("D" for duplicate,
        // "..." for the clipboard): the project's font is not guaranteed to carry the arrow and pencil
        // glyphs an icon font would, and a missing glyph is an invisible button.
        private VisualElement MakeRow()
        {
            var container = new VisualElement();
            container.style.flexDirection = FlexDirection.Row;
            container.style.alignItems = Align.Center;
            // Focusable so a click lands keyboard focus inside the tab and the arrows work straight
            // away - the tree is navigable without ever reaching for the mouse again.
            container.focusable = true;

            var indent = new VisualElement();
            indent.style.flexShrink = 0;

            var arrow = MakeIconButton(">");

            var dot = new VisualElement();
            dot.style.width = DotSize;
            dot.style.height = DotSize;
            dot.style.flexShrink = 0;
            dot.style.marginRight = 6;
            dot.style.borderTopLeftRadius = DotSize / 2;
            dot.style.borderTopRightRadius = DotSize / 2;
            dot.style.borderBottomLeftRadius = DotSize / 2;
            dot.style.borderBottomRightRadius = DotSize / 2;
            dot.style.backgroundColor = new StyleColor(new Color(1f, 0.72f, 0.2f));

            var name = new Label();
            name.AddToClassList("text1");
            name.style.fontSize = RowFontSize;
            name.style.flexShrink = 0;
            name.style.minWidth = NameMinWidth;
            name.style.unityTextAlign = TextAnchor.MiddleLeft;

            // The versioned-aggregate marker. Its own label rather than text appended to the name, so
            // it can be dimmed - it describes the FILE's structure (which envelopes the level is split
            // into), not the field, and reading as loudly as the name would say otherwise.
            var version = new Label();
            version.AddToClassList("text1");
            version.style.fontSize = ValueFontSize;
            version.style.opacity = 0.5f;
            version.style.flexShrink = 0;
            version.style.marginRight = 8;
            version.style.display = DisplayStyle.None;
            version.style.unityTextAlign = TextAnchor.MiddleLeft;

            var value = new Label();
            value.AddToClassList("text1");
            value.style.fontSize = ValueFontSize;
            value.style.opacity = 0.75f;
            value.style.flexGrow = 1;
            value.style.flexShrink = 1;
            value.style.minWidth = 0;
            value.style.unityTextAlign = TextAnchor.MiddleLeft;

            var toggle = RawFieldFactory.CreateToggle();
            var dropdown = RawFieldFactory.CreateDropdown();
            var field = RawFieldFactory.CreateTextField();

            var add = MakeIconButton("+");
            var remove = MakeIconButton("-");

            container.Add(indent);
            container.Add(arrow);
            container.Add(dot);
            container.Add(name);
            container.Add(version);
            container.Add(value);
            container.Add(toggle);
            container.Add(dropdown);
            container.Add(field);
            container.Add(add);
            container.Add(remove);

            var row = new Row(indent, arrow, dot, name, version, value, toggle, dropdown, field, add, remove);
            container.userData = row;

            // Registered once per POOLED element and reading their target off the Row, never captured
            // per bind - a handler added on every bind stacks one more copy on that element each time
            // it scrolls past (see LogView's own unbind dance for the alternative). A bind pushes its
            // value with SetValueWithoutNotify, so none of these three fires on a rebind.
            arrow.clicked += () => OnRowToggle(row);
            name.RegisterCallback<ClickEvent>(_ => OnRowToggle(row));
            toggle.RegisterValueChangedCallback(evt => Commit(row, evt.newValue.ToString()));
            dropdown.RegisterValueChangedCallback(evt => Commit(row, evt.newValue));
            field.RegisterValueChangedCallback(evt => Commit(row, evt.newValue));
            add.clicked += () => AddElement(row.Node);
            remove.clicked += () => RemoveElement(row.Node);

            return container;
        }

        private static Button MakeIconButton(string text)
        {
            var button = new Button { text = text };
            button.AddToClassList("btn-icon1");
            button.style.width = ButtonSize;
            button.style.height = ButtonSize;
            button.style.flexShrink = 0;
            button.style.fontSize = ButtonFontSize;
            button.style.marginLeft = 1;
            button.style.marginRight = 1;
            button.style.paddingLeft = 0;
            button.style.paddingRight = 0;
            return button;
        }

        private void OnRowToggle(Row row)
        {
            if (row.Node == null) return;

            SelectNode(row.Node, row.More);
            if (row.More)
            {
                StartLoad(row.Node);
                return;
            }
            ToggleExpand(row.Node);
        }

        private void BindRow(VisualElement element, int index)
        {
            if (element.userData is not Row row) return;
            if (index < 0 || index >= _visible.Count) return;

            var item = _visible[index];
            var node = item.Node;
            row.Node = node;
            row.More = item.More;

            if (item.More)
            {
                row.Indent.style.width = (node.Depth + 1) * IndentStep;
                row.Arrow.style.visibility = Visibility.Hidden;
                row.Dot.style.visibility = Visibility.Hidden;
                row.Name.text = node.Loading
                    ? "loading..."
                    : $"... +{node.TotalCount - node.LoadedCount} more";
                row.Version.style.display = DisplayStyle.None;
                ShowValueText(row, string.Empty);
                row.Add.style.display = DisplayStyle.None;
                row.Remove.style.display = DisplayStyle.None;
                return;
            }

            row.Indent.style.width = node.Depth * IndentStep;

            row.Arrow.style.visibility = node.IsExpandable ? Visibility.Visible : Visibility.Hidden;
            row.Arrow.text = node.Loading ? "..." : node.Expanded ? "v" : ">";

            BindDot(row, node);
            row.Name.text = node.Name;

            if (node.Version == null) row.Version.style.display = DisplayStyle.None;
            else
            {
                row.Version.style.display = DisplayStyle.Flex;
                row.Version.text = "(" + node.Version + ")";
            }

            // Read-only is the SAME row with its controls hidden - the value falls back to the plain
            // summary label, which is also the only thing a collection ever shows.
            if (IsEditing && node.IsEditable) BindEditor(row, node);
            else ShowValueText(row, SummarizeSafely(node));

            row.Add.style.display = IsEditing && node.Kind is RawNodeKind.List or RawNodeKind.Dictionary
                ? DisplayStyle.Flex : DisplayStyle.None;
            row.Remove.style.display = IsEditing && node.IsRemovable
                ? DisplayStyle.Flex : DisplayStyle.None;
        }

        // Filled means "this field was rewritten", hollow means "something under this was". Without the
        // second one a change three levels down a collapsed branch is invisible, and a session looks
        // empty until every branch is opened.
        private void BindDot(Row row, RawNode node)
        {
            var touched = _rawEdit.Touched;
            if (touched.IsTouched(node.Path))
            {
                row.Dot.style.visibility = Visibility.Visible;
                row.Dot.style.opacity = 1f;
                return;
            }
            if (touched.IsTouchedBelow(node.Path))
            {
                row.Dot.style.visibility = Visibility.Visible;
                row.Dot.style.opacity = 0.35f;
                return;
            }
            row.Dot.style.visibility = Visibility.Hidden;
        }

        private void BindEditor(Row row, RawNode node)
        {
            if (!RawFieldFactory.Bind(node, _serialization.Serializer,
                    row.Toggle, row.Dropdown, row.Field, ref row.EnumType))
            {
                ShowValueText(row, SummarizeSafely(node));
                return;
            }
            row.Value.style.display = DisplayStyle.None;
        }

        private static void ShowValueText(Row row, string text)
        {
            RawFieldFactory.HideAll(row.Toggle, row.Dropdown, row.Field);
            row.Value.style.display = DisplayStyle.Flex;
            row.Value.text = text;
        }

        // Raw exists to look at data nothing else survives, so a slot that throws on read shows that it
        // did rather than taking the panel down with it.
        private string SummarizeSafely(RawNode node)
        {
            try
            {
                return RawValueCodec.Summarize(node, _serialization.Serializer, ValueMaxLength);
            }
            catch (Exception exception)
            {
                return "<unreadable: " + exception.GetType().Name + ">";
            }
        }

        private static void UnbindRow(VisualElement element, int index)
        {
            if (element.userData is not Row row) return;
            row.Node = null;
            row.More = false;
        }

        private readonly struct RawRowItem
        {
            public readonly RawNode Node;

            /// <summary> This row is the parent's "load the next chunk" affordance, not the node. </summary>
            public readonly bool More;

            public RawRowItem(RawNode node, bool more)
            {
                Node = node;
                More = more;
            }
        }

        private sealed class Row
        {
            public readonly VisualElement Indent;
            public readonly Button Arrow;
            public readonly VisualElement Dot;
            public readonly Label Name;
            public readonly Label Version;
            public readonly Label Value;
            public readonly Toggle Toggle;
            public readonly DropdownField Dropdown;
            public readonly TextField Field;
            public readonly Button Add;
            public readonly Button Remove;

            public RawNode Node;
            public bool More;

            /// <summary> Which enum the dropdown's choices currently describe, so the list is rebuilt
            /// only when this pooled row moves to a different kind of slot. </summary>
            public Type EnumType;

            public Row(VisualElement indent, Button arrow, VisualElement dot, Label name, Label version,
                Label value, Toggle toggle, DropdownField dropdown, TextField field, Button add, Button remove)
            {
                Indent = indent;
                Arrow = arrow;
                Dot = dot;
                Name = name;
                Version = version;
                Value = value;
                Toggle = toggle;
                Dropdown = dropdown;
                Field = field;
                Add = add;
                Remove = remove;
            }
        }

        #endregion
    }
}
