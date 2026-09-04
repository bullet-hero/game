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
using BH.Services.Shared.Search;
using BH.Services.Shared.Search.Models;
using BH.Services.Shared.Search.Utils;
using BH.Services.Shared.Search.Views;

namespace BH.Services.GameEditor.Inspector.Contextual
{
    // The one modal that replaced nine. What each of those did - a header, a grid or list of cells, a
    // border on the current value, a fixed "None"/"No Parent" choice or two, Cancel and Close, one
    // callback fired at most once - is here exactly once, and what varied between them is now a
    // provider (which entries exist, what a cell looks like) plus a SearchPickerRequest (what this
    // opening is called and what it currently holds).
    //
    // It is STILL A PICKER, not the palette wearing a lock. The differences are deliberate: the
    // current value is marked, fixed options lead the results, choosing a row hands a payload back to
    // the caller instead of navigating the editor, and the domain chip cannot be removed.
    //
    // Results are a FLAT ranked list rather than the game-defined / user-defined sections the old
    // grids drew: once a query can reorder the list by relevance, a section that splits the best two
    // matches apart is working against the search. An untouched picker still opens in the order those
    // sections used to draw, because each provider numbers both of its tiers with one running
    // SearchEntry.Order - see SearchService.IsBetter. What those sections were FOR is answered by the
    // Game/Level chips instead: the author narrows to one tier and the ranking inside it is untouched,
    // which a section header can never do.
    //
    // The one domain with a filter of its own is Shape, and it is here rather than in the palette for
    // the same reason: 497 built-in shapes is the only collection in the project big enough that
    // typing a name is not always the fastest way to the one being looked for.

    /// <summary> The generic "pick one value" modal, locked to one domain by its caller. </summary>
    public class SearchPickerView : View
    {
        private readonly SearchService _searchService;
        private readonly SearchSourceRegistry _sources;
        private readonly EditorSettings _editorSettings;

        private readonly Label _title;
        private readonly TextField _search;
        private readonly Label _chip;
        private readonly VisualElement _filtersRow;
        private readonly SearchFilterBar _filters = new();
        private readonly ShapeFacetBar _shapeFacets = new();
        private readonly VisualElement _fixedOptions;
        private readonly ScrollView _grid;
        private readonly ListView _list;
        private readonly Label _empty;
        private readonly Button _create;
        private readonly Button _cancel;
        private readonly Button _close;

        private readonly List<SearchService.Result> _results = new();
        private readonly List<SearchFixedOption> _options = new();
        private readonly List<SearchCell> _gridCells = new();
        private readonly CompositeDisposable _disposables = new(8);

        private SearchPickerRequest _request;
        private ISearchProvider _provider;
        private bool _open;

        private readonly ILocalizedText _text;

        public SearchPickerView(SearchService searchService, SearchSourceRegistry sources,
            EditorSettings editorSettings, ILocalizedText text, VisualElement root) : base(root)
        {
            _text = text;
            _filters.SetLocalization(text);
            _searchService = searchService;
            _sources = sources;
            _editorSettings = editorSettings;

            _title = Root.Q<Label>("search-picker-title");
            _search = Root.Q<TextField>("search-picker-input");
            _chip = Root.Q<Label>("search-picker-chip");
            _filtersRow = Root.Q<VisualElement>("search-picker-filters");
            _fixedOptions = Root.Q<VisualElement>("search-picker-fixed");
            _grid = Root.Q<ScrollView>("search-picker-grid");
            _list = Root.Q<ListView>("search-picker-list");
            _empty = Root.Q<Label>("search-picker-empty");
            _create = Root.Q<Button>("search-picker-create");
            _cancel = Root.Q<Button>("cancel");
            _close = Root.Q<Button>("close");

            _list.makeItem = MakeListCell;
            _list.bindItem = BindListCell;
            _list.itemsSource = _results;
            _list.selectionType = SelectionType.None;

            _filtersRow.Add(_filters);
            _filtersRow.Add(_shapeFacets);

            // The chip is declared in the UXML and the two bars are added here, so it starts as the
            // row's FIRST child - and the row is laid out left to right with the chip parked right by
            // `margin-left: auto`, which absorbs the free space to the LEFT of whatever carries it.
            // First in the order, that would push the bars right along with it.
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

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _search.SubscribeCallbackValue(OnSearchChanged).AddTo(_disposables);
            _create.SubscribeCallback<ClickEvent>(_ => CreateAndPick()).AddTo(_disposables);
            _cancel.SubscribeCallback<ClickEvent>(_ => Hide()).AddTo(_disposables);
            _close.SubscribeCallback<ClickEvent>(_ => Hide()).AddTo(_disposables);
            Root.SubscribeBackdropClose(Hide).AddTo(_disposables);
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
        }

