using System;
using System.Collections.Generic;
using BH.Services.GameEditor.Models.Search;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Shared.Extensions;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;
using BH.Shared.Localization;
using BH.Services.Shared;
using BH.Services.Shared.Search;
using BH.Services.Shared.Search.Models;
using BH.Services.Shared.Search.Utils;
using BH.Services.Shared.Search.Views;
using BH.Services.Root.Services;

namespace BH.Services.GameEditor.Inspector.Contextual
{
    // The one modal behind every resource pick. It is a picker, not the palette: the current value is marked,
    // fixed options lead, a row hands a payload back, and the domain chip cannot be removed. Flat ranked
    // results, not sections: Docs/Editor/INSPECTOR.md, "SearchPickerView".

    /// <summary> The generic "pick one value" modal, locked to one domain by its caller. </summary>
    public class SearchPickerView : View
    {
        private readonly SearchService _searchService;
        private readonly SearchSourceRegistry _sources;
        private readonly UINavigationService _uiNavigation;
        private readonly EditorSettings _editorSettings;
        private readonly GameData _gameData;

        private readonly Label _title;
        private readonly TextField _search;
        private readonly Label _chip;
        private readonly VisualElement _filtersRow;
        private readonly SearchFilterBar _filters = new();
        private readonly ShapeFacetBar _shapeFacets = new();
        private readonly VisualElement _fixedOptions;
        private readonly ListView _grid;
        private readonly ListView _list;
        private readonly Label _empty;
        private readonly Button _create;
        private readonly Button _cancel;
        private readonly Button _close;

        /// <summary>The row element the grid's cells sit in - see SearchStyle.uss.</summary>
        public const string GridRowUssClassName = "search-grid-row";

        // 186 = `.search-cell--grid` 180px + the 3px margin on both sides (SearchStyle.uss); written out
        // because the cell does not exist yet when it is measured. Move it with the width, never on its own.
        private const float GridCellWidth = 186f;

        // The grid's itemsSource: one entry per ROW, holding the index its first cell draws. A row is
        // what a ListView can virtualize; a cell is not.
        private readonly List<int> _gridRows = new();

        private readonly List<SearchService.Result> _results = new();
        private readonly List<SearchFixedOption> _options = new();
        private readonly KeybindingsService _keybindings;
        private IDisposable _cancelDisposable;

        private readonly CompositeDisposable _disposables = new(8);

        private int _gridColumns = 1;

        private ScrollView _gridScroll;

        private SearchPickerRequest _request;
        private ISearchProvider _provider;
        private bool _open;

        private readonly ILocalizedText _text;

        public SearchPickerView(SearchService searchService, SearchSourceRegistry sources,
            UINavigationService uiNavigation, EditorSettings editorSettings, GameData gameData,
            ILocalizedText text, VisualElement root, KeybindingsService keybindings) : base(root)
        {
            _keybindings = keybindings;
            _text = text;
            _filters.SetLocalization(text);
            _shapeFacets.SetLocalization(text);
            _searchService = searchService;
            _sources = sources;
            _uiNavigation = uiNavigation;
            _editorSettings = editorSettings;
            _gameData = gameData;

            _title = Root.Q<Label>("search-picker-title");
            _search = Root.Q<TextField>("search-picker-input");
            _chip = Root.Q<Label>("search-picker-chip");
            _filtersRow = Root.Q<VisualElement>("search-picker-filters");
            _fixedOptions = Root.Q<VisualElement>("search-picker-fixed");
            _grid = Root.Q<ListView>("search-picker-grid");
            _list = Root.Q<ListView>("search-picker-list");
            _empty = Root.Q<Label>("search-picker-empty");
            _create = Root.Q<Button>("search-picker-create");
            _cancel = Root.Q<Button>("cancel");
            _close = Root.Q<Button>("close");

            _list.makeItem = MakeListCell;
            _list.bindItem = BindListCell;
            _list.itemsSource = _results;
            _list.selectionType = SelectionType.None;

            _grid.makeItem = MakeGridRow;
            _grid.bindItem = BindGridRow;
            _grid.itemsSource = _gridRows;
            _grid.selectionType = SelectionType.None;

            // The width is unknown until the first layout, which comes AFTER Open built the rows (the modal
            // is display:none until Show), so rows are resolved again on every geometry change.
            _grid.RegisterCallback<GeometryChangedEvent>(_ => OnGridResized());

            _filtersRow.Add(_filters);
            _filtersRow.Add(_shapeFacets);

            // First in the row, the chip's `margin-left: auto` would push the bars right with it, so it goes
            // to the front after they are added.
            _chip.BringToFront();

            _filters.Changed += () => Refresh(_search.value).Forget();
            _shapeFacets.Changed += () => Refresh(_search.value).Forget();

            for (var i = 0; i < _sources.All.Count; i++)
            {
                if (_sources.All[i] is ISearchRepaintSource repaint)
                    repaint.RepaintRequested += OnRepaintRequested;
            }
        }

