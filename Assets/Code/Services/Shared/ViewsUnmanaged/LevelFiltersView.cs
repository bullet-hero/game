using System;
using System.Collections.Generic;
using BH.Core.Utils;
using BH.SDK.Models.Enums.Meta;
using BH.Services.Shared.Levels;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using SimpleUITK;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.Shared.ViewsUnmanaged
{
    /// <summary> What a browser tells the Filters window about the list it is filtering. </summary>
    public readonly struct LevelFiltersContext
    {
        /// <summary> Whether the host has progress to filter by. The editor does not. </summary>
        public readonly bool HasProgress;

        /// <summary> The tags present in the list, one spelling each, sorted. </summary>
        public readonly IReadOnlyList<string> Tags;

        /// <summary> The longest known length in the list, in seconds; zero when none is known. </summary>
        public readonly int MaxKnownSeconds;

        public LevelFiltersContext(bool hasProgress, IReadOnlyList<string> tags, int maxKnownSeconds)
        {
            HasProgress = hasProgress;
            Tags = tags;
            MaxKnownSeconds = maxKnownSeconds;
        }
    }

    // One window for both browsers, app-wide beside LevelDeleteView (the menu cannot see Services.GameEditor;
    // the editor's browser panel would cover its own). IInitializable, nothing AddChilds it. It edits the
    // caller's filter IN PLACE (no Apply; the list behind is the preview); IsOpenFor says whose it is.

    /// <summary> The level browser's Filters window. </summary>
    public class LevelFiltersView : View, IInitializable
    {
        private const string KeyPrefix = "root_level-filters_";

        // The slider moves in steps a player can read off a card - a quarter of a minute.
        private const int LengthStepSeconds = 15;

        private static readonly AgeRating[] AgeCaps =
            { AgeRating.Age18, AgeRating.Everyone, AgeRating.Age6, AgeRating.Age12, AgeRating.Age16 };

        private readonly ILocalizedText _text;
        private readonly KeybindingsService _keybindings;

        private readonly Label _title;
        private readonly VisualElement _progressGroup;
        private readonly VisualElement _recentGroup;
        private readonly VisualElement _tagsGroup;
        private readonly VisualElement _ageChips;
        private readonly VisualElement _tagChips;
        private readonly Label _lengthValue;
        private readonly MinMaxSlider _lengthSlider;
        private readonly Toggle _lengthUnknown;
        private readonly Toggle _ageUnrated;
        private readonly Toggle _hideProtected;
        private readonly Toggle _hideNewer;
        private readonly Button _reset;
        private readonly Button _done;
        private readonly Button _close;

        private readonly Dictionary<LevelAiFilter, Button> _aiChips = new();
        private readonly Dictionary<LevelProgressFilter, Button> _progressChips = new();
        private readonly Dictionary<LevelPerformanceFilter, Button> _performanceChips = new();
        private readonly Dictionary<LevelRecentWindow, Button> _recentChips = new();
        private readonly Dictionary<LevelTagMode, Button> _tagModeChips = new();
        private readonly List<(AgeRating Cap, Button Chip)> _ageButtons = new();
        private readonly List<(string Tag, Button Chip)> _tagButtons = new();

        private readonly CompositeDisposable _disposables = new(24);

        private IDisposable _cancelDisposable;

        private LevelFilter _filter;
        private LevelFiltersContext _context;
        private Action _changed;
        private int _lengthTop = 60;
        private int _resultCount;

        public LevelFiltersView(ILocalizedText text, KeybindingsService keybindings, VisualElement root)
            : base(root)
        {
            _text = text;
            _keybindings = keybindings;

            _title = Root.Q<Label>("level-filters-title");
            _progressGroup = Root.Q<VisualElement>("level-filters-progress");
            _recentGroup = Root.Q<VisualElement>("level-filters-recent");
            _tagsGroup = Root.Q<VisualElement>("level-filters-tags");
            _ageChips = Root.Q<VisualElement>("level-filters-age-chips");
            _tagChips = Root.Q<VisualElement>("level-filters-tags-chips");
            _lengthValue = Root.Q<Label>("level-filters-length-value");
            _lengthSlider = Root.Q<MinMaxSlider>("level-filters-length-slider");
            _lengthUnknown = Root.Q<Toggle>("level-filters-length-unknown");
            _ageUnrated = Root.Q<Toggle>("level-filters-age-unrated");
            _hideProtected = Root.Q<Toggle>("level-filters-hide-protected");
            _hideNewer = Root.Q<Toggle>("level-filters-hide-newer");
            _reset = Root.Q<Button>("level-filters-reset");
            _done = Root.Q<Button>("level-filters-done");
            _close = Root.Q<Button>("close");

            _aiChips[LevelAiFilter.Yes] = Root.Q<Button>("level-filters-ai-yes");
            _aiChips[LevelAiFilter.No] = Root.Q<Button>("level-filters-ai-no");
            _aiChips[LevelAiFilter.Unspecified] = Root.Q<Button>("level-filters-ai-unspecified");

            _performanceChips[LevelPerformanceFilter.Holds] = Root.Q<Button>("level-filters-performance-holds");
            _performanceChips[LevelPerformanceFilter.Tight] = Root.Q<Button>("level-filters-performance-tight");
            _performanceChips[LevelPerformanceFilter.Drops] = Root.Q<Button>("level-filters-performance-drops");
            _performanceChips[LevelPerformanceFilter.SevereDrops] =
                Root.Q<Button>("level-filters-performance-severe-drops");
            _performanceChips[LevelPerformanceFilter.DoesNotHold] =
                Root.Q<Button>("level-filters-performance-does-not-hold");
            _performanceChips[LevelPerformanceFilter.Unknown] = Root.Q<Button>("level-filters-performance-unknown");
            _progressChips[LevelProgressFilter.Unplayed] = Root.Q<Button>("level-filters-progress-unplayed");
            _progressChips[LevelProgressFilter.Started] = Root.Q<Button>("level-filters-progress-started");
            _progressChips[LevelProgressFilter.Cleared] = Root.Q<Button>("level-filters-progress-cleared");
            _progressChips[LevelProgressFilter.ClearedByBot] = Root.Q<Button>("level-filters-progress-bot");

            _recentChips[LevelRecentWindow.Any] = Root.Q<Button>("level-filters-recent-any");
            _recentChips[LevelRecentWindow.Day] = Root.Q<Button>("level-filters-recent-day");
            _recentChips[LevelRecentWindow.Week] = Root.Q<Button>("level-filters-recent-week");
            _recentChips[LevelRecentWindow.Month] = Root.Q<Button>("level-filters-recent-month");

            _tagModeChips[LevelTagMode.All] = Root.Q<Button>("level-filters-tags-all");
            _tagModeChips[LevelTagMode.Any] = Root.Q<Button>("level-filters-tags-any");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            foreach (var pair in _aiChips)
            {
                var bit = pair.Key;
                pair.Value.SubscribeCallback<ClickEvent>(_ => Edit(f => f.Ai = ToggleBit(f.Ai, bit)))
                    .AddTo(_disposables);
            }

            foreach (var pair in _performanceChips)
            {
                var bit = pair.Key;
                pair.Value.SubscribeCallback<ClickEvent>(_ => Edit(f => f.Performance = ToggleBit(f.Performance, bit)))
                    .AddTo(_disposables);
            }

            foreach (var pair in _progressChips)
            {
                var bit = pair.Key;
                pair.Value.SubscribeCallback<ClickEvent>(_ => Edit(f => f.Progress = ToggleBit(f.Progress, bit)))
                    .AddTo(_disposables);
            }

            foreach (var pair in _recentChips)
            {
                var window = pair.Key;
                pair.Value.SubscribeCallback<ClickEvent>(_ => Edit(f => f.Recent = window)).AddTo(_disposables);
            }

            foreach (var pair in _tagModeChips)
            {
                var mode = pair.Key;
                pair.Value.SubscribeCallback<ClickEvent>(_ => Edit(f => f.TagMode = mode)).AddTo(_disposables);
            }

            foreach (var cap in AgeCaps)
            {
                var chip = NewChip();
                var captured = cap;
                chip.SubscribeCallback<ClickEvent>(_ => Edit(f => f.MaxAge = captured)).AddTo(_disposables);
                _ageButtons.Add((cap, chip));
                _ageChips.Add(chip);
            }

            _lengthSlider.SubscribeCallbackValue<Vector2>(OnLengthChanged).AddTo(_disposables);
            _lengthUnknown.SubscribeCallbackValue<bool>(e => Edit(f => f.IncludeUnknownDuration = e.newValue))
                .AddTo(_disposables);
            _ageUnrated.SubscribeCallbackValue<bool>(e => Edit(f => f.IncludeUnrated = e.newValue))
                .AddTo(_disposables);
            _hideProtected.SubscribeCallbackValue<bool>(e => Edit(f => f.HideProtected = e.newValue))
                .AddTo(_disposables);
            _hideNewer.SubscribeCallbackValue<bool>(e => Edit(f => f.HideNewer = e.newValue))
                .AddTo(_disposables);

            _reset.SubscribeCallback<ClickEvent>(_ => Edit(f => f.Reset())).AddTo(_disposables);
            _done.SubscribeCallback<ClickEvent>(_ => Close()).AddTo(_disposables);
            _close.SubscribeCallback<ClickEvent>(_ => Close()).AddTo(_disposables);
            Root.SubscribeBackdropClose(Close).AddTo(_disposables);

            _text.LanguageChanged.Subscribe(_ => RefreshLabels()).AddTo(_disposables);
            RefreshLabels();

            Hide();
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            Close();
            _disposables.Clear();
        }

        // Back closes this window and stops here, rather than also closing the browser that opened it.
        protected override void ShowImpl()
        {
            base.ShowImpl();
            _cancelDisposable = _keybindings?.SubscribeCancelWindow(Close);
        }

        protected override void HideImpl()
        {
            base.HideImpl();
            _cancelDisposable?.Dispose();
            _cancelDisposable = null;
        }

        // Closed for most of a session, and nothing in it lives on the scheduler - the two conditions
        // Docs/Plans/UI_PANEL_COST_PLAN_COMPLETED.md sets for this.
        protected override bool DetachWhenHidden => true;

        /// <summary> Opens the window over <paramref name="filter"/>. Every change is written into it
        /// at once and announced through <paramref name="changed"/>. </summary>
        public void Open(LevelFilter filter, in LevelFiltersContext context, Action changed)
        {
            _filter = filter;
            _context = context;
            _changed = changed;

            _lengthTop = Math.Max(60, (context.MaxKnownSeconds + 59) / 60 * 60);
            _lengthSlider.lowLimit = 0;
            _lengthSlider.highLimit = _lengthTop;
            _lengthSlider.SetEnabled(context.MaxKnownSeconds > 0);

            SetDisplay(_progressGroup, context.HasProgress);
            SetDisplay(_recentGroup, context.HasProgress);

            RebuildTagChips();
            WriteControls();
            Show();
        }

        /// <summary> Whether the window is open over this filter. </summary>
        public bool IsOpenFor(LevelFilter filter) => _filter != null && ReferenceEquals(_filter, filter);

        /// <summary> How many levels the filter currently lets through; Done says it. </summary>
        public void SetResultCount(int count)
        {
            _resultCount = count;
            _done.text = _text.Get(KeyPrefix + "done", count);
        }

        public void Close()
        {
            _filter = null;
            _changed = null;
            if (IsVisible) Hide();
        }

        private void Edit(Action<LevelFilter> edit)
        {
            if (_filter == null) return;

            edit(_filter);
            WriteControls();
            _changed?.Invoke();
        }

        // THE LAST CHIP STILL ON REFUSES TO SWITCH OFF, as the browser's last source chip does: every
        // level is in exactly one AI state and one progress state, so an empty set would show nothing
        // and read as a broken list rather than as a filter.
        private static T ToggleBit<T>(T mask, T bit) where T : Enum
        {
            var value = Convert.ToInt32(mask);
            var flag = Convert.ToInt32(bit);
            var next = value ^ flag;
            return (T)Enum.ToObject(typeof(T), next == 0 ? value : next);
        }

        private void OnLengthChanged(ChangeEvent<Vector2> e)
        {
            if (_filter == null) return;

            var low = Snap(e.newValue.x);
            var high = Snap(e.newValue.y);
            Edit(f =>
            {
                f.MinSeconds = low <= 0 ? 0 : low;
                f.MaxSeconds = high >= _lengthTop ? 0 : high;
            });
        }

        private static int Snap(float seconds)
            => (int)Math.Round(seconds / LengthStepSeconds) * LengthStepSeconds;

        // TAGS NO LONGER IN THE LIST ARE STILL SHOWN while a state is set on them: the chip is the only
        // place that state can be cleared, and a tag that left with its level would otherwise keep
        // narrowing the list from somewhere nobody can reach.
        private void RebuildTagChips()
        {
            _tagChips.Clear();
            _tagButtons.Clear();

            var tags = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (_context.Tags != null)
                foreach (var tag in _context.Tags)
                    if (seen.Add(tag)) tags.Add(tag);

            foreach (var tag in _filter.RequiredTags)
                if (seen.Add(tag)) tags.Add(tag);
            foreach (var tag in _filter.ExcludedTags)
                if (seen.Add(tag)) tags.Add(tag);

            tags.Sort(StringComparer.CurrentCultureIgnoreCase);

            foreach (var tag in tags)
            {
                // The tag itself, never a key: it is the author's own word.
                var chip = NewChip();
                chip.text = tag;
                var captured = tag;
                chip.clicked += () => Edit(f => CycleTag(f, captured));
                _tagButtons.Add((tag, chip));
                _tagChips.Add(chip);
            }

            SetDisplay(_tagsGroup, tags.Count > 0);
        }

        // Off, require, exclude, off - SearchFilterBar's cycle.
        private static void CycleTag(LevelFilter filter, string tag)
        {
            if (filter.RequiredTags.Remove(tag))
            {
                filter.ExcludedTags.Add(tag);
                return;
            }

            if (filter.ExcludedTags.Remove(tag)) return;

            filter.RequiredTags.Add(tag);
        }

        private void WriteControls()
        {
            if (_filter == null) return;

            foreach (var pair in _aiChips) SetOn(pair.Value, (_filter.Ai & pair.Key) != 0);
            foreach (var pair in _performanceChips) SetOn(pair.Value, (_filter.Performance & pair.Key) != 0);
            foreach (var pair in _progressChips) SetOn(pair.Value, (_filter.Progress & pair.Key) != 0);
            foreach (var pair in _recentChips) SetOn(pair.Value, _filter.Recent == pair.Key);
            foreach (var pair in _tagModeChips) SetOn(pair.Value, _filter.TagMode == pair.Key);
            foreach (var (cap, chip) in _ageButtons) SetOn(chip, _filter.MaxAge == cap);

            foreach (var (tag, chip) in _tagButtons)
            {
                chip.EnableInClassList(SearchFilterRequire, _filter.RequiredTags.Contains(tag));
                chip.EnableInClassList(SearchFilterExclude, _filter.ExcludedTags.Contains(tag));
            }

            var low = _filter.MinSeconds;
            var high = _filter.MaxSeconds <= 0 ? _lengthTop : Math.Min(_filter.MaxSeconds, _lengthTop);
            _lengthSlider.SetValueWithoutNotify(new Vector2(low, high));
            _lengthValue.text = DescribeLength();

            _lengthUnknown.SetValueWithoutNotify(_filter.IncludeUnknownDuration);
            _ageUnrated.SetValueWithoutNotify(_filter.IncludeUnrated);
            _hideProtected.SetValueWithoutNotify(_filter.HideProtected);
            _hideNewer.SetValueWithoutNotify(_filter.HideNewer);
        }

        private string DescribeLength()
        {
            var min = _filter.MinSeconds;
            var max = _filter.MaxSeconds;

            if (min <= 0 && max <= 0) return _text.GetOr(KeyPrefix + "length-any", "Any length");
            if (max <= 0) return _text.Get(KeyPrefix + "length-from", Format(min));
            if (min <= 0) return _text.Get(KeyPrefix + "length-to", Format(max));
            return _text.Get(KeyPrefix + "length-range", Format(min), Format(max));
        }

        // FormatDuration answers null for zero, which is "unknown" on a card and "0:00" here.
        private static string Format(int seconds) => LevelBrowserView.FormatDuration(seconds) ?? "0:00";

        private void RefreshLabels()
        {
            _title.text = Label("title", "Filters");
            SetHeader("level-filters-ai-header", "ai", "AI content");
            SetHeader("level-filters-performance-header", "performance", "Performance on this device");
            SetHeader("level-filters-length-header", "length", "Length");
            SetHeader("level-filters-progress-header", "progress", "Progress");
            SetHeader("level-filters-recent-header", "recent", "Played recently");
            SetHeader("level-filters-age-header", "age", "Age rating");
            SetHeader("level-filters-other-header", "other", "Other");
            SetHeader("level-filters-tags-header", "tags", "Tags");

            _aiChips[LevelAiFilter.Yes].text = Label("ai-yes", "With AI");
            _aiChips[LevelAiFilter.No].text = Label("ai-no", "Without AI");
            _aiChips[LevelAiFilter.Unspecified].text = Label("ai-unspecified", "Not specified");

            _performanceChips[LevelPerformanceFilter.Holds].text = Label("performance-holds", "Runs smoothly");
            _performanceChips[LevelPerformanceFilter.Tight].text = Label("performance-tight", "Tight");
            _performanceChips[LevelPerformanceFilter.Drops].text = Label("performance-drops", "Frame drops");
            _performanceChips[LevelPerformanceFilter.SevereDrops].text =
                Label("performance-severe-drops", "Severe frame drops");
            _performanceChips[LevelPerformanceFilter.DoesNotHold].text = Label("performance-does-not-hold", "Too heavy");
            _performanceChips[LevelPerformanceFilter.Unknown].text = Label("performance-unknown", "Not measured");

            _progressChips[LevelProgressFilter.Unplayed].text = Label("progress-unplayed", "Not played");
            _progressChips[LevelProgressFilter.Started].text = Label("progress-started", "Started");
            _progressChips[LevelProgressFilter.Cleared].text = Label("progress-cleared", "Cleared");
            _progressChips[LevelProgressFilter.ClearedByBot].text = Label("progress-bot", "Cleared by a bot");

            _recentChips[LevelRecentWindow.Any].text = Label("recent-any", "Any time");
            _recentChips[LevelRecentWindow.Day].text = Label("recent-day", "Last 24 hours");
            _recentChips[LevelRecentWindow.Week].text = Label("recent-week", "Last 7 days");
            _recentChips[LevelRecentWindow.Month].text = Label("recent-month", "Last 30 days");

            _tagModeChips[LevelTagMode.All].text = Label("tags-all", "Has all selected");
            _tagModeChips[LevelTagMode.Any].text = Label("tags-any", "Has any selected");

            foreach (var (cap, chip) in _ageButtons)
                chip.text = cap == AgeRating.Age18
                    ? Label("age-any", "Any")
                    : LicensingDisplayUtils.GetAgeRatingLabel(cap);

            _lengthUnknown.label = Label("length-unknown", "Include levels of unknown length");
            _ageUnrated.label = Label("age-unrated", "Include unrated levels");
            _hideProtected.label = Label("hide-protected", "Hide password-protected levels");
            _hideNewer.label = Label("hide-newer", "Hide levels from a newer version");

            _reset.text = Label("reset", "Reset");
            SetResultCount(_resultCount);

            if (_filter != null) _lengthValue.text = DescribeLength();
        }

        private string Label(string key, string fallback) => _text.GetOr(KeyPrefix + key, fallback);

        private void SetHeader(string name, string key, string fallback)
        {
            var label = Root.Q<Label>(name);
            if (label != null) label.text = Label(key, fallback);
        }

        private const string SearchFilterRequire = "search-filter--require";
        private const string SearchFilterExclude = "search-filter--exclude";

        private static Button NewChip()
        {
            var chip = new Button();
            chip.AddToClassList("search-filter");
            chip.AddToClassList("level-filters-chip");
            return chip;
        }

        private static void SetOn(Button chip, bool on) => chip.EnableInClassList(SearchFilterRequire, on);

        private static void SetDisplay(VisualElement element, bool visible)
        {
            if (element != null) element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }
}
