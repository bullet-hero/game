using System;
using System.Collections.Generic;
using System.Globalization;
using BH.Core.Models;
using BH.Core.Models.Levels;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models.Enums.Meta;
using BH.SDK.Models.Enums.Settings;
using BH.Services.Shared.Search.Models;
using BH.Services.Shared.Search.Utils;
using BH.Services.Shared.Search.Views;
using BH.Services.Shared.Elements;
using BH.Services.Shared.UI;
using BH.Services.Shared.ViewsUnmanaged;
using BH.Services.Shared.Statistics;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using BH.Shared.Logging;
using UniRx;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.Shared.Levels
{
    // ONE BROWSER, TWO HOSTS. The menu had one and the editor had a near-identical copy - same
    // element names, same LevelPreview template, same `search` field whose handler was a Debug.Log
    // in BOTH of them. This is that browser, once, in the assembly they both already reference; what
    // is left to each host is the only thing that actually differed, which is what choosing a row
    // DOES (play it, or open it for editing).
    //
    // IT REUSES THE SEARCH STACK'S PUBLIC SURFACE rather than its pipeline, and the distinction is
    // deliberate. SearchCell draws the rows, SearchMatcher ranks them and SearchHighlight marks the
    // matched characters - so a level row looks and sorts exactly like a shape or a prefab row does.
    // What it does NOT do is go through SearchService and SearchIndexService: that index is built
    // around the CONTENTS of one level being edited, its domains are that level's collections, and
    // registering levels as a twelfth domain would put every level on disk into the editor's command
    // palette. The engine's value here is its vocabulary, not its plumbing.
    //
    // SOURCES ARE CHIPS BUILT FROM THE SOURCES THAT EXIST, not from an enum. Which of them a build
    // has is decided by its BuildSpec, so a closed set would have to name every store this game ever
    // ships to. Everything else a list can be narrowed by lives in the Filters window
    // (LevelFiltersView), and the whole state - query, order, sources and filters - is a LevelFilter
    // the host hands in, so it outlives this view.
    //
    // THE LAYOUT TOGGLE IS THE ONE CONTROL THE EDITOR'S SEARCH DOES NOT HAVE, and levels are the one
    // domain that earns it: a cover is worth seeing, and so is a description, and no single cell
    // shape shows both well. Which one a screen OPENS on is a setting per host (the menu's defaults to
    // the grid, where the cover leads; the editor's to the list), applied by ApplyDefaultLayout; the
    // toggle switches it for the session.

    /// <summary>
    /// The level browser: a search field, source chips, a Filters window, and the results as either a
    /// grid of covers or a list of rows. Shared by the menu and the in-game editor.
    /// </summary>
    public sealed class LevelBrowserView : IDisposable
    {
        // THREE MARKS, AND EACH IS A PICTURE RATHER THAN A WORD OR A CHARACTER. A mark rather than
        // a word because the cell is 180px wide in grid layout and because none of the three needs
        // translating; a picture rather than a glyph because the two that used to be glyphs were a
        // padlock emoji and a check mark, drawn by whatever font the platform resolves for them -
        // which is a different weight on every device, and colour emoji on some of them.
        //
        // The classes are named here and drawn in LevelBrowserStyle.uss: SearchCell takes a USS
        // class and never learns what any of them look like, which is what keeps the shared cell
        // free of this browser's own iconography.

        /// <summary> Metadata is never encrypted, so a protected level's card is complete either
        /// way - this only says which one will ask for something. </summary>
        private const string LockedIconClass = "browser-facet--locked";

        // A CLEARED LEVEL SHOWS A MARK RATHER THAN "100.0%", because the two are not the same claim:
        // a run can reach the last frame of a level it did not survive, and only one of those is
        // finishing it.
        private const string ClearedIconClass = "browser-facet--cleared";

        // AND A LEVEL A BOT FINISHED IS A THIRD ANSWER, not the same one. The game's whole promise
        // about bots is that one cannot cheat - it produces the same AvatarInput a player does - so
        // a bot clear is a real clear and the card says the level was finished. What it does not do
        // is claim the player finished it. See LevelProgressBadge.ClearedUnassisted for what is
        // actually being read, and for the one case it can get wrong.
        private const string BotClearedIconClass = "browser-facet--bot";

        // EVERY SOURCE HAS A GROUND OF ITS OWN, in both hosts. It used to be one read-only tint the
        // editor alone asked for; the source is the fact behind it (a builtin or a Workshop level is
        // exactly what opens as a copy there), and on the menu it is still worth reading at a glance
        // where a card came from. The source id completes the class, so a source with no rule in
        // LevelBrowserStyle.uss - the player's own - keeps the plain plate.

        /// <summary> Prefix of the per-source tint class; the source id completes it. </summary>
        private const string SourceCellClassPrefix = "browser-cell--source-";

        private const string ReversedClass = "browser-reverse--on";

        private const string BrowserKeyPrefix = "root_level-browser_";
        private const string SortKeyPrefix = "root_level-browser_sort";

        private const string SourceKeyPrefix = "root_level-source_";

        // The source ANSWERED and did not name this level, versus the source could not be asked at
        // all - see LevelSourceConfidence for why those may never share a word.
        private const string NotListedKey = "root_level-entry_not-listed";
        private const string UnverifiedKey = "root_level-entry_unverified";
        private const string NewerVersionKey = "root_level-entry_newer-version";
        private const string NewerFileKey = "root_level-entry_newer-file";

        // LONG ENOUGH TO SKIP THE KEYS OF A WORD BEING TYPED, short enough that the list still reads as
        // answering the field. Emptying the field is not delayed: that is one press asking for the
        // whole list back.
        private const long SearchDebounceMs = 150;

        /// <summary> Search tiers: where a query hit decides how high the level ranks. </summary>
        private const int TierTitle = 0;

        private const int TierAuthor = 1;
        private const int TierTag = 2;

        private readonly ILocalizedText _text;
        private readonly LocalizationService _localization;
        private readonly LevelFilter _filter;
        private readonly LevelFiltersView _filters;

        private readonly VisualElement _root;
        private readonly TextField _search;
        private readonly Button _refreshButton;
        private readonly VisualElement _sourceChips;
        private readonly Button _layoutToggle;
        private readonly Button _sortButton;
        private readonly Button _reverseButton;
        private readonly Button _filtersButton;
        private readonly Button _resetButton;
        private readonly Label _count;
        private readonly ScrollView _grid;
        private readonly Label _empty;
        private readonly Button _emptyReset;

        private readonly List<SearchCell> _cells = new();
        private readonly List<LevelMetaInfo> _results = new();
        private readonly List<Row> _rows = new();

        private readonly Dictionary<string, Button> _sourceButtons = new();
        private readonly Subject<LevelMetaInfo> _chosen = new();
        private readonly Subject<LevelMetaInfo> _deleteRequested = new();

        private readonly List<IDisposable> _cellGestures = new();
        private readonly List<ContextMenuItem> _menuItems = new(2);

        // What the Filters window is told about the list, gathered on every rebuild: one spelling per
        // tag, and the longest length a card would print.
        private readonly Dictionary<string, string> _presentTags = new(StringComparer.OrdinalIgnoreCase);
        private readonly List<string> _contextTags = new();
        private int _maxKnownSeconds;

        private readonly ContextMenuView _menu;
        private readonly float _longPressDelay;
        private readonly float _longPressMoveThreshold;

        // A HOLD DOES NOT CONSUME THE PRESS - LongPressGesture's own header says so, and in the
        // hierarchy that is the point. Here it is not: the click that follows would open the very
        // level whose menu just appeared. So the hold marks the next click as spent, and a fresh
        // pointer-down clears the mark, which is what keeps a hold that wandered off the card from
        // swallowing somebody else's click later.
        private bool _swallowNextClick;

        // Answered by the HOST, because what makes a level deletable is not the same question in the
        // two of them: the menu asks only whether the level is writable, the editor also refuses the
        // level it currently has open. Absent means nothing is deletable, which is the safe default
        // for a host that forgot to say.
        private Func<LevelMetaInfo, bool> _canDelete;

        private SearchCellLayout _layout = SearchCellLayout.Grid;

        // ONE REBUILD PER FRAME, HOWEVER MANY ASKED. A scan publishes its levels one at a time, the
        // cover pass repaints once per cover, and the statistics prefetch announces every level it
        // read - three streams of one event per level, each of which used to re-filter, re-sort and
        // rebind the whole list. Refresh only records what to draw from; the scheduler item is the
        // dirty flag, and the list it reads is the host's live one.
        private IReadOnlyList<LevelMetaInfo> _levels;
        private IVisualElementScheduledItem _rebuild;
        private IVisualElementScheduledItem _searchDebounce;

        // Held from the last Refresh so a CELL can say which source it came from, not only the chip
        // row that let it through. A row is what a player reads before deciding to press it, and on
        // a list showing two sources at once "can I edit this" is decided by exactly this fact.
        private Func<LevelMetaInfo, string> _sourceOf;
        private Func<LevelMetaInfo, LevelSourceConfidence> _confidenceOf;

        // OPTIONAL, AND THE ABSENCE OF IT IS THE FEATURE. Both the menu and the editor host this one
        // browser; only the menu hands it a progress source. With none, no badge is drawn and no
        // statistics file is opened at all - which is what "the editor lists levels without loading
        // anything about them" means in practice, expressed as a call that is not made rather than
        // as a flag somebody has to remember to set.
        private ILevelProgressSource _progress;

        /// <summary> One listed level, with everything the comparator and the cell read resolved once
        /// per rebuild rather than once per comparison. </summary>
        private readonly struct Row
        {
            public readonly SearchMatch Match;
            public readonly int Tier;
            public readonly string Title;
            public readonly float Progress;
            public readonly LevelMetaInfo Info;

            public Row(SearchMatch match, int tier, string title, float progress, LevelMetaInfo info)
            {
                Match = match;
                Tier = tier;
                Title = title;
                Progress = progress;
                Info = info;
            }
        }

        public LevelBrowserView(VisualElement root, ILocalizedText text, LocalizationService localization,
            ContextMenuView menu, LevelFilter filter, LevelFiltersView filters,
            float longPressDelay, float longPressMoveThreshold)
        {
            _menu = menu;
            _filter = filter ?? new LevelFilter();
            _filters = filters;
            _longPressDelay = longPressDelay;
            _longPressMoveThreshold = longPressMoveThreshold;

            // THE ELEMENT THAT CARRIES `browser`, NOT THE ONE HANDED IN. Both hosts instance the
            // template with `<ui:Instance>`, so what a host resolves by name is the TemplateContainer
            // and the browser proper is its child. Writing `browser--grid` onto the container left
            // the inner element's authored `browser--list` in place, and both then matched the
            // content-container rule at the same specificity - so the LATER rule in the sheet won
            // and the grid was laid out as a column no matter which way the toggle was pointing.
            _root = root.Q<VisualElement>(className: "browser") ?? root;
            _text = text;
            _localization = localization;

            _search = root.Q<TextField>("browser-search");
            _sourceChips = root.Q<VisualElement>("browser-sources");
            _layoutToggle = root.Q<Button>("browser-layout");
            _sortButton = root.Q<Button>("browser-sort");
            _reverseButton = root.Q<Button>("browser-reverse");
            _filtersButton = root.Q<Button>("browser-filters-open");
            _resetButton = root.Q<Button>("browser-reset");
            _count = root.Q<Label>("browser-count");
            _refreshButton = root.Q<Button>("browser-refresh");
            _grid = root.Q<ScrollView>("browser-results");
            _empty = root.Q<Label>("browser-empty");
            _emptyReset = root.Q<Button>("browser-empty-reset");
            LeadingSlot = root.Q<VisualElement>("browser-leading");

            // On the results container rather than per cell, and in the capture phase, so it runs
            // before the hold on the cell underneath arms itself.
            _grid?.RegisterCallback<PointerDownEvent>(OnCellPointerDown, TrickleDown.TrickleDown);
        }

        /// <summary> An empty cell at the head of the search row, for whatever the HOST wants to sit
        /// beside the field - the menu moves its Back button in here so the two share one line. It
        /// stays empty in the editor, where the panel already has its own navigation, and an empty
        /// element in a row takes no width. </summary>
        public VisualElement LeadingSlot { get; }

        /// <summary> Raised when a row is chosen. What that means is the host's decision. </summary>
        public IObservable<LevelMetaInfo> Chosen => _chosen;

        /// <summary> Raised when the card's menu asked for this level to be deleted. Confirming it
        /// and carrying it out is the host's, exactly as opening a row is. </summary>
        public IObservable<LevelMetaInfo> DeleteRequested => _deleteRequested;

        /// <summary> Whether a given level offers Delete as an action rather than as a greyed row.
        /// Without one, nothing is deletable. </summary>
        public void SetDeletePolicy(Func<LevelMetaInfo, bool> canDelete) => _canDelete = canDelete;

        // The menu belongs to the PANEL, not to this view, so it outlives the screen that opened it -
        // which is exactly what makes this necessary: leaving one standing would drop a menu of level
        // actions over whatever comes next. Every host calls it when it hides. The Filters window is
        // the panel's too, and goes for the same reason.

        /// <summary> Closes the card menu and the Filters window if either is open. </summary>
        public void CloseMenu()
        {
            _menu?.Hide();
            if (_filters != null && _filters.IsOpenFor(_filter)) _filters.Close();
        }

        /// <summary> The layout the results are drawn in. </summary>
        public SearchCellLayout Layout => _layout;

        public void Dispose()
        {
            // The gestures hold callbacks on elements this view built, so they go with it. The menu
            // does not: it belongs to the panel and outlives every screen - which is also why it is
            // closed here rather than left standing over whatever comes next.
            foreach (var gesture in _cellGestures) gesture.Dispose();
            _cellGestures.Clear();
            CloseMenu();

            _rebuild?.Pause();
            _searchDebounce?.Pause();

            _chosen.OnCompleted();
            _chosen.Dispose();
            _deleteRequested.OnCompleted();
            _deleteRequested.Dispose();
        }

        /// <summary> Wires the controls. Call once, from the host's own Initialize. </summary>
        public IDisposable Register(IReadOnlyList<string> sourceIds)
        {
            var disposables = new CompositeDisposable(8);

            // The filter outlives this view, so the field opens on what was typed last time.
            _search.SetValueWithoutNotify(_filter.Query);
            _search.SubscribeCallbackValue(OnSearchChanged).AddTo(disposables);
            _layoutToggle.SubscribeCallback<ClickEvent>(_ => ToggleLayout()).AddTo(disposables);

            if (_sortButton != null)
            {
                _sortButton.SubscribeCallback<ClickEvent>(_ => OpenSortMenu()).AddTo(disposables);
                RefreshSortButton();
            }

            _reverseButton?.SubscribeCallback<ClickEvent>(_ => ToggleReversed()).AddTo(disposables);
            _filtersButton?.SubscribeCallback<ClickEvent>(_ => OpenFilters()).AddTo(disposables);
            _resetButton?.SubscribeCallback<ClickEvent>(_ => ResetFilters()).AddTo(disposables);
            _emptyReset?.SubscribeCallback<ClickEvent>(_ => ResetFilters()).AddTo(disposables);

            if (_refreshButton != null)
                _refreshButton.SubscribeCallback<ClickEvent>(_ => RescanRequested?.Invoke())
                    .AddTo(disposables);

            BuildSourceChips(sourceIds);
            RefreshBar(0, 0);

            // Every label this view writes itself - the source chips, the sort button, the bar, and
            // the cells' source tag, confidence word and resolved level name - was read once from the
            // table, so a language switch has to rewrite them; the uxml's bound strings follow on
            // their own.
            _text.LanguageChanged.Subscribe(_ => OnLanguageChanged()).AddTo(disposables);

            return disposables;
        }

        private void OnLanguageChanged()
        {
            foreach (var pair in _sourceButtons)
                pair.Value.text = _text.GetOr(SourceKeyPrefix + pair.Key, pair.Key);

            RefreshSortButton();
            RefreshNow();
        }

        /// <summary> Redraws from the given levels, applying the current query and filters. The
        /// redraw itself runs once on the next frame, however many times this is called before it.
        /// </summary>
        public void Refresh(IReadOnlyList<LevelMetaInfo> levels, Func<LevelMetaInfo, string> sourceOf,
            Func<LevelMetaInfo, LevelSourceConfidence> confidenceOf = null)
        {
            _levels = levels;
            _sourceOf = sourceOf;
            _confidenceOf = confidenceOf;
            ScheduleRebuild();
        }

        /// <summary> Redraws now, from what the last Refresh handed in. </summary>
        public void RefreshNow()
        {
            _rebuild?.Pause();
            Rebuild();
        }

        private void ScheduleRebuild()
        {
            if (_rebuild == null) _rebuild = _root.schedule.Execute(Rebuild);
            else _rebuild.ExecuteLater(0);
        }

        private void Rebuild()
        {
            _results.Clear();
            _rows.Clear();
            _presentTags.Clear();
            _maxKnownSeconds = 0;

            var levels = _levels;
            if (levels == null)
            {
                Draw();
                return;
            }

            var now = DateTime.UtcNow;
            var hasProgress = _progress != null;
            var total = 0;

            foreach (var info in levels)
            {
                if (!info.IsValid()) continue;

                total++;
                CollectContext(info);

                var facts = LevelFacts.Of(info, _sourceOf?.Invoke(info), _progress);
                if (!LevelFilterMath.Matches(_filter, facts, hasProgress, now)) continue;

                var title = _localization.Resolve(info.Meta.LevelName);
                if (!TryMatchQuery(info, title, out var match, out var tier)) continue;

                var progress = facts.HasBadge ? facts.Badge.BestProgress : -1f;
                _rows.Add(new Row(match, tier, title, progress, info));
            }

            _rows.Sort(Compare);

            foreach (var row in _rows) _results.Add(row.Info);

            _contextTags.Clear();
            _contextTags.AddRange(_presentTags.Values);
            _contextTags.Sort(StringComparer.CurrentCultureIgnoreCase);

            Draw();
            RefreshBar(_rows.Count, total);

            if (_filters != null && _filters.IsOpenFor(_filter)) _filters.SetResultCount(_rows.Count);
        }

        private void CollectContext(in LevelMetaInfo info)
        {
            if (info.NewerFile) return;

            var tags = info.Meta.LevelTags;
            if (tags != null)
                foreach (var tag in tags)
                    if (!string.IsNullOrWhiteSpace(tag) && !_presentTags.ContainsKey(tag))
                        _presentTags.Add(tag, tag);

            var duration = info.Meta.LevelDuration;
            if (LevelFilterMath.IsKnownDuration(duration))
                _maxKnownSeconds = Math.Max(_maxKnownSeconds, (int)Math.Ceiling(duration));
        }

        // THREE FIELDS, RANKED IN THAT ORDER: the title, then an author, then a tag. Each is matched
        // with the SAME matcher, so "vrtkr" finds "vertoker" in a name exactly as it would in a title
        // - a second, weaker rule for the second field would make the same query behave differently
        // depending on where it hit. The tier is what keeps a weaker field below a stronger one, and
        // the score still ranks hits within a tier. The highlight lands on the title only, since that
        // is the only string a cell draws the match into.
        private bool TryMatchQuery(in LevelMetaInfo info, string title, out SearchMatch match, out int tier)
        {
            tier = TierTitle;
            match = default;

            var query = _filter.Query;
            if (string.IsNullOrEmpty(query)) return true;

            if (SearchMatcher.TryMatch(title, query, out match)) return true;

            if (TryMatchAuthor(info, query, out match))
            {
                tier = TierAuthor;
                return true;
            }

            if (TryMatchTag(info, query, out match))
            {
                tier = TierTag;
                return true;
            }

            return false;
        }

        private bool TryMatchAuthor(in LevelMetaInfo info, string query, out SearchMatch best)
        {
            best = default;
            var found = false;

            var authors = info.Meta.LevelAuthors;
            if (authors == null) return false;

            for (var i = 0; i < authors.Count; i++)
            {
                var name = _localization.Resolve(authors[i]?.Name);
                if (string.IsNullOrEmpty(name)) continue;
                if (!SearchMatcher.TryMatch(name, query, out var match)) continue;

                if (!found || match.Score > best.Score) best = match;
                found = true;
            }

            return found;
        }

        private static bool TryMatchTag(in LevelMetaInfo info, string query, out SearchMatch best)
        {
            best = default;
            var found = false;

            var tags = info.Meta.LevelTags;
            if (tags == null) return false;

            for (var i = 0; i < tags.Count; i++)
            {
                if (string.IsNullOrEmpty(tags[i])) continue;
                if (!SearchMatcher.TryMatch(tags[i], query, out var match)) continue;

                if (!found || match.Score > best.Score) best = match;
                found = true;
            }

            return found;
        }

        private void Draw()
        {
            EnsureCells(_rows.Count);

            for (var i = 0; i < _cells.Count; i++)
            {
                var cell = _cells[i];
                if (i >= _rows.Count)
                {
                    cell.style.display = DisplayStyle.None;
                    cell.ClearCell();
                    continue;
                }

                cell.style.display = DisplayStyle.Flex;
                Bind(cell, _rows[i]);
            }

            _empty.style.display = _rows.Count == 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void Bind(SearchCell cell, in Row row)
        {
            var info = row.Info;
            cell.SetLayout(_layout);

            // Set on every bind, both ways: cells are pooled and rebound to other levels.
            ApplySourceClass(cell, info);

            // NOTHING OF A NEWER LEVEL WAS READ, so nothing of it is drawn: its id - the folder's name -
            // and a line saying why. In BOTH layouts, since that line is the whole of what it can say.
            if (info.NewerFile)
            {
                BindNewerFile(cell, info);
                return;
            }

            // Only a title hit marks characters: an author or tag hit matched a different string.
            cell.SetTitle(Flatten(row.Title), row.Tier == TierTitle ? row.Match.Ranges : default);

            // The description is the subtitle in a list and nothing in a grid: a 270px cell cannot
            // show a sentence, and a truncated one reads as damage rather than as a summary. In a
            // list it is one line ending in an ellipsis - the width decides how much of it fits.
            cell.SetSubtitle(_layout == SearchCellLayout.List
                ? Flatten(_localization.Resolve(info.Meta.LevelDescription))
                : null);

            cell.SetTag(DescribeSource(info));

            // LENGTH AND RATING SHARE THE TYPE SLOT, in that order: both are one short token, both
            // answer "what am I about to start", and a cell 180px wide in grid layout has room for
            // one line of them rather than two. Either may be absent - an unrated level, or one
            // whose metadata predates the duration field - and the separator goes with it.
            var rating = info.Meta.LevelAgeRating;
            cell.SetType(Join(FormatDuration(info.Meta.LevelDuration),
                rating == AgeRating.Unrated ? null : LicensingDisplayUtils.GetAgeRatingLabel(rating)));

            cell.SetBadge(DescribeConfidence(info));
            cell.SetBadgeIcon(info.LevelProtected ? LockedIconClass : null);

            // The action slot, which this browser has never used otherwise - the lock already owns
            // the badge, and a percentage belongs on the far side of the row rather than stacked
            // with it. A level nobody has played draws nothing at all, since a row of zeroes reads
            // as a level that was played badly rather than as one never opened.
            ApplyProgress(cell, info);

            cell.Preview.SetImage(info.Logo);
        }

        private void BindNewerFile(SearchCell cell, in LevelMetaInfo info)
        {
            cell.SetTitle(info.LevelDirectory?.Name ?? string.Empty, default);
            cell.SetSubtitle(_text.GetOr(NewerFileKey, "This level is from a newer version of the game"));
            cell.SetTag(DescribeSource(info));
            cell.SetType(null);
            cell.SetBadge(_text.GetOr(NewerVersionKey, "Newer version"));
            cell.SetBadgeIcon(null);
            ApplyProgress(cell, info);
            cell.Preview.SetImage(null);
        }

        // ON AND OFF ARE BOTH MARKED, rather than only the muted half. The shared `.search-filter`
        // class is authored at opacity 0.55 - it looks switched off on its own - so a chip that is
        // actually on has to say so, and the two classes together mean the state can never be read
        // off the absence of a mark.
        private static void ApplyChipState(Button chip, bool on)
        {
            chip.EnableInClassList("browser-filter--on", on);
            chip.EnableInClassList("browser-filter--off", !on);
        }

        // THE BADGE SLOT, WHICH THIS BROWSER HAS NEVER USED. The lock owns the badge ICON and the
        // source name owns the tag, so a level can carry all three at once without any of them
        // moving - and because the grid and list arrangements differ by a USS class rather than by
        // which elements exist, marking it here marks it in both.
        //
        // A CONFIRMED LEVEL DRAWS NOTHING, which is every level from every source but one: a mark on
        // the ordinary case is noise, and the two states worth a word are both exceptional.

        /// <summary> The word a level carries when it is not ordinary: made by a newer build, or from a
        /// source that could not vouch for it. Null - drawing nothing - for everything else. </summary>
        private string DescribeConfidence(in LevelMetaInfo info)
        {
            // FIRST, AND AHEAD OF EVERY CONFIDENCE STATE, because it is the only one that changes
            // what OPENING the level does rather than where it came from. It is answered off the
            // metadata alone - the browser never touches level.json - which is the whole point of
            // the claim living in that file: without it this word could only appear after a
            // thirteen-megabyte read that has already failed.
            if (info.NewerThanThisBuild) return _text.GetOr(NewerVersionKey, "Newer version");

            switch (_confidenceOf?.Invoke(info) ?? LevelSourceConfidence.Confirmed)
            {
                case LevelSourceConfidence.NotListed: return _text.GetOr(NotListedKey, "Not subscribed");
                case LevelSourceConfidence.Unverified: return _text.GetOr(UnverifiedKey, "Offline");
                default: return null;
            }
        }

        /// <summary> The source's own name, as the chip row shows it. Null when unattributed. </summary>
        private string DescribeSource(in LevelMetaInfo info)
        {
            var id = _sourceOf?.Invoke(info);
            return string.IsNullOrEmpty(id) ? null : _text.GetOr(SourceKeyPrefix + id, id);
        }

        /// <summary> Puts the source's tint class on a pooled cell and takes every other one off. </summary>
        private void ApplySourceClass(SearchCell cell, in LevelMetaInfo info)
        {
            var id = _sourceOf?.Invoke(info);
            foreach (var pair in _sourceButtons)
                cell.EnableInClassList(SourceCellClassPrefix + pair.Key, pair.Key == id);
        }

        private static string Join(string left, string right)
        {
            if (string.IsNullOrEmpty(left)) return right;
            if (string.IsNullOrEmpty(right)) return left;

            return left + " · " + right;
        }

        /// <summary> Where the badges come from, or null for a host that shows none. </summary>
        public void SetProgressSource(ILevelProgressSource source) => _progress = source;

        // A MARK OR A NUMBER, NEVER BOTH, and which of the two marks is the whole point of
        // reading the badge rather than the counter: a level the player beat and a level a bot beat
        // are both "cleared" and are not the same card.

        private void ApplyProgress(SearchCell cell, in LevelMetaInfo info)
        {
            if (_progress == null || info.Meta == null
                                  || !_progress.TryGetBadge(info.Meta.LevelId, out var badge))
            {
                cell.SetActionLabel(null);
                cell.SetActionIcon(null);
                return;
            }

            if (badge.Cleared)
            {
                cell.SetActionLabel(null);
                cell.SetActionIcon(badge.ClearedByBotOnly ? BotClearedIconClass : ClearedIconClass);
                return;
            }

            cell.SetActionIcon(null);
            cell.SetActionLabel(StatisticsMath.FormatProgress(badge.BestProgress));
        }

        private void EnsureCells(int count)
        {
            // Pooled across refreshes for the reason the shape picker's grid pools: rebuilding the
            // element tree on every keystroke is hundreds of trees a second on a folder of levels.
            while (_cells.Count < count)
            {
                var cell = new SearchCell();
                var index = _cells.Count;

                // Progress, length and source belong to the LEVEL, so they read at the end of its
                // name rather than scattered down the row - see SearchCell.PinFactsToTitle.
                cell.PinFactsToTitle(true);

                cell.RegisterCallback<ClickEvent>(e => OnCellClicked(index, e));

                // ONE PAIR PER POOLED CELL, registered here and never per bind - a cell is rebound on
                // every keystroke, and gestures added per bind would pile up on it for the session.
                // Both open the same menu, which is the rule the editor already settled on: a hold
                // works on every pointer, and a right click is the fast way in on a desktop.
                if (_menu != null)
                {
                    _cellGestures.Add(new LongPressGesture(cell, _longPressDelay,
                        _longPressMoveThreshold, position => OnCellHeld(index, position)));

                    _cellGestures.Add(new SecondaryPressGesture(cell, _longPressMoveThreshold,
                        e => OpenCellMenu(index, e.position)));
                }

                _cells.Add(cell);
                _grid.Add(cell);
            }
        }

        // A fresh press clears whatever a previous hold left marked: a hold whose finger wandered off
        // the card produces no click at all, and the mark would otherwise be spent by the next
        // unrelated one.
        private void OnCellPointerDown(PointerDownEvent e) => _swallowNextClick = false;

        private void OnCellHeld(int index, Vector2 position)
        {
            _swallowNextClick = true;
            OpenCellMenu(index, position);
        }

        private void OnCellClicked(int index, ClickEvent e)
        {
            if (_swallowNextClick)
            {
                _swallowNextClick = false;
                return;
            }

            // Left button only. The secondary press has its own gesture, and a right click that also
            // opened the level would race the menu it just asked for.
            //
            // A NEGATIVE BUTTON IS NOT A MOUSE BUTTON AT ALL, and it is the one this had to learn
            // about: `UINavigationService` turns a gamepad's submit into a `ClickEvent`, and an
            // event built rather than dispatched from a device carries `button = -1` (the setter is
            // `internal`, so it cannot be filled in). Testing for "not left" rejected it and a pad
            // could focus a level card but never open it.
            if (e.button > 0) return;

            Choose(index);
        }

        // THE LEVEL IS SNAPSHOTTED HERE, not read again when a row is pressed. `_results` is rebuilt
        // and re-sorted on every rebuild, and a scan can trigger several of those while a menu sits
        // open. An index resolved late would act on whatever had moved into that slot.
        private void OpenCellMenu(int index, Vector2 panelPosition)
        {
            if (_menu == null) return;
            if (index < 0 || index >= _results.Count) return;

            var info = _results[index];
            var canDelete = _canDelete != null && _canDelete(info);

            LevelCardMenuItems.Build(_menuItems, _text, canDelete,
                () => _chosen.OnNext(info),
                () => _deleteRequested.OnNext(info));

            var anchor = new float2(panelPosition.x, panelPosition.y);
            _menu.Open(new ContextMenuAnchor(anchor, anchor), _menuItems);
        }

        private void Choose(int index)
        {
            if (index < 0 || index >= _results.Count) return;
            _chosen.OnNext(_results[index]);
        }

        // ONE LINE, ON THE WAY TO THE SCREEN AND NOWHERE ELSE. A name and a description are the
        // author's own text and may carry newlines and tabs; `white-space: nowrap` stops UI Toolkit
        // from WRAPPING a line but still honours a break that is really in the string, so a
        // three-line description made a three-line row, the list grew by however much the author
        // typed, and the ellipsis never appeared because nothing had overflowed horizontally.
        //
        // LENGTH-PRESERVING, one character in for one out, which is a requirement rather than a
        // detail: SearchMatcher scored the ORIGINAL string and SearchHighlight marks the matched
        // characters by index into it, so collapsing runs of whitespace here would move the marks
        // onto the wrong letters. Nothing is trimmed by count either - the cell's width decides how
        // much shows, and says so with an ellipsis; the level screen shows the text as written.
        //
        // Allocates only when there is something to flatten, which for most levels is never.

        /// <summary> The same string with every line break and tab turned into a space, so a cell
        /// draws it on one line. </summary>
        public static string Flatten(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;

            char[] buffer = null;
            for (var i = 0; i < text.Length; i++)
            {
                var c = text[i];
                if (c != '\n' && c != '\r' && c != '\t') continue;

                buffer ??= text.ToCharArray();
                buffer[i] = ' ';
            }

            return buffer == null ? text : new string(buffer);
        }

        // HOW LONG THE LEVEL RUNS, as the clock a player reads rather than as a bucket they have to
        // learn. Three coarse buckets used to be a FILTER here and are gone: "short" and "long" are
        // relative to a library nobody has the same copy of, and the number itself is both shorter
        // to read and exact. The Filters window takes two absolute bounds for the same reason.
        //
        // FLOORED, never rounded: a level of 119.9 seconds reads 1:59, and showing 2:00 for a level
        // that ends before it would be wrong in the one direction a player notices. Hours appear
        // only when there are any.
        //
        // THE UPPER BOUND IS NOT DEFENSIVE TIDYING, it is the difference between "unknown" and a
        // negative clock. A float past int.MaxValue lands on int.MinValue when cast, and the two
        // divisions then print "-35791394:-08" - which is what a builtin level's metadata showed
        // after a field was removed from LevelMeta and its blob read one member out of step. Junk
        // reads as "no length" like every other unknown here, because a wrong number is the one
        // thing a card must not state confidently. The bound is LevelFilterMath's, so the filter and
        // the card agree on which lengths exist.

        /// <summary> A level's length as m:ss, or h:mm:ss past an hour. Null when unknown. </summary>
        public static string FormatDuration(float seconds)
        {
            if (!LevelFilterMath.IsKnownDuration(seconds)) return null;

            var total = (int)Math.Floor(seconds);
            var minutes = total / 60;
            var remainder = total % 60;

            if (minutes < 60)
                return minutes.ToString(CultureInfo.InvariantCulture) + ":" +
                       remainder.ToString("00", CultureInfo.InvariantCulture);

            var hours = minutes / 60;
            return hours.ToString(CultureInfo.InvariantCulture) + ":" +
                   (minutes % 60).ToString("00", CultureInfo.InvariantCulture) + ":" +
                   remainder.ToString("00", CultureInfo.InvariantCulture);
        }

        private void OnSearchChanged(ChangeEvent<string> e)
        {
            _filter.Query = e.newValue ?? string.Empty;

            if (_filter.Query.Length == 0)
            {
                _searchDebounce?.Pause();
                RefreshRequested?.Invoke();
                return;
            }

            if (_searchDebounce == null)
                _searchDebounce = _root.schedule.Execute(() => RefreshRequested?.Invoke())
                    .StartingIn(SearchDebounceMs);
            else _searchDebounce.ExecuteLater(SearchDebounceMs);
        }

        /// <summary> Raised when the query or a filter moved and the host should call Refresh. The
        /// view does not hold the level list itself - the cache that owns it does. </summary>
        public event Action RefreshRequested;

        // TWO EVENTS, AND THE DIFFERENCE IS WHAT THEY COST. RefreshRequested is a redraw of levels
        // already in hand; this one sends the host back to its level sources, which walks folders and
        // reads a metadata file per level. Folding them together would rescan the disk while somebody
        // types.

        /// <summary> Raised by the Scan again button. The host owns what a rescan means - the cache
        /// it has to drop first, and the sources it walks - so this view only asks for one. </summary>
        public event Action RescanRequested;

        // ORDERING IS ONE COMPARATOR RATHER THAN FIVE SORTS, because every order but Relevance
        // still has to break its own ties, and the title is what breaks all of them - so the
        // fallback is written once. Relevance ranks by where the query hit first (title, author,
        // tag - see TryMatchQuery), then by score, then by title, which makes an empty query
        // alphabetical for free.
        //
        // THE SCORE IS IGNORED BY THE OTHER FOUR ON PURPOSE. A player who asked for the longest
        // levels wants that list, not that list nudged around by how well each name matched what
        // they typed - the query is a filter at that point, not a ranking. That is the whole cost
        // of Recent being the default (see LevelSort): an empty field opens on the levels last
        // worked on, and a typed one narrows that list instead of re-ranking it.
        //
        // REVERSED TURNS THE ORDER'S OWN KEY AROUND AND NOTHING ELSE. Relevance has no direction to
        // turn, a level of unknown length stays last whichever way lengths run (the player asked
        // about lengths, and those levels have none), and the title tie-break keeps reading A to Z.
        // Every key is read from the row, resolved once per rebuild.
        private int Compare(Row a, Row b)
        {
            var direction = _filter.Reversed ? -1 : 1;

            switch (_filter.Sort)
            {
                case LevelSort.Duration:
                {
                    var leftKnown = LevelFilterMath.IsKnownDuration(a.Info.Meta.LevelDuration);
                    var rightKnown = LevelFilterMath.IsKnownDuration(b.Info.Meta.LevelDuration);
                    if (leftKnown != rightKnown) return leftKnown ? -1 : 1;

                    if (leftKnown)
                    {
                        var byDuration = a.Info.Meta.LevelDuration.CompareTo(b.Info.Meta.LevelDuration);
                        if (byDuration != 0) return byDuration * direction;
                    }

                    break;
                }
                case LevelSort.Progress:
                {
                    var byProgress = b.Progress.CompareTo(a.Progress);
                    if (byProgress != 0) return byProgress * direction;
                    break;
                }
                case LevelSort.Relevance:
                {
                    var byTier = a.Tier.CompareTo(b.Tier);
                    if (byTier != 0) return byTier;

                    var byScore = b.Match.Score.CompareTo(a.Match.Score);
                    if (byScore != 0) return byScore;
                    break;
                }
                case LevelSort.Recent:
                {
                    // Newest first, and a level the game ships carries the default date - which is
                    // MinValue, so it lands at the bottom on its own with no special case here.
                    var byModified = b.Info.ModifiedUtc.CompareTo(a.Info.ModifiedUtc);
                    if (byModified != 0) return byModified * direction;
                    break;
                }
                case LevelSort.Title:
                    return string.CompareOrdinal(a.Title, b.Title) * direction;
            }

            return string.CompareOrdinal(a.Title, b.Title);
        }

        // THE MENU RATHER THAN A CYCLING BUTTON, unlike the layout toggle beside it. Two states are
        // a toggle; five are a list, and one of the five is only sometimes there - the editor hands
        // this browser no progress source, so ordering by progress is an option it cannot answer.
        private void OpenSortMenu()
        {
            _menuItems.Clear();
            AddSortItem(LevelSort.Recent);
            AddSortItem(LevelSort.Relevance);
            AddSortItem(LevelSort.Title);
            AddSortItem(LevelSort.Duration);
            if (_progress != null) AddSortItem(LevelSort.Progress);

            // The BOTTOM-LEFT of the button, so the menu drops out of the control that opened
            // it rather than landing under the pointer - this one is opened by a click, not by
            // the long press a card uses, and a menu that appears somewhere else reads as a
            // different control answering.
            var bounds = _sortButton.worldBound;
            var anchor = new float2(bounds.xMin, bounds.yMax);
            _menu.Open(new ContextMenuAnchor(anchor, anchor), _menuItems);
        }

        // The CURRENT order is disabled rather than marked, which is what a menu of mutually
        // exclusive choices can say with the machinery this project already has: ContextMenuItem
        // carries no checked state, and inventing a glyph for one is what the marks above just
        // stopped doing.
        private void AddSortItem(LevelSort sort)
            => _menuItems.Add(ContextMenuItem.Of(SortLabel(sort), () => SetSort(sort), _filter.Sort != sort));

        private void SetSort(LevelSort sort)
        {
            if (_filter.Sort == sort) return;

            _filter.Sort = sort;
            RefreshSortButton();
            RefreshRequested?.Invoke();
        }

        private void ToggleReversed()
        {
            if (_filter.Sort == LevelSort.Relevance) return;

            _filter.Reversed = !_filter.Reversed;
            RefreshSortButton();
            RefreshRequested?.Invoke();
        }

        // The button says which order is live, so the menu does not have to. A picture alone would
        // leave "sorted by what" answerable only by opening the menu. The direction button beside it
        // shows its arrow the other way round while reversed, and greys out for Best match, which has
        // no direction.
        private void RefreshSortButton()
        {
            if (_sortButton != null)
            {
                _sortButton.text = SortLabel(_filter.Sort);
                _sortButton.tooltip = _text.GetOr(SortKeyPrefix, "Sort");
            }

            if (_reverseButton != null)
            {
                _reverseButton.EnableInClassList(ReversedClass, _filter.Reversed);
                _reverseButton.SetEnabled(_filter.Sort != LevelSort.Relevance);
                _reverseButton.tooltip = _text.GetOr(BrowserKeyPrefix + "reverse", "Reverse order");
            }
        }

        private string SortLabel(LevelSort sort)
        {
            switch (sort)
            {
                case LevelSort.Recent: return _text.GetOr(SortKeyPrefix + "-recent", "Recent");
                case LevelSort.Title: return _text.GetOr(SortKeyPrefix + "-title", "Name");
                case LevelSort.Duration: return _text.GetOr(SortKeyPrefix + "-duration", "Length");
                case LevelSort.Progress: return _text.GetOr(SortKeyPrefix + "-progress", "Progress");
                default: return _text.GetOr(SortKeyPrefix + "-relevance", "Best match");
            }
        }

        private void OpenFilters()
        {
            if (_filters == null) return;

            _menu?.Hide();
            var context = new LevelFiltersContext(_progress != null, _contextTags, _maxKnownSeconds);
            _filters.Open(_filter, context, OnFiltersChanged);
            _filters.SetResultCount(_rows.Count);
        }

        private void OnFiltersChanged()
        {
            RefreshBar(_rows.Count, CountValid());
            RefreshRequested?.Invoke();
        }

        private void ResetFilters()
        {
            _filter.Reset();
            OnFiltersChanged();
        }

        private int CountValid()
        {
            if (_levels == null) return 0;

            var total = 0;
            foreach (var info in _levels)
                if (info.IsValid())
                    total++;
            return total;
        }

        // THE BAR SAYS HOW MUCH IS HIDDEN, which a filter living in a window has to: the count of
        // window groups that are narrowing the list rides on the Filters button, "shown of total"
        // sits after the sources, and Reset appears only while there is something to reset. The empty
        // line says which kind of empty it is - nothing on disk, or nothing let through.
        private void RefreshBar(int shown, int total)
        {
            var active = _filter.ActiveCount(_progress != null);

            if (_filtersButton != null)
                _filtersButton.text = active == 0
                    ? _text.GetOr(BrowserKeyPrefix + "filters", "Filters")
                    : _text.Get(BrowserKeyPrefix + "filters-count", active);

            if (_resetButton != null)
            {
                _resetButton.text = _text.GetOr(BrowserKeyPrefix + "reset", "Reset filters");
                _resetButton.style.display = active > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            }

            if (_emptyReset != null)
            {
                _emptyReset.text = _text.GetOr(BrowserKeyPrefix + "reset", "Reset filters");
                _emptyReset.style.display = active > 0 && shown == 0 ? DisplayStyle.Flex : DisplayStyle.None;
            }

            if (_count != null) _count.text = _text.Get(BrowserKeyPrefix + "count", shown, total);

            _empty.text = active > 0
                ? _text.GetOr(BrowserKeyPrefix + "empty-filtered", "Nothing matches these filters")
                : _text.GetOr(BrowserKeyPrefix + "empty", "Nothing matches");

            RefreshSortButton();
        }

        // THE SETTING IS WHERE A BROWSER STARTS, NOT A LOCK. It is applied the first time and again
        // only when the SETTING moved since, so a layout the player toggled survives closing and
        // reopening the screen, while a new choice in Settings takes effect on the next opening.
        private SearchCellLayout? _appliedDefault;

        /// <summary> Applies the layout the settings ask this browser to open on. Call from the host's
        /// ShowImpl. </summary>
        public void ApplyDefaultLayout(LevelBrowserLayout setting)
        {
            var layout = setting == LevelBrowserLayout.List ? SearchCellLayout.List : SearchCellLayout.Grid;
            if (_appliedDefault == layout) return;

            _appliedDefault = layout;
            SetLayout(layout);
        }

        private void ToggleLayout()
            => SetLayout(_layout == SearchCellLayout.Grid ? SearchCellLayout.List : SearchCellLayout.Grid);

        private void SetLayout(SearchCellLayout layout)
        {
            if (_layout == layout) return;

            _layout = layout;
            _root.EnableInClassList("browser--grid", layout == SearchCellLayout.Grid);
            _root.EnableInClassList("browser--list", layout == SearchCellLayout.List);

            RefreshRequested?.Invoke();
        }

        // A chip per source that actually exists, and none at all when there is only one - the same
        // rule SearchFilterBar keeps, and the reason a single-source build shows no filter row rather
        // than one chip that can only be on.
        //
        // EVERY SOURCE STARTS ON. It used to be the player's own alone, on the grounds that opening
        // on everything mixes the levels somebody made with the ones the game shipped - true, and
        // the wrong trade: a level that is present and not listed reads as a level that is GONE, and
        // the chip explaining why is the one thing a player looking for a missing level does not
        // think to press. Narrowing to one source is the press now, which is the direction that
        // fails safely - a list too long says what it holds, a list too short says nothing.
        //
        // WHAT WAS MUTED IS KEPT across screens, since the filter outlives this view - pruned to the
        // sources this build actually has, and dropped entirely if that would leave nothing listed.
        private void BuildSourceChips(IReadOnlyList<string> sourceIds)
        {
            _sourceChips.Clear();
            _sourceButtons.Clear();

            // SHOWN FOR ONE SOURCE TOO, unlike the editor's own filter bars. Their rule - hide a
            // group of fewer than two chips - is right for a filter that only ever narrows a list
            // somebody is already looking at. Here the chip is also the ANSWER to "where do these
            // levels come from", and a build that ships levels has two sources whether or not both
            // are switched on, so hiding the row left the browser unable to say what it was showing.
            if (sourceIds == null || sourceIds.Count == 0)
            {
                // A browser with no sources lists nothing and can say nothing about what it lists,
                // so this is a broken composition rather than an empty folder - and it is worth one
                // line, because the two look identical on screen.
                BHLogger.LogWarning<LevelBrowserView>(
                    "The level browser was given no sources, so it can draw no source filters");

                _filter.MutedSources.Clear();
                _sourceChips.style.display = DisplayStyle.None;
                return;
            }

            var known = new HashSet<string>(sourceIds);
            _filter.MutedSources.RemoveWhere(id => !known.Contains(id));
            if (_filter.MutedSources.Count >= known.Count) _filter.MutedSources.Clear();

            _sourceChips.style.display = DisplayStyle.Flex;

            foreach (var id in sourceIds)
            {
                var chip = new Button { text = _text.GetOr(SourceKeyPrefix + id, id) };
                chip.AddToClassList("search-filter");
                chip.AddToClassList("browser-source");

                var captured = id;
                chip.clicked += () => ToggleSource(captured);

                _sourceButtons[id] = chip;
                _sourceChips.Add(chip);
            }

            foreach (var pair in _sourceButtons)
                ApplyChipState(pair.Value, !_filter.MutedSources.Contains(pair.Key));
        }

        // Two states, not three: a source is listed or it is not. The tag chips in the Filters window
        // are three-state because "must have" and "must not have" are different questions there; a
        // source is one question.
        private void ToggleSource(string id)
        {
            var muted = _filter.MutedSources;
            if (!muted.Remove(id)) muted.Add(id);

            // Muting the last one would show nothing at all, which reads as a broken browser rather
            // than as a filter - so the last live chip refuses to switch off.
            if (muted.Count >= _sourceButtons.Count) muted.Remove(id);

            foreach (var pair in _sourceButtons)
                ApplyChipState(pair.Value, !muted.Contains(pair.Key));

            RefreshRequested?.Invoke();
        }
    }
}