        // Everything the opening carried is dropped here rather than on the next Open: a request left
        // behind holds the caller's callback, and a stale callback fired later would commit an edit
        // against a field the author has since navigated away from.
        protected override void HideImpl()
        {
            base.HideImpl();

            _open = false;
            _request = default;
            _provider = null;
            _results.Clear();
            _options.Clear();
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
            Refresh(string.Empty).Forget();
            Show();
        }

        // WHICH FILTERS A PICKER OFFERS IS A PROPERTY OF ITS DOMAIN, decided here rather than by the
        // caller: a parent picker and an audio picker are opened by unrelated views that have no
        // business knowing which tags an object carries. Every axis is reset on each opening, since
        // the shape and the collider field open the same picker one after the other and a filter
        // carried over from the previous one reads as an empty catalogue with no cause on screen.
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

            await _searchService.QueryAsync(query, _results, Redraw);
            Redraw();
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

        // The pinned row is the LIST layout's answer only. A ListView owns every child it draws and
        // builds them from its own itemsSource, so there is no way to hand it a row it did not
        // virtualise - the options have to sit outside it. The grid has no such rule, and there they
        // are the scroll view's first cells instead (see RebuildGrid): "None" belongs among the things
        // it is an alternative to, not on a shelf above them where it reads as a second control.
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

        // The grid pools its own cells rather than rebuilding them: a shape grid is five hundred
        // entries and rebuilding it on every keystroke is five hundred element trees per character.
        // ListView does the same thing for the list layout on its own.
        //
        // ONE index space, options first: a pooled cell is bound by its position, so the click handler
        // registered once at creation has to resolve against whatever that position holds NOW. Which
        // is also why nothing caches the option count - it changes with the opening, not with the pool.
        private void RebuildGrid()
        {
            var total = _options.Count + _results.Count;

            while (_gridCells.Count < total)
            {
                var cell = new SearchCell();
                var index = _gridCells.Count;
                cell.RegisterCallback<ClickEvent>(_ => PickAt(index));

                _gridCells.Add(cell);
                _grid.Add(cell);
            }

            for (var i = 0; i < _gridCells.Count; i++)
            {
                var cell = _gridCells[i];
                if (i >= total)
                {
                    cell.style.display = DisplayStyle.None;
                    continue;
                }

                cell.style.display = DisplayStyle.Flex;
                cell.SetLayout(SearchCellLayout.Grid);

                if (i < _options.Count) BindOption(cell, _options[i]);
                else Bind(cell, _results[i - _options.Count]);
            }
        }

        // No badge and no type: an option is not something anybody authored, so both lines would name
        // a source it does not have.
        private void BindOption(SearchCell cell, in SearchFixedOption option)
        {
            cell.ClearCell();
            cell.SetTitle(_text.Get(option.LabelKey), SearchMatchRanges.None);
            cell.SetSubtitle(option.Subtitle);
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

        // Hide BEFORE invoking, and read the callback out first: the callback commits an operation,
        // which can reopen this very picker (a generator form rebuilding its rows), and a Hide running
        // after that would close the new opening instead of the old one. Every picker this replaced
        // had the same three lines for the same reason.
        private void Pick(SearchPayload payload)
        {
            var callback = _request.OnPicked;
            Hide();
            callback?.Invoke(payload);
        }

        // Creating is the CALLER's - only it knows which service mints the thing and under what
        // name - and picking stays this view's, so the new value leaves through the same Pick every
        // other choice does. That is what keeps the ordering Pick documents: hide first, then invoke
        // once, even though the callback here commits on top of an operation that has just run.
        //
        // The index the results came from is already stale by then and deliberately not refreshed:
        // the modal is closing, and the newly created id is the one thing the author was after.
        private void CreateAndPick()
        {
            if (!_open || !_request.CanCreate) return;
            Pick(_request.OnCreate());
        }
    }
}