        private void OnRepaintRequested()
        {
            if (!_open) return;

            if (_provider.Layout == SearchCellLayout.List) _list.RefreshItems();
            else RebuildGrid();
        }

        // Fires on every layout of the grid, which includes the one that follows Show - so this is
        // what turns the one-column answer Open resolved against a hidden panel into the real one.
        private void OnGridResized()
        {
            if (!_open || _provider == null) return;
            if (_provider.Layout == SearchCellLayout.List) return;
            if (ResolveGridColumns() == _gridColumns) return;

            RebuildGrid();
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _search.SubscribeCallbackValue(OnSearchChanged).AddTo(_disposables);
            _create.SubscribeCallback<ClickEvent>(_ => CreateAndPick()).AddTo(_disposables);
            _cancel.SubscribeCallback<ClickEvent>(_ => Hide()).AddTo(_disposables);
            _close.SubscribeCallback<ClickEvent>(_ => Hide()).AddTo(_disposables);
            Root.SubscribeBackdropClose(Hide).AddTo(_disposables);

            // `.nav-visible` lives on the active navigation layer and this window is deliberately not
            // one - see UINavigationService.RegisterRingScope. Without the claim the ring around the
            // focused cell never draws.
            _uiNavigation.RegisterRingScope(Root);
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _cancelDisposable?.Dispose();
            _uiNavigation.UnregisterRingScope(Root);
            _disposables.Dispose();
        }

        // A window that stays closed for most of a session, and nothing in it lives on the
        // scheduler - the two conditions Docs/Plans/UI_PANEL_COST_PLAN_COMPLETED.md sets for this.
        protected override bool DetachWhenHidden => true;

        // Everything the opening carried is dropped here: a stale callback fired later would commit against a
        // field the author left. Escape closes it while shown (KeybindingsService.SubscribeCancelWindow).
        protected override void ShowImpl()
        {
            base.ShowImpl();
            _cancelDisposable = _keybindings.SubscribeCancelWindow(Hide);
        }

        protected override void HideImpl()
        {
            base.HideImpl();
            _cancelDisposable?.Dispose();
            _cancelDisposable = null;

            _open = false;
            _request = default;
            _provider = null;
            _results.Clear();
            _options.Clear();

            // The rows index into the two lists just cleared, so they go with them - a row surviving
            // the close is one a stray RefreshItems would bind against results that no longer exist.
            _gridRows.Clear();
            _grid.RefreshItems();

            _search.SetValueWithoutNotify(string.Empty);
        }

