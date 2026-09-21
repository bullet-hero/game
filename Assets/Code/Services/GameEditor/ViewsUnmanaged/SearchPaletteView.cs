using System;
using System.Collections.Generic;
using BH.Services.GameEditor.Models.Search;
using BH.Services.Shared;
using BH.Services.GameEditor.Services.Search;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Shared.Extensions;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;
using BH.Shared.Localization;
using BH.Services.Shared.Search;
using BH.Services.Shared.Search.Models;
using BH.Services.Shared.Search.Utils;
using BH.Services.Shared.Search.Views;
using BH.Services.Shared.UI;
using BH.Services.Root.Services;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    // "Go to anything" and "run anything", as TWO surfaces sharing one view. What separates this from
    // SearchPickerView is not the search but what CHOOSING does: a picker hands a value back to
    // whoever opened it, this acts on the editor itself (select an object, run a command).
    //
    // THE TWO MODES ARE TWO BUTTONS, not one list with a filter, because the author has already made
    // that choice before they press anything - nobody types a name without knowing whether they want a
    // thing or an action. The single mixed list this replaced made them restate it as a prefix, in a
    // list where a shape preset could outrank the object they were looking for. Resources are in
    // neither mode: a resource is picked through the field that needs it, by a picker that knows what
    // it is filling, and "find a shape" answered with "here is the tab it lives on" was never the
    // question.
    //
    // One view rather than two because everything below the title is identical - the same list, the
    // same ranked results, the same keyboard. What the mode decides is the base query, the title, the
    // hint and which filter chips exist, all of which are arguments.
    //
    // The list virtualises because the object domain alone can reach LevelRules.MaxObjects, and an
    // empty query matches all of it. SearchService caps what it hands over
    // (EditorSettings.Search.MaxResults), so the ListView never sees more than that - the cap and the
    // virtualisation solve different halves of the same problem and both are needed.

    /// <summary> The editor's search palette - level content in one mode, commands in the other. </summary>
    public class SearchPaletteView : View
    {
        private const string ContentTitleKey = "editor_search-palette_title";
        private const string CommandsTitleKey = "editor_search-palette_title-commands";

        private readonly SearchService _searchService;
        private readonly SearchSourceRegistry _sources;
        private readonly SearchNavigationService _navigation;
        private readonly UINavigationService _uiNavigation;
        private readonly EditorSettings _editorSettings;
        private readonly IFieldInputOpener _scrub;

        private readonly TextField _input;
        private readonly ListView _list;
        private readonly Label _empty;
        private readonly Label _hint;
        private readonly Label _title;
        private readonly VisualElement _filtersRow;
        private readonly SearchFilterBar _filters = new();
        private readonly Button _close;

        private readonly List<SearchService.Result> _results = new();
        private readonly KeybindingsService _keybindings;
        private IDisposable _cancelDisposable;

        private readonly CompositeDisposable _disposables = new(8);

        private SearchPaletteMode _mode = SearchPaletteMode.Content;
        private SearchQuery _baseQuery = SearchQuery.Content();
        private int? _frameJump;
        private bool _open;

        private readonly ILocalizedText _text;

        public SearchPaletteView(SearchService searchService, SearchSourceRegistry sources,
            SearchNavigationService navigation, UINavigationService uiNavigation,
            EditorSettings editorSettings, ILocalizedText text,
            IFieldInputOpener scrub, VisualElement root, KeybindingsService keybindings)
            : base(root)
        {
            _keybindings = keybindings;
            _text = text;
            _filters.SetLocalization(text);
            _searchService = searchService;
            _sources = sources;
            _navigation = navigation;
            _uiNavigation = uiNavigation;
            _editorSettings = editorSettings;
            _scrub = scrub;

            _input = Root.Q<TextField>("search-palette-input");
            _list = Root.Q<ListView>("search-palette-list");
            _empty = Root.Q<Label>("search-palette-empty");
            _hint = Root.Q<Label>("search-palette-hint");
            _title = Root.Q<Label>("search-palette-title");
            _filtersRow = Root.Q<VisualElement>("search-palette-filters");
            _close = Root.Q<Button>("close");

            _list.makeItem = MakeCell;
            _list.bindItem = BindCell;
            _list.itemsSource = _results;
            _list.selectionType = SelectionType.Single;
            _list.itemsChosen += OnItemsChosen;

            _filtersRow.Add(_filters);
            _filters.Changed += () => Refresh(_input.value).Forget();

            // A source whose rows change on their own (an audio preview ending) re-binds the list
            // without re-querying - see ISearchRepaintSource.
            for (var i = 0; i < _sources.All.Count; i++)
            {
                if (_sources.All[i] is ISearchRepaintSource repaint)
                    repaint.RepaintRequested += OnRepaintRequested;
            }
        }

        private void OnRepaintRequested()
        {
            if (_open) _list.RefreshItems();
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            _input.SubscribeCallbackValue(OnInputChanged).AddTo(_disposables);
            _close.SubscribeCallback<ClickEvent>(_ => Hide()).AddTo(_disposables);
            Root.SubscribeBackdropClose(Hide).AddTo(_disposables);

            // Enter runs the highlighted row from the text field itself: the author never leaves it,
            // so the list must be drivable without focusing it. KeyDown rather than KeyUp so a held
            // Enter does not fire again on release, after the palette has closed.
            //
            // ESCAPE IS DELIBERATELY NOT HANDLED HERE ANY MORE. Closing from this callback consumed
            // the UI Toolkit event and nothing else: the Cancel action still fired the same frame,
            // found the palette already gone and handed the press to whatever was under it - which
            // in the editor is EditorEscapeService opening the settings screen. It goes through
            // SubscribeCancelWindow like every other modal now, which also means the documented
            // two-stage behaviour applies: the first press gives the search field up, the second
            // closes the palette.
            _input.RegisterCallback<KeyDownEvent>(OnInputKeyDown);

            // THE RING CLASS DOES NOT REACH THIS WINDOW ON ITS OWN. `.nav-visible` lives on the
            // active navigation layer, and this window deliberately is not one - the editor is not
            // navigable. Without the claim `.nav-visible .search-cell--focused` never matches and
            // the author cannot see which result the arrows are standing on.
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
        // scheduler - the two conditions Docs/Plans/UI_PANEL_COST_PLAN.md sets for this.
        protected override bool DetachWhenHidden => true;

        // Escape closes it, subscribed while shown and dropped when hidden - the shape every
        // modal in this project uses, see KeybindingsService.SubscribeCancelWindow.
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
            _frameJump = null;
            _results.Clear();
            _input.SetValueWithoutNotify(string.Empty);
        }

        /// <summary> Opens the palette in one mode, optionally pre-filled. </summary>
        public void Open(SearchPaletteMode mode, string initialText = null)
        {
            _open = true;
            _mode = mode;
            _baseQuery = mode == SearchPaletteMode.Commands
                ? SearchQuery.Commands()
                : SearchQuery.Content();

            _title.text = _text.Get(mode == SearchPaletteMode.Commands ? CommandsTitleKey : ContentTitleKey);
            _hint.text = BuildHint(mode);

            ConfigureFilters(mode);

            _input.SetValueWithoutNotify(initialText ?? string.Empty);
            Refresh(initialText ?? string.Empty).Forget();
            Show();

            // Focus after Show: an element that is not displayed cannot take focus, so focusing first
            // silently does nothing and the author types into whatever had it before.
            //
            // ON A PHONE THE FOCUS IS THE BUG. A focused field raises the system keyboard over the
            // layout and is then edited underneath it - which is precisely what the input window
            // exists to replace, and what every field reached by a PRESS already avoids. This is the
            // one field nothing presses: the author asked for a search, so the search opens ready to
            // type. The window's own field is not delayed, so the list still filters per keystroke.
            if (!_scrub.TryOpenFor(_input)) _input.Focus();
        }

        // Content is the only mode with kinds to narrow - a command is not level content and carries
        // no kind at all, so offering the chips there would hand the author six buttons that empty the
        // list. Commands keep one tag, the only one anything sets for them.
        private void ConfigureFilters(SearchPaletteMode mode)
        {
            // No origin chips on either palette: neither searches a resource domain, and an object,
            // an audio track and a command are all the level author's own.
            if (mode == SearchPaletteMode.Commands)
                _filters.Configure(SearchContentKindMask.None, SearchTag.Disabled,
                    SearchOriginMask.None);
            else
                _filters.Configure(SearchContentKindMask.All,
                    SearchTag.InFrame | SearchTag.Inactive | SearchTag.Placement,
                    SearchOriginMask.None);

            _filters.Reset();
        }

        // The content hint shows the QUERY SYNTAX, so the two tokens inside it - the frame-jump
        // character and `tag:` - are passed in rather than written into the sentence: they are what
        // the parser accepts, and a translated `tag:` would be a filter that matches nothing.
        private string BuildHint(SearchPaletteMode mode)
            => mode == SearchPaletteMode.Commands
                ? _text.Get("editor_palette_hint-commands")
                : _text.Get("editor_palette_hint-content", SearchQueryParser.FrameJumpChar);

        private void OnInputChanged(ChangeEvent<string> evt) => Refresh(evt.newValue).Forget();

        // Redrawn on every partial as well as at the end, so the small domain shows up in the frame
        // the query starts and the object domain fills in behind it, rather than the whole list
        // appearing at once when the slowest one finishes.
        private async UniTask Refresh(string text)
        {
            var parsed = SearchQueryParser.Parse(text, _baseQuery);

            // A frame number means nothing in a list of commands, so the jump is a content-mode
            // affordance only - and ":" there is then ordinary text, matched like any other.
            _frameJump = _mode == SearchPaletteMode.Content ? parsed.FrameJump : null;

            var query = _filters.Apply(parsed.Query);

            await _searchService.QueryAsync(query, _results, Redraw);
            Redraw();
        }

        private void Redraw()
        {
            if (!_open) return; // closed while the query was in flight

            var hadSelection = _list.selectedIndex >= 0;
            _list.RefreshItems();

            var showEmpty = _results.Count == 0 && !_frameJump.HasValue;
            _empty.style.display = showEmpty ? DisplayStyle.Flex : DisplayStyle.None;
            _list.style.display = _results.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;

            // Only claim the first row when nothing was highlighted yet: a later partial arriving must
            // not drag the author's own highlight back to the top while they are still choosing.
            if (_results.Count > 0 && !hadSelection) _list.selectedIndex = 0;
        }

        private void OnInputKeyDown(KeyDownEvent evt)
        {
            switch (evt.keyCode)
            {
                case KeyCode.Return:
                case KeyCode.KeypadEnter:
                    Activate(_list.selectedIndex);
                    evt.StopPropagation();
                    return;

                case KeyCode.DownArrow:
                    Move(1);
                    evt.StopPropagation();
                    return;

                case KeyCode.UpArrow:
                    Move(-1);
                    evt.StopPropagation();
                    return;
            }
        }

        private void Move(int delta)
        {
            if (_results.Count == 0) return;

            var next = _list.selectedIndex + delta;
            if (next < 0) next = _results.Count - 1;
            if (next >= _results.Count) next = 0;

            _list.selectedIndex = next;
            _list.ScrollToItem(next);
        }

        private VisualElement MakeCell()
        {
            var cell = new SearchCell();
            cell.SetLayout(SearchCellLayout.List);
            return cell;
        }

        private void BindCell(VisualElement element, int index)
        {
            if (element is not SearchCell cell || index >= _results.Count) return;

            var result = _results[index];
            cell.ClearCell();

            if (_sources.TryGet(result.Entry.Domain, out var source) && source is ISearchProvider provider)
                provider.BindCell(cell, result.Entry, result.Match.Ranges);
            else
                cell.SetTitle(result.Entry.Title, result.Match.Ranges);
        }

        private void OnItemsChosen(IEnumerable<object> chosen)
        {
            _ = chosen;
            Activate(_list.selectedIndex);
        }

        // ":120" with no results is not an empty search - it is a jump, and pressing Enter on it is
        // the whole point. Checked before the row lookup so a frame number that happens to also match
        // an object's name still goes where the author typed.
        private void Activate(int index)
        {
            if (_frameJump.HasValue)
            {
                var frame = _frameJump.Value;
                Hide();
                _navigation.GoToFrame(frame);
                return;
            }

            if (index < 0 || index >= _results.Count) return;

            var entry = _results[index].Entry;
            if (!_sources.TryGet(entry.Domain, out var source)) return;

            // Hide BEFORE activating, for the reason every picker documents: activating can open
            // another screen, and a Hide running afterwards would close that one instead.
            Hide();
            source.Activate(entry);
        }
    }
}