using System;
using System.Collections.Generic;
using System.Linq;
using BH.Core.Models;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models.Enums.Meta;
using BH.Services.Shared.Search.Models;
using BH.Services.Shared.Search.Utils;
using BH.Services.Shared.Search.Views;
using BH.Services.Shared.Statistics;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using UniRx;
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
    // ships to - and SearchFilterBar's own rule that a group of fewer than two chips hides itself
    // then means the row simply does not appear on a build with one source, for free.
    //
    // THE LAYOUT TOGGLE IS THE ONE CONTROL THE EDITOR'S SEARCH DOES NOT HAVE, and levels are the one
    // domain that earns it: a cover is worth seeing, and so is a description, and no single cell
    // shape shows both well. It defaults to the grid in portrait and the list in landscape, since
    // that is where each reads better, and the player can override it either way.

    /// <summary>
    /// The level browser: a search field, source and state filters, and the results as either a grid
    /// of covers or a list of rows. Shared by the menu and the in-game editor.
    /// </summary>
    public sealed class LevelBrowserView : IDisposable
    {
        /// <summary> How long a level runs, coarsely. <see cref="Unknown"/> is a level whose
        /// metadata predates the duration field, and is never hidden by the other three. </summary>
        public enum DurationBucket : byte
        {
            Unknown = 0,
            Short = 1,
            Medium = 2,
            Long = 3,
        }

        /// <summary> A glyph rather than a word: metadata is never encrypted, so a protected level's
        /// card is complete either way and this only says which one will ask for something. </summary>
        private const string LockGlyph = "🔒";

        // A CLEARED LEVEL SHOWS A MARK RATHER THAN "100.0%", because the two are not the same claim:
        // a run can reach the last frame of a level it did not survive, and only one of those is
        // finishing it. Same reasoning as the lock above - a glyph, not a translated word, since it
        // sits in a cell that is 180px wide in grid layout.
        private const string ClearedGlyph = "✓";

        private const string SourceKeyPrefix = "root_level-source_";
        private const string DurationKeyPrefix = "root_level-duration_";

        // The two boundaries between short, medium and long, in seconds. Round numbers a player
        // would recognise rather than percentiles of what happens to be installed - a bucket that
        // moves when a folder gains a level is not a filter anyone can learn.
        private const float ShortSeconds = 120f;
        private const float LongSeconds = 300f;

        private readonly ILocalizedText _text;
        private readonly LocalizationService _localization;

        private readonly VisualElement _root;
        private readonly TextField _search;
        private readonly VisualElement _sourceChips;
        private readonly VisualElement _tagChips;
        private readonly VisualElement _durationChips;
        private readonly Button _layoutToggle;
        private readonly ScrollView _grid;
        private readonly Label _empty;

        private readonly List<SearchCell> _cells = new();
        private readonly List<LevelMetaInfo> _results = new();
        private readonly HashSet<string> _mutedSources = new();
        private readonly HashSet<string> _mutedTags = new();
        private readonly HashSet<DurationBucket> _mutedDurations = new();

        private readonly Dictionary<string, Button> _sourceButtons = new();
        private readonly Dictionary<string, Button> _tagButtons = new();
        private readonly Dictionary<DurationBucket, Button> _durationButtons = new();
        private readonly Subject<LevelMetaInfo> _chosen = new();

        private SearchCellLayout _layout = SearchCellLayout.List;
        private string _query = string.Empty;

        // OPTIONAL, AND THE ABSENCE OF IT IS THE FEATURE. Both the menu and the editor host this one
        // browser; only the menu hands it a progress source. With none, no badge is drawn and no
        // statistics file is opened at all - which is what "the editor lists levels without loading
        // anything about them" means in practice, expressed as a call that is not made rather than
        // as a flag somebody has to remember to set.
        private ILevelProgressSource _progress;

        public LevelBrowserView(VisualElement root, ILocalizedText text, LocalizationService localization)
        {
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
            _grid = root.Q<ScrollView>("browser-results");
            _empty = root.Q<Label>("browser-empty");
            _tagChips = root.Q<VisualElement>("browser-tags");
            _durationChips = root.Q<VisualElement>("browser-durations");
            LeadingSlot = root.Q<VisualElement>("browser-leading");
        }

        /// <summary> An empty cell at the head of the search row, for whatever the HOST wants to sit
        /// beside the field - the menu moves its Back button in here so the two share one line. It
        /// stays empty in the editor, where the panel already has its own navigation, and an empty
        /// element in a row takes no width. </summary>
        public VisualElement LeadingSlot { get; }

        /// <summary> Raised when a row is chosen. What that means is the host's decision. </summary>
        public IObservable<LevelMetaInfo> Chosen => _chosen;

        /// <summary> The layout the results are drawn in. </summary>
        public SearchCellLayout Layout => _layout;

        public void Dispose()
        {
            _chosen.OnCompleted();
            _chosen.Dispose();
        }

        /// <summary> Wires the controls. Call once, from the host's own Initialize. </summary>
        public IDisposable Register(IReadOnlyList<string> sourceIds)
        {
            var disposables = new CompositeDisposable(3);

            _search.SubscribeCallbackValue(OnSearchChanged).AddTo(disposables);
            _layoutToggle.SubscribeCallback<ClickEvent>(_ => ToggleLayout()).AddTo(disposables);

            BuildSourceChips(sourceIds);
            BuildDurationChips();

            return disposables;
        }

        /// <summary> Picks the layout that reads better in this orientation. The player can still
        /// toggle it; this only decides what they see first. </summary>
        public void SetPortrait(bool portrait)
            => SetLayout(portrait ? SearchCellLayout.Grid : SearchCellLayout.List);

        /// <summary> Redraws from the given levels, applying the current query and filters. </summary>
        public void Refresh(IReadOnlyList<LevelMetaInfo> levels, Func<LevelMetaInfo, string> sourceOf)
        {
            _results.Clear();
            BuildTagChips(levels);

            // Ranked exactly as the editor's search ranks: score first, then title, so an empty query
            // is alphabetical and a typed one puts the closest name at the top.
            var matches = new List<(SearchMatch Match, LevelMetaInfo Info)>();
            foreach (var info in levels)
            {
                if (!info.IsValid()) continue;
                if (_mutedSources.Contains(sourceOf(info) ?? string.Empty)) continue;
                if (_mutedDurations.Contains(BucketOf(info.Meta.LevelDuration))) continue;
                if (IsMutedByTags(info)) continue;

                var title = _localization.Resolve(info.Meta.LevelName);
                if (string.IsNullOrEmpty(_query))
                {
                    matches.Add((default, info));
                    continue;
                }

                // The TITLE first, so a title hit always outranks an author hit on the same
                // query - and the highlight lands on the title either way, since that is the only
                // string a cell draws the match into.
                if (SearchMatcher.TryMatch(title, _query, out var match))
                {
                    matches.Add((match, info));
                    continue;
                }

                if (MatchesAuthor(info)) matches.Add((default, info));
            }

            matches.Sort((a, b) =>
            {
                var byScore = b.Match.Score.CompareTo(a.Match.Score);
                if (byScore != 0) return byScore;

                return string.CompareOrdinal(
                    _localization.Resolve(a.Info.Meta.LevelName),
                    _localization.Resolve(b.Info.Meta.LevelName));
            });

            foreach (var m in matches) _results.Add(m.Info);

            Draw(matches);
        }

        private void Draw(List<(SearchMatch Match, LevelMetaInfo Info)> matches)
        {
            EnsureCells(matches.Count);

            for (var i = 0; i < _cells.Count; i++)
            {
                var cell = _cells[i];
                if (i >= matches.Count)
                {
                    cell.style.display = DisplayStyle.None;
                    cell.ClearCell();
                    continue;
                }

                cell.style.display = DisplayStyle.Flex;
                Bind(cell, matches[i].Match, matches[i].Info);
            }

            _empty.style.display = matches.Count == 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void Bind(SearchCell cell, in SearchMatch match, in LevelMetaInfo info)
        {
            cell.SetLayout(_layout);

            var title = _localization.Resolve(info.Meta.LevelName);
            cell.SetTitle(title, match.Ranges);

            // The description is the subtitle in a list and nothing in a grid: a 180px cell cannot
            // show a sentence, and a truncated one reads as damage rather than as a summary.
            cell.SetSubtitle(_layout == SearchCellLayout.List
                ? _localization.Resolve(info.Meta.LevelDescription)
                : null);

            var rating = info.Meta.LevelAgeRating;
            cell.SetType(rating == AgeRating.Unrated
                ? null
                : LicensingDisplayUtils.GetAgeRatingLabel(rating));

            cell.SetBadge(info.LevelProtected ? LockGlyph : null);

            // The action slot, which this browser has never used otherwise - the lock already owns
            // the badge, and a percentage belongs on the far side of the row rather than stacked
            // with it. A level nobody has played draws nothing at all, since a row of zeroes reads
            // as a level that was played badly rather than as one never opened.
            cell.SetActionLabel(DescribeProgress(info));

            cell.Preview.SetImage(info.Logo);
        }

        /// <summary> Where the badges come from, or null for a host that shows none. </summary>
        public void SetProgressSource(ILevelProgressSource source) => _progress = source;

        private string DescribeProgress(in LevelMetaInfo info)
        {
            if (_progress == null || info.Meta == null) return null;
            if (!_progress.TryGetBadge(info.Meta.LevelId, out var badge)) return null;

            return badge.Cleared
                ? ClearedGlyph
                : StatisticsMath.FormatProgress(badge.BestProgress);
        }

        private void EnsureCells(int count)
        {
            // Pooled across refreshes for the reason the shape picker's grid pools: rebuilding the
            // element tree on every keystroke is hundreds of trees a second on a folder of levels.
            while (_cells.Count < count)
            {
                var cell = new SearchCell();
                var index = _cells.Count;

                cell.RegisterCallback<ClickEvent>(_ => Choose(index));
                _cells.Add(cell);
                _grid.Add(cell);
            }
        }

        private void Choose(int index)
        {
            if (index < 0 || index >= _results.Count) return;
            _chosen.OnNext(_results[index]);
        }

        // An author is matched with the SAME matcher the title uses, so "vrtkr" finds "vertoker"
        // exactly as it would find it in a name - a second, weaker rule for the second field
        // would make the same query behave differently depending on where it hit.
        private bool MatchesAuthor(in LevelMetaInfo info)
        {
            var authors = info.Meta.LevelAuthors;
            if (authors == null) return false;

            for (var i = 0; i < authors.Count; i++)
            {
                var name = _localization.Resolve(authors[i]?.Name);
                if (string.IsNullOrEmpty(name)) continue;
                if (SearchMatcher.TryMatch(name, _query, out _)) return true;
            }

            return false;
        }

        // A level is hidden only when EVERY tag it carries is muted. An untagged level is never
        // hidden by a tag filter at all: it makes no claim about itself, and dropping it would
        // mean turning one chip off emptied the browser of everything nobody had labelled.
        private bool IsMutedByTags(in LevelMetaInfo info)
        {
            if (_mutedTags.Count == 0) return false;

            var tags = info.Meta.LevelTags;
            if (tags == null || tags.Count == 0) return false;

            for (var i = 0; i < tags.Count; i++)
            {
                if (!_mutedTags.Contains(tags[i])) return false;
            }

            return true;
        }

        /// <summary> Which bucket a duration falls in. 0 is unknown, never "instant". </summary>
        public static DurationBucket BucketOf(float seconds)
        {
            if (seconds <= 0f) return DurationBucket.Unknown;
            if (seconds < ShortSeconds) return DurationBucket.Short;
            if (seconds <= LongSeconds) return DurationBucket.Medium;
            return DurationBucket.Long;
        }

        private void OnSearchChanged(ChangeEvent<string> e)
        {
            _query = e.newValue ?? string.Empty;
            RefreshRequested?.Invoke();
        }

        /// <summary> Raised when the query or a filter moved and the host should call Refresh. The
        /// view does not hold the level list itself - the cache that owns it does. </summary>
        public event Action RefreshRequested;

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
        private void BuildSourceChips(IReadOnlyList<string> sourceIds)
        {
            _sourceChips.Clear();
            _sourceButtons.Clear();
            _mutedSources.Clear();

            if (sourceIds == null || sourceIds.Count < 2)
            {
                _sourceChips.style.display = DisplayStyle.None;
                return;
            }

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
        }

        // Two states, not three: a source is listed or it is not. The editor's tag chips are
        // three-state because "must have" and "must not have" are different questions there; a
        // source is one question.
        // Rebuilt on every refresh rather than once, because which tags exist is a property of
        // what is currently in the folder - a level installed while the browser is open brings
        // its tags with it. Mutes for tags that went away are dropped with them.
        private void BuildTagChips(IReadOnlyList<LevelMetaInfo> levels)
        {
            var present = new HashSet<string>();
            foreach (var info in levels)
            {
                if (!info.IsValid() || info.Meta.LevelTags == null) continue;
                foreach (var tag in info.Meta.LevelTags)
                {
                    if (!string.IsNullOrWhiteSpace(tag)) present.Add(tag);
                }
            }

            _mutedTags.RemoveWhere(tag => !present.Contains(tag));

            if (present.Count == _tagButtons.Count && _tagButtons.Keys.All(present.Contains)) return;

            _tagChips.Clear();
            _tagButtons.Clear();

            if (present.Count == 0)
            {
                _tagChips.style.display = DisplayStyle.None;
                return;
            }

            _tagChips.style.display = DisplayStyle.Flex;

            var sorted = new List<string>(present);
            sorted.Sort(System.StringComparer.CurrentCultureIgnoreCase);

            foreach (var tag in sorted)
            {
                // The tag itself, never a localization key: a tag is the author's own word and
                // translating it would stop it matching what they typed.
                var chip = new Button { text = tag };
                chip.AddToClassList("search-filter");
                chip.AddToClassList("browser-tag");

                var captured = tag;
                chip.clicked += () => ToggleTag(captured);

                _tagButtons[tag] = chip;
                _tagChips.Add(chip);
            }

            ApplyTagChipStates();
        }

        private void ToggleTag(string tag)
        {
            if (!_mutedTags.Remove(tag)) _mutedTags.Add(tag);

            ApplyTagChipStates();
            RefreshRequested?.Invoke();
        }

        private void ApplyTagChipStates()
        {
            foreach (var pair in _tagButtons)
                pair.Value.EnableInClassList("search-filter--muted", _mutedTags.Contains(pair.Key));
        }

        // Fixed and always shown, unlike the tag row: the four buckets exist whether or not a
        // folder happens to contain one of each, and a chip that appears and disappears as levels
        // are installed is a control nobody can rely on.
        private void BuildDurationChips()
        {
            _durationChips.Clear();
            _durationButtons.Clear();
            _mutedDurations.Clear();

            foreach (DurationBucket bucket in System.Enum.GetValues(typeof(DurationBucket)))
            {
                var key = DurationKeyPrefix + bucket.ToString().ToLowerInvariant();
                var chip = new Button { text = _text.GetOr(key, bucket.ToString()) };
                chip.AddToClassList("search-filter");
                chip.AddToClassList("browser-duration");

                // Unknown is a READOUT, not a control - see ToggleDuration for why it may not be
                // muted. Disabling it says so on screen instead of letting a click do nothing.
                if (bucket == DurationBucket.Unknown)
                {
                    chip.SetEnabled(false);
                }
                else
                {
                    var captured = bucket;
                    chip.clicked += () => ToggleDuration(captured);
                }

                _durationButtons[bucket] = chip;
                _durationChips.Add(chip);
            }
        }

        // Unknown refuses to be muted, and that is the whole reason it is a bucket rather than a
        // silent pass: every level written before LevelMeta carried a duration reads back as
        // unknown, so hiding them would empty a folder nobody has re-saved since.
        private void ToggleDuration(DurationBucket bucket)
        {
            if (bucket == DurationBucket.Unknown) return;

            if (!_mutedDurations.Remove(bucket)) _mutedDurations.Add(bucket);

            foreach (var pair in _durationButtons)
            {
                pair.Value.EnableInClassList("search-filter--muted",
                    _mutedDurations.Contains(pair.Key));
            }

            RefreshRequested?.Invoke();
        }

        private void ToggleSource(string id)
        {
            if (!_mutedSources.Remove(id)) _mutedSources.Add(id);

            // Muting the last one would show nothing at all, which reads as a broken browser rather
            // than as a filter - so the last live chip refuses to switch off.
            if (_mutedSources.Count >= _sourceButtons.Count) _mutedSources.Remove(id);

            foreach (var pair in _sourceButtons)
                pair.Value.EnableInClassList("search-filter--muted", _mutedSources.Contains(pair.Key));

            RefreshRequested?.Invoke();
        }
    }
}