        /// <summary>
        /// Opens the picker for one request, replacing whatever it was showing. OnPicked fires at
        /// most once, and never when the author cancels or closes.
        /// </summary>
        public void Open(SearchPickerRequest request)
        {
            var domain = FirstDomain(request.Query.Domains);
            if (!_sources.TryGet(domain, out var source) || source is not ISearchProvider provider) return;

            _request = request;
            _provider = provider;
            _open = true;

            _title.text = _text.Get(request.TitleKey ?? provider.PickerTitleKey);
            _chip.text = _text.Get(provider.PickerTitleKey);
            _search.SetValueWithoutNotify(string.Empty);

            // Per opening, like every other part of this modal: the shape field and the collider
            // field open the same picker one after the other, and only one of them may mint.
            _create.style.display = request.CanCreate ? DisplayStyle.Flex : DisplayStyle.None;
            if (request.CanCreate) _create.text = _text.Get(request.CreateLabelKey);

            ConfigureFilters(domain);

            CollectOptions();
            ApplyLayout(provider.Layout);

            // "Nothing found" is an ANSWER, and there is none yet: a domain that has to be collected
            // yields across frames, so the first Redraw can be a frame or two away and the label would
            // flash in that gap. Redraw is the only thing that may raise it.
            _empty.style.display = DisplayStyle.None;

            Refresh(string.Empty).Forget();
            Show();
        }

        // Which filters a picker offers is the DOMAIN's property, and every axis is reset on each opening:
        // the shape and collider fields open this same picker in turn and a carried filter reads as an empty
        // catalogue.
        private void ConfigureFilters(SearchDomain domain)
        {
            // Objects are the one domain with tags anything sets. Resources have none - the tags that
            // would describe one (Unused above all) are declared and unanswered - so their bar is
            // hidden outright rather than shown holding filters that always empty the list.
            var tags = domain == SearchDomain.Object
                ? SearchTag.InFrame | SearchTag.Inactive | SearchTag.Placement
                : SearchTag.None;

            // The origin axis is the provider's own answer, not a domain table repeated here: a
            // domain holding one tier declares it and the bar hides the group, so nothing in this
            // view knows that prefabs are always the level's and eases always the game's.
            _filters.Configure(SearchContentKindMask.None, tags, _provider.OfferedOrigins);
            _filters.Reset();

            // The parent picker opens on what is on screen, every opening. Applied after Reset; the chip
            // still gives the whole level back. Level scope only: a template is not simulated, so it would
            // open empty.
            if (domain == SearchDomain.Object && _gameData.ActivePrefabId == null)
                _filters.Require(SearchTag.InFrame);

            var shapes = domain == SearchDomain.Shape;
            _shapeFacets.style.display = shapes ? DisplayStyle.Flex : DisplayStyle.None;
            if (shapes) _shapeFacets.Reset();
        }

        // A picker is locked to exactly one domain, so "the first bit set" is the whole answer. A
        // request whose mask holds several is a caller error rather than a case to handle - it would
        // mean asking for a value and being ready for two different types of it.
        private static SearchDomain FirstDomain(SearchDomainMask mask)
        {
            foreach (SearchDomain domain in System.Enum.GetValues(typeof(SearchDomain)))
            {
                if (domain != SearchDomain.None && mask.Accepts(domain)) return domain;
            }

            return SearchDomain.None;
        }

        private void OnSearchChanged(ChangeEvent<string> evt) => Refresh(evt.newValue).Forget();

        // Redrawn on every partial as well as at the end, so a domain that takes several frames to
        // collect fills the list as it goes instead of leaving it empty and then complete.
        private async UniTask Refresh(string text)
        {
            if (_provider == null) return; // a filter event arriving after the modal closed

            var parsed = SearchQueryParser.Parse(text, _request.Query);
            var query = _filters.Apply(parsed.Query);

            // Only the shape domain has facets, and only it may write them: a filter left on the query
            // of any other domain would be read by nothing and cost a nullable check per entry.
            if (_provider.Domain == SearchDomain.Shape)
                query = query.WithShapeFacets(_shapeFacets.Filter);

            // The trailing redraw is a fallback: QueryAsync re-collects over the same index and query, so a
            // partial already drew this. Drawing again rebuilt all 497 shape cells for nothing.
            var drawn = false;

            await _searchService.QueryAsync(query, _results, () =>
            {
                drawn = true;
                Redraw();
            });

            if (!drawn) Redraw();
        }

