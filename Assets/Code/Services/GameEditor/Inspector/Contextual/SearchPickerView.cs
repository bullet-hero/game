using System.Collections.Generic;
using BH.Services.GameEditor.Models.Search;
using BH.Services.GameEditor.Services.Search;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.GameEditor.Views.Search;
using BH.Shared.Extensions;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;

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
    // grids drew. A section header answers "where did this come from", which the origin badge on each
    // cell now answers per row - and once a query can reorder the list by relevance, a section that
    // splits the best two matches apart is working against the search. Ranking keeps game-defined
    // ahead of user-defined at equal score, so an untouched picker still opens in the old order.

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
        private readonly VisualElement _fixedOptions;
        private readonly ScrollView _grid;
        private readonly ListView _list;
        private readonly Label _empty;
        private readonly Button _cancel;
        private readonly Button _close;

        private readonly List<SearchService.Result> _results = new();
        private readonly List<SearchFixedOption> _options = new();
        private readonly List<SearchCell> _gridCells = new();
        private readonly CompositeDisposable _disposables = new(8);

        private SearchPickerRequest _request;
        private ISearchProvider _provider;
        private bool _open;

        public SearchPickerView(SearchService searchService, SearchSourceRegistry sources,
            EditorSettings editorSettings, VisualElement root) : base(root)
        {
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
            _cancel = Root.Q<Button>("cancel");
            _close = Root.Q<Button>("close");

            _list.makeItem = MakeListCell;
            _list.bindItem = BindListCell;
            _list.itemsSource = _results;
            _list.selectionType = SelectionType.None;

            _filtersRow.Add(_filters);
            _filters.Changed += () => Refresh(_search.value).Forget();

            // No domain buttons here: a picker's domain is decided by whoever opened it and the chip
            // beside the field says so. Offering buttons that cannot change it would be a lie.
            _filters.SetDomainsVisible(false);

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
            _cancel.SubscribeCallback<ClickEvent>(_ => Hide()).AddTo(_disposables);
            _close.SubscribeCallback<ClickEvent>(_ => Hide()).AddTo(_disposables);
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

            _title.text = request.Title ?? provider.PickerTitle;
            _chip.text = provider.PickerTitle;
            _search.SetValueWithoutNotify(string.Empty);
            _filters.Reset();
            _filters.SetDomainsVisible(false);

            RebuildFixedOptions();
            ApplyLayout(provider.Layout);
            Refresh(string.Empty).Forget();
            Show();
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
            var parsed = SearchQueryParser.Parse(text, _request.Query);
            var query = _filters.Apply(parsed.Query);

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
        private void RebuildFixedOptions()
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

            _fixedOptions.Clear();
            for (var i = 0; i < _options.Count; i++)
            {
                var option = _options[i];

                var cell = new SearchCell();
                cell.SetLayout(_provider.Layout);
                cell.SetTitle(option.Label, SearchMatchRanges.None);
                cell.SetSubtitle(option.Subtitle);
                cell.SetBadge(null);
                cell.SetCurrent(option.IsCurrent);

                var payload = option.Payload;
                cell.RegisterCallback<ClickEvent>(_ => Pick(payload));

                _fixedOptions.Add(cell);
            }

            _fixedOptions.style.display = _options.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        // The grid pools its own cells rather than rebuilding them: a shape grid is eighty entries and
        // rebuilding it on every keystroke is eighty element trees per character. ListView does the
        // same thing for the list layout on its own.
        private void RebuildGrid()
        {
            while (_gridCells.Count < _results.Count)
            {
                var cell = new SearchCell();
                var index = _gridCells.Count;
                cell.RegisterCallback<ClickEvent>(_ => PickResult(index));

                _gridCells.Add(cell);
                _grid.Add(cell);
            }

            for (var i = 0; i < _gridCells.Count; i++)
            {
                var cell = _gridCells[i];
                if (i >= _results.Count)
                {
                    cell.style.display = DisplayStyle.None;
                    continue;
                }

                cell.style.display = DisplayStyle.Flex;
                cell.SetLayout(SearchCellLayout.Grid);
                Bind(cell, _results[i]);
            }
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
            cell.Clear();
            _provider.BindCell(cell, result.Entry, result.Match.Ranges);
            cell.SetCurrent(result.Entry.Payload == _request.Current);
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
    }
}