        private void Redraw()
        {
            if (!_open) return; // closed while the query was in flight

            var any = _results.Count > 0 || _options.Count > 0;
            _empty.style.display = any ? DisplayStyle.None : DisplayStyle.Flex;

            if (_provider.Layout == SearchCellLayout.List) _list.RefreshItems();
            else RebuildGrid();
        }

        private void ApplyLayout(SearchCellLayout layout)
        {
            var isList = layout == SearchCellLayout.List;
            _list.style.display = isList ? DisplayStyle.Flex : DisplayStyle.None;
            _grid.style.display = isList ? DisplayStyle.None : DisplayStyle.Flex;
        }

        // Fixed options lead the results and are never filtered - see SearchFixedOption. The
        // provider's own come first because they are properties of the domain (a prefab placement may
        // always reference nothing), the caller's after, because they are properties of the field.
        private void CollectOptions()
        {
            _options.Clear();
            _provider.CollectFixedOptions(_options, _request.Current);

            if (_request.ExtraOptions != null)
            {
                for (var i = 0; i < _request.ExtraOptions.Count; i++)
                {
                    var option = _request.ExtraOptions[i];
                    if (option.IsValid) _options.Add(option);
                }
            }

            RebuildFixedRow();
        }

        // The pinned row is the LIST layout's answer only: a ListView owns every child it draws. The grid's
        // options lead its one index space instead (RebuildGrid).
        private void RebuildFixedRow()
        {
            var pinned = _provider.Layout == SearchCellLayout.List;

            _fixedOptions.Clear();
            _fixedOptions.style.display = pinned && _options.Count > 0
                ? DisplayStyle.Flex
                : DisplayStyle.None;

            if (!pinned) return;

            for (var i = 0; i < _options.Count; i++)
            {
                var cell = new SearchCell();
                cell.SetLayout(SearchCellLayout.List);
                BindOption(cell, _options[i]);

                var payload = _options[i].Payload;
                cell.RegisterCallback<ClickEvent>(_ => Pick(payload));

                _fixedOptions.Add(cell);
            }
        }

        // The grid is virtualized by the ROW (a ListView cannot wrap): 497 Painter2D cells in a ScrollView
        // were 6798 triangles for a dozen visible. One index space, options first; a pooled cell is bound by
        // position, so its click resolves `userData` at click time and nothing caches the option count.
        private void RebuildGrid()
        {
            var total = _options.Count + _results.Count;
            var columns = ResolveGridColumns();

            // A changed column count changes what every pooled row holds, and a row builds its cells
            // once - so this is the one case that has to go through Rebuild rather than RefreshItems.
            var rebuild = columns != _gridColumns;
            _gridColumns = columns;

            _gridRows.Clear();

            var rows = SearchGridLayout.Rows(total, columns);
            for (var row = 0; row < rows; row++) _gridRows.Add(row * columns);

            _grid.itemsSource = _gridRows;

            if (rebuild) _grid.Rebuild();
            else _grid.RefreshItems();
        }

        // Measured off the ListView's own viewport (scrollbar already subtracted). Before the first layout
        // the width is 0 or NaN and the answer is one column; the geometry callback re-resolves it.
        private int ResolveGridColumns()
        {
            _gridScroll ??= _grid.Q<ScrollView>();

            var width = _gridScroll?.contentViewport?.contentRect.width ?? float.NaN;
            return SearchGridLayout.Columns(width, GridCellWidth);
        }

        private VisualElement MakeGridRow()
        {
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.AddToClassList(GridRowUssClassName);

            for (var i = 0; i < _gridColumns; i++)
            {
                var cell = new SearchCell();
                cell.SetLayout(SearchCellLayout.Grid);
                cell.RegisterCallback<ClickEvent>(OnGridCellClicked);
                row.Add(cell);
            }

            return row;
        }

        private void BindGridRow(VisualElement element, int rowIndex)
        {
            if (rowIndex < 0 || rowIndex >= _gridRows.Count) return;

            var total = _options.Count + _results.Count;
            var first = _gridRows[rowIndex];

            for (var column = 0; column < element.childCount; column++)
            {
                if (element[column] is not SearchCell cell) continue;

                var index = first + column;

                // The last row is short, and its empty cells are HIDDEN rather than left blank: a
                // blank cell is still a 180px box that pushes the real ones off centre.
                if (index >= total)
                {
                    cell.style.display = DisplayStyle.None;
                    cell.userData = null;
                    continue;
                }

                cell.style.display = DisplayStyle.Flex;
                cell.userData = index;

                if (index < _options.Count) BindOption(cell, _options[index]);
                else Bind(cell, _results[index - _options.Count]);
            }
        }

        private void OnGridCellClicked(ClickEvent evt)
        {
            if (evt.currentTarget is SearchCell { userData: int index }) PickAt(index);
        }

        // No badge and no type: an option is not something anybody authored, so both lines would name
        // a source it does not have.
        private void BindOption(SearchCell cell, in SearchFixedOption option)
        {
            cell.ClearCell();
            cell.SetTitle(_text.Get(option.LabelKey), SearchMatchRanges.None);
            cell.SetSubtitle(string.IsNullOrEmpty(option.SubtitleKey)
                ? null
                : option.SubtitleArgs == null
                    ? _text.Get(option.SubtitleKey)
                    : _text.Get(option.SubtitleKey, option.SubtitleArgs));
            cell.SetBadge(null);
            cell.SetCurrent(option.IsCurrent);
            cell.tooltip = _text.Get(option.LabelKey);
        }

        private VisualElement MakeListCell()
        {
            var cell = new SearchCell();
            cell.SetLayout(SearchCellLayout.List);
            return cell;
        }

        private void BindListCell(VisualElement element, int index)
        {
            if (element is not SearchCell cell || index >= _results.Count) return;

            // The click handler is re-registered per bind because a recycled row is handed a different
            // index; unregistering the previous one first is what keeps that from accumulating.
            cell.UnregisterCallback<ClickEvent>(OnListCellClicked);
            cell.userData = index;
            cell.RegisterCallback<ClickEvent>(OnListCellClicked);

            Bind(cell, _results[index]);
        }

        private void OnListCellClicked(ClickEvent evt)
        {
            if (evt.currentTarget is SearchCell cell && cell.userData is int index) PickResult(index);
        }

        private void Bind(SearchCell cell, in SearchService.Result result)
        {
            cell.ClearCell();
            _provider.BindCell(cell, result.Entry, result.Match.Ranges);
            cell.SetCurrent(result.Entry.Payload == _request.Current);

            // A grid cell is a square with room for one line of it, so the name it cannot show has to
            // be readable somewhere - the list layout sets the same tooltip for nothing and costs
            // nothing for it.
            cell.tooltip = result.Entry.Title;
        }

        // The pool's index space - options first, then results. See RebuildGrid.
        private void PickAt(int index)
        {
            if (index < 0) return;

            if (index < _options.Count)
            {
                Pick(_options[index].Payload);
                return;
            }

            PickResult(index - _options.Count);
        }

        private void PickResult(int index)
        {
            if (index < 0 || index >= _results.Count) return;
            Pick(_results[index].Entry.Payload);
        }

        // Hide BEFORE invoking, callback read out first: it commits an operation that can reopen this picker
        // (a generator form rebuilding rows), and a later Hide would close the new opening instead.
        private void Pick(SearchPayload payload)
        {
            var callback = _request.OnPicked;
            Hide();
            callback?.Invoke(payload);
        }

        // Creating is the CALLER's; picking stays this view's, so a created value leaves through the same
        // Pick (hide first, invoke once). The results index is stale by then and deliberately not refreshed.
        private void CreateAndPick()
        {
            if (!_open || !_request.CanCreate) return;
            Pick(_request.OnCreate());
        }
    }
}