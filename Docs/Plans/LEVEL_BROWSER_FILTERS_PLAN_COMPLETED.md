# Level browser filters

## Goal

The shared level browser filters correctly and cheaply, and a **Filters** window lets a player
narrow the list by AI content, length, progress, age rating, protection, version, recent play and
tags. The browser's whole state (query, sort, direction, sources, filters) survives leaving the
screen for the rest of the session, separately for the menu and for the editor.

## Context

`Services.Shared`'s `Levels/LevelBrowserView.cs` is the one browser, hosted by the menu's
`Services/Menu/Views/LevelsView.cs` and the editor's
`Services/GameEditor/ViewsUnmanaged/EditorLevelsView.cs`. Read `Assets/Code/Services/Shared/Levels/CLAUDE.md`
first. It explains the shape this plan keeps: sources as chips built from the sources that exist,
the single comparator, the pooled cells, and the host owning the level list.

What is wrong today, and what this plan fixes:

- **Rebuild storms.** `LevelsCache` raises `EntriesUpdated` once per level during a scan, and again
  once per level in `LoadLogos`. `StatisticsService.PrefetchAsync` raises `BadgeUpdated` once per
  level. Each of these makes the host call `LevelBrowserView.Refresh`, which re-filters, re-sorts and
  rebinds every cell. The result is O(n^2) work while a folder loads. `LevelsView`'s comment above
  its `BadgeUpdated` subscription claims it refreshes "one row". That claim is false.
- **No debounce.** Every keystroke runs a full refresh.
- **The comparator resolves localization** (`_localization.Resolve` on both names) in every
  comparison, and the Progress order calls `TryGetBadge` in every comparison.
- **Search scoring.** An author hit is added with `default` `SearchMatch` (score 0), so under
  Relevance every author hit sorts below every title hit, and author hits are unranked among
  themselves. Tags are not searched at all.
- **Tags** have mute-only semantics. Their chips sit in one unbounded row in the bar. Deduplication
  is case-sensitive (`Hard` and `hard` become two chips) while the display sort is case-insensitive.
- **No filters** exist for AI content, length, progress, age rating, protection, version or recent
  play. The data for all of them already reaches the browser (`LevelMeta`, `LevelMetaInfo`,
  `LevelProgressBadge`).
- **No direction** on sort, no result count, no active-filter count, no reset.
- **Nothing persists** past a scope swap. `_sort`, `_query` and the muted sets are fields of a view
  that dies with the menu or editor scope.

Decisions taken with the author. These are not open:

- **Session-only state.** It lives in a Root singleton, so it survives going to the game and back
  but not a restart. Nothing is written to disk, so there is no SDK change and no generation bump
  (Rule 11 is not touched).
- **Both hosts get the window, each with its own state.** The editor has no progress source, so the
  Progress and Played-recently groups are hidden there, and the predicate ignores them when no
  progress source is set.
- **AI is a three-chip set**: With AI / Without AI / Not specified, all on by default.
  `AiGeneration.NotSpecified` is never read as "no".
- **Length is two absolute bounds, never buckets.** Buckets were removed from this browser on
  purpose. The comment above `FormatDuration` says why, and it still holds.
- **Tags move out of the bar into the window**, as three-state chips (off / require / exclude) with
  an All/Any mode for the required ones.
- **Live apply.** Every change in the window filters the list behind it at once. The window has
  Reset and Done and no Apply button.
- **Sources stay in the bar** as they are. Search stays in the bar.

Must not break:

- the layout toggle and `ApplyDefaultLayout` behaviour;
- the card menu and long-press click swallowing;
- the source tint classes;
- `NewerFile` cards;
- the launch-target lookup (`TryOpenLaunchTarget`), which reads `_levelsCache.List`, not the
  browser.

## Files

Created:

- `Assets/Code/Services/Shared/Levels/LevelFilter.cs` - the state (`LevelFilter`) plus its small
  enums.
- `Assets/Code/Services/Shared/Levels/LevelFacts.cs` - the plain per-level values the predicate
  reads.
- `Assets/Code/Services/Shared/Levels/LevelFilterMath.cs` - the pure predicate.
- `Assets/Code/Services/Shared/Levels/LevelBrowserStates.cs` - the Root singleton holding one
  `LevelFilter` per host.
- `Assets/Code/Services/Shared/ViewsUnmanaged/LevelFiltersView.cs` - the window.
- `Assets/UI Toolkit/UXML/Root/LevelFiltersWindow.uxml` - its markup.
- `Assets/UI Toolkit/UXML/Root/LevelFiltersStyle.uss` - its own numbers.
- `Assets/Code/Services/Shared/Tests/LevelFilterMathTests.cs`
- `Assets/Code/Services/Shared/Tests/LevelFilterTests.cs`

Modified:

- `Assets/Code/Services/Shared/Levels/LevelBrowserView.cs`
- `Assets/Code/Services/Shared/Levels/LevelSort.cs` (header comment only)
- `Assets/Code/Services/Shared/Levels/CLAUDE.md`
- `Assets/Code/Services/Shared/Statistics/LevelProgressBadge.cs`
- `Assets/Code/Services/Shared/Statistics/StatisticsMath.cs` (`BadgeOf`)
- `Assets/Code/Services/Menu/Views/LevelsView.cs`
- `Assets/Code/Services/GameEditor/ViewsUnmanaged/EditorLevelsView.cs`
- `Assets/Code/Services/Root/RootScope.cs`
- `Assets/UI Toolkit/UXML/Root.uxml`
- `Assets/UI Toolkit/UXML/Levels/LevelBrowser.uxml`
- `Assets/UI Toolkit/UXML/Levels/LevelBrowserStyle.uss`
- `DocsPublic/game/en.yaml`, `ru.yaml`, `zh.yaml`
- `DocsPublic/en/docs/1_game/2_playing-levels.md` and its `ru`/`zh` siblings

## Steps

Work top to bottom. Every new `.cs` needs a `refresh_unity` and a finished domain reload before
anything is run. If a test run then reports `total: 0`, read `Docs/TROUBLESHOOTING.md` first; it
covers the new-file-not-joining-its-asmdef case and the Bee log.

### 1. The pure model: `LevelFilter`, `LevelFacts`, `LevelFilterMath`

All three live in namespace `BH.Services.Shared.Levels` and contain no UI Toolkit types.

**`LevelFilter.cs`**

```csharp
[Flags] public enum LevelAiFilter : byte { None = 0, Yes = 1, No = 2, Unspecified = 4, All = 7 }
[Flags] public enum LevelProgressFilter : byte
    { None = 0, Unplayed = 1, Started = 2, Cleared = 4, ClearedByBot = 8, All = 15 }
public enum LevelTagMode : byte { All = 0, Any = 1 }
public enum LevelRecentWindow : byte { Any = 0, Day = 1, Week = 2, Month = 3 }
```

`public sealed class LevelFilter` has these mutable public fields or properties. Defaults are in
brackets, and the defaults are what `Reset()` restores.

- `string Query` [`""`]
- `LevelSort Sort` [`LevelSort.Recent`]
- `bool Reversed` [`false`]
- `HashSet<string> MutedSources` [empty, `StringComparer.Ordinal`]
- `LevelAiFilter Ai` [`All`]
- `int MinSeconds` and `int MaxSeconds` [`0`, `0`]. Zero means that bound is not set.
- `bool IncludeUnknownDuration` [`true`]
- `LevelProgressFilter Progress` [`All`]
- `AgeRating MaxAge` [`AgeRating.Age18`, which caps nothing]
- `bool IncludeUnrated` [`true`]
- `bool HideProtected` [`false`]
- `bool HideNewer` [`false`]
- `LevelRecentWindow Recent` [`Any`]
- `HashSet<string> RequiredTags` and `HashSet<string> ExcludedTags` [empty,
  `StringComparer.OrdinalIgnoreCase`]
- `LevelTagMode TagMode` [`All`]

Methods:

- `void Reset()` resets the WINDOW groups only: everything from `Ai` to `TagMode` above. It does
  not touch `Query`, `Sort`, `Reversed` or `MutedSources`, which live in the bar and are reset
  there.
- `int ActiveCount(bool hasProgress)` counts one per window group that differs from its default.
  The groups are: Ai; Length (`MinSeconds`, `MaxSeconds` or `IncludeUnknownDuration` moved);
  Progress (counted only when `hasProgress`); Age (`MaxAge` or `IncludeUnrated` moved); Protected;
  Newer; Recent (counted only when `hasProgress`); Tags (either set non-empty; `TagMode` alone does
  not count).
- `static TimeSpan WindowOf(LevelRecentWindow window)` returns 1, 7 or 30 days, and `TimeSpan.Zero`
  for `Any`.

Put the reason for session-only state in a short `//` block above the class (see Rule 3 for
placement): it is never persisted, so a forgotten filter cannot hide levels across restarts, and it
needs no settings model change.

**`LevelFacts.cs`**

`public readonly struct LevelFacts` carries what the predicate reads, built once per level per
rebuild:

- `string SourceId`
- `bool Unread`: true for `info.NewerFile`. Nothing of such a level was read.
- `bool NewerThanBuild`: `info.NewerFile || info.NewerThanThisBuild`
- `LevelAiFilter Ai`: exactly one bit. `Yes` when `meta.ContainsAiContent()`; otherwise `No` when
  `meta.LevelAiGenerated == AiGeneration.No`; otherwise `Unspecified`.
- `float Duration` (`meta.LevelDuration`)
- `AgeRating Age`
- `bool Protected` (`info.LevelProtected`)
- `IReadOnlyList<string> Tags` (`meta.LevelTags`, may be null)
- `bool HasBadge` and `LevelProgressBadge Badge`

Provide a constructor taking all of these, so tests build facts without a `LevelMetaInfo`. Also
provide `static LevelFacts Of(in LevelMetaInfo info, string sourceId, ILevelProgressSource progress)`
that fills them from the real types. A null `progress` gives `HasBadge = false`.

**`LevelFilterMath.cs`**

`public static class LevelFilterMath` with
`public static bool Matches(LevelFilter filter, in LevelFacts facts, bool hasProgress, DateTime nowUtc)`.
Rules, in this order (any `false` returns `false`):

1. **Source.** `filter.MutedSources.Contains(facts.SourceId ?? "")` hides the level.
2. **Newer.** `filter.HideNewer && facts.NewerThanBuild` hides it.
3. **Unread.** If `facts.Unread`, return `true` here. A level whose metadata was not read
   carries no metadata, so the metadata groups below cannot judge it.
4. **Protected.** `filter.HideProtected && facts.Protected` hides it.
5. **AI.** `(filter.Ai & facts.Ai) == 0` hides it.
6. **Length.** Only when `MinSeconds > 0 || MaxSeconds > 0`. Duration is unknown when it is
   `<= 0`, NaN, infinite, or above `LevelBrowserView`'s `MaxDurationSeconds`. Move that constant
   into `LevelFilterMath` as `public const float MaxDurationSeconds` and have `FormatDuration` read
   it from there, so there is one owner. An unknown duration passes only if
   `IncludeUnknownDuration`. A known one is compared as `(int)Math.Floor(duration)`, which is the
   number the card shows: it must satisfy `>= MinSeconds` when `MinSeconds > 0`, and
   `<= MaxSeconds` when `MaxSeconds > 0`.
7. **Age.** `Unrated` passes only if `IncludeUnrated`. Otherwise `(byte)facts.Age > (byte)filter.MaxAge`
   hides it.
8. **Tags.** Compare case-insensitively through the sets' own comparer.
   - Any of the level's tags in `ExcludedTags` hides it. An untagged level is never hidden by
     exclusion.
   - If `RequiredTags` is non-empty: an untagged level is hidden. Under `All`, every required tag
     must be on the level. Under `Any`, at least one must be.
9. **Progress**, only when `hasProgress`. Classify into exactly one bit:
   - `Unplayed` when `!facts.HasBadge || !facts.Badge.HasValue`;
   - else `ClearedByBot` when `Badge.ClearedByBotOnly`;
   - else `Cleared` when `Badge.Cleared`;
   - else `Started`.

   `(filter.Progress & bit) == 0` hides the level.
10. **Recent**, only when `hasProgress && filter.Recent != Any`. The level must have a badge with
    `HasValue` and `Badge.LastPlayedUtc >= nowUtc - WindowOf(filter.Recent)`.

Done when it compiles. Step 3 tests it.

### 2. `LastPlayedUtc` on the badge

- In `LevelProgressBadge`, add `public readonly DateTime LastPlayedUtc;` and a trailing optional
  constructor parameter `DateTime lastPlayedUtc = default`. Add one line to the type's header
  comment saying it is there for the browser's Played-recently filter.
- In `StatisticsMath.BadgeOf`, pass `stats.LastPlayedUtc`.

`ILevelProgressSource` does not change. Done when it compiles. The existing Statistics tests in
`Services.Shared.Tests` and `Services.Root.Tests` still pass; they run in step 9's final mode.

### 3. Tests for the model

`Assets/Code/Services/Shared/Tests/LevelFilterMathTests.cs` and `LevelFilterTests.cs`, namespace
`BH.Services.Shared.Tests`, `internal class`, `[TestFixture]`. Every test carries
`[Author(Metadata.Author.Vertoker)]`, `[Category(Metadata.Category.Self)]` and a difficulty category
(`VeryEasy` for single-rule cases, `Easy` for the combination cases). This is Rule 8 and
`.claude/rules/tests.md`, which loads when the file is created.

Build facts through the `LevelFacts` constructor. Use a fixed `nowUtc`
(`new DateTime(2026, 10, 1, 0, 0, 0, DateTimeKind.Utc)`).

Cases (one `[Test]` or `[TestCase]` group each):

- default filter passes a plain level, both with and without progress;
- muted source hides; another source passes;
- `HideNewer` hides `NewerThanBuild`; an `Unread` level ignores every metadata group (it passes
  `Ai = Yes`-only, a length bound and a required tag);
- AI: each single-bit mask passes only its own facts; a level declaring `No` with a resource
  declaring `Yes` is built by the caller as `Ai = Yes` (assert `LevelFacts.Of` is not needed here,
  only the mask logic);
- length: unknown passes with no bounds set; unknown is hidden by a bound when
  `IncludeUnknownDuration = false`; 119.9 s passes `MaxSeconds = 119` (floor), and 120.0 s fails it;
  `MinSeconds` is inclusive;
- age: `MaxAge = Age12` hides `Age16` and passes `Age12`; Unrated follows `IncludeUnrated`;
- tags: exclusion of `hard` hides a level tagged `Hard`; an untagged level passes exclusion and fails
  a requirement; `All` against `Any` with two required tags and a level carrying one of them;
- progress: each of the four classes passes only its own bit; with `hasProgress = false` a
  `Progress = Cleared`-only filter hides nothing;
- recent: `Week` passes a level played 6 days before `nowUtc`, hides one played 8 days before, and
  hides an unplayed level;
- `LevelFilter.Reset` leaves `Query`/`Sort`/`Reversed`/`MutedSources` as set;
- `ActiveCount`: default is 0; moving `Ai` and `MinSeconds` gives 2; `Progress` moved with
  `hasProgress = false` gives 0; `TagMode = Any` alone gives 0.

Verify with Pinpoint mode (`Docs/TESTING.md`): `run_tests` with
`test_names` = the two fixtures. Expected: all pass, and the count equals the number written.

### 4. `LevelBrowserStates` and its registration

```csharp
public enum LevelBrowserHost : byte { Menu = 0, Editor = 1 }
public sealed class LevelBrowserStates
{
    public LevelFilter Get(LevelBrowserHost host); // lazily creates one per host, keeps it
}
```

Register in `RootScope.cs` next to `LevelsCache` (line ~281):
`builder.Register<LevelBrowserStates>(Lifetime.Singleton);`.

Inject it into `LevelsView` and `EditorLevelsView`, and pass `states.Get(LevelBrowserHost.Menu)` /
`states.Get(LevelBrowserHost.Editor)` to the `LevelBrowserView` constructor (step 6).

### 5. The window: `LevelFiltersView` + markup

**Markup.** `Assets/UI Toolkit/UXML/Root/LevelFiltersWindow.uxml`, built on the shape of
`Root/LevelDeleteWindow.uxml`:

- import `Style.uss`, `Editor/SearchStyle.uss` (for the `search-filter` chip classes, with the
  same `project://` reference `Levels/LevelBrowser.uxml` uses) and `Root/LevelFiltersStyle.uss`;
- root `level-filters-view` with classes `safe-area-bleed nav-layer`, an absolute fill, a
  backdrop colour, and `display: none`;
- `window` (`background bg1`) holding: a title `level-filters-title` (Label); a `ScrollView`
  `level-filters-groups`; a footer row with `level-filters-reset` (btn1) and `level-filters-done`
  (btn1 `nav-first`); and the close cross `close` exactly as in the delete window.

Inside the scroll, one group per section. Each group is a `VisualElement`
`class="level-filters-group"` with a header Label and a chip row
`class="level-filters-chips"` (row, wrap):

- `level-filters-ai`: three chips `-ai-yes`, `-ai-no`, `-ai-unspecified`.
- `level-filters-length`: a header; a Label `level-filters-length-value`; a `MinMaxSlider`
  `level-filters-length-slider`; and a `Toggle` `level-filters-length-unknown`.
- `level-filters-progress`: chips `-progress-unplayed`, `-progress-started`, `-progress-cleared`,
  `-progress-bot`.
- `level-filters-age`: a chip row `level-filters-age-chips`, built from C#; and a `Toggle`
  `level-filters-age-unrated`.
- `level-filters-recent`: chips `-recent-any`, `-recent-day`, `-recent-week`, `-recent-month`.
- `level-filters-other`: Toggles `level-filters-hide-protected` and `level-filters-hide-newer`.
- `level-filters-tags`: two chips `-tags-all`, `-tags-any`; and a chip row
  `level-filters-tags-chips`, built from C#.

Every Label, Button and Toggle whose text is set from C# carries `runtime-text`
(`Assets/Addressables/CLAUDE.md` section 11). No `Bindings` elements are used. All text comes from
`ILocalizedText`, as `LevelDeleteView` does it, so no table entry ids are needed in markup. Every
chip is a `Button` with `search-filter` plus `level-filters-chip`. No `--` inside any comment (the
`ui-toolkit.md` trap).

**Placement.** In `Root.uxml`, add a `ui:Template` line for it beside `LevelDeleteWindow`, and an
`ui:Instance` named `level-filters-container` directly after `level-delete-container`, with the same
attributes.

**Style.** `Root/LevelFiltersStyle.uss` holds only this window's own numbers:

- window insets (`top 6% / bottom 6% / left 18% / right 18%`);
- a rule under a narrow-screen selector, if the project has one. Check `Docs/Architecture/UI_LAYOUT.md`
  and copy the pattern another window uses. If no such pattern exists, use insets of 2% / 2% / 3% / 3%
  unconditionally;
- group spacing; chip `min-height` equal to the browser's chips; `border-radius: var(--radius-small)`
  on chips;
- the footer row.

Colours and radii come from the `var(--...)` tokens only.

**C#.** `Services/Shared/ViewsUnmanaged/LevelFiltersView.cs`, `public class LevelFiltersView : View,
IInitializable`. Constructor `(ILocalizedText text, KeybindingsService keybindings, VisualElement
root)` with `base(root)`. Follow `LevelDeleteView` for: `InitializeImpl` subscribing clicks into a
`CompositeDisposable`, `Root.SubscribeBackdropClose(Close)`, `_text.LanguageChanged` relabelling,
`ShowImpl` taking `SubscribeCancelWindow(Close)`, `HideImpl` dropping it, and
`DetachWhenHidden => true`. Copy its header comment's reasoning on IInitializable and on never being
`AddChild`ed into a short header of its own.

Public surface:

```csharp
public readonly struct LevelFiltersContext
{
    public readonly bool HasProgress;
    public readonly IReadOnlyList<string> Tags;   // present tags, display casing, sorted
    public readonly int MaxKnownSeconds;          // longest known duration in the list, 0 if none
}
public void Open(LevelFilter filter, in LevelFiltersContext context, Action changed);
public void SetResultCount(int count);           // relabels Done
public void Close();
public bool IsOpenFor(LevelFilter filter);
```

Behaviour:

- `Open` stores the filter, the context and the callback, rebuilds the dynamic rows (age chips, tag
  chips), writes every control from the filter without notifying, hides `level-filters-progress` and
  `level-filters-recent` when `!HasProgress`, hides `level-filters-tags` when there are no tags and
  both tag sets are empty, and then calls `Show()`.
- Every control edit writes into the filter and then calls `changed()`. That is the live apply.
  `Close` clears the stored filter and callback and calls `Hide()`.
- **Chip state classes:**
  - on/off chips (AI, progress, and the single-select rows) use `search-filter--require` for on and
    no class for off;
  - tag chips cycle off → require → exclude → off, using `search-filter--require` and
    `search-filter--exclude`. This is `SearchFilterBar`'s cycle; read its `Cycle` and copy the order;
  - required tags that are present on the level list are shown, and so is every tag in either set
    even when the list no longer contains it. A tag chip for a gone tag is the only way to clear it.
- **Multi-select masks** (AI, progress): the last chip that is still on refuses to switch off, the
  same rule as `ToggleSource`. All-off would show nothing and read as broken.
- **Single-select rows:**
  - age: chips `Any`, `3+`, `6+`, `12+`, `16+`, mapped to `MaxAge` `Age18`, `Everyone`, `Age6`,
    `Age12`, `Age16`. Labels for the numbered chips come from `LicensingDisplayUtils.GetAgeRatingLabel`;
    `Any` is a key;
  - recent: one chip per `LevelRecentWindow`;
  - tag mode: All / Any.
- **Length slider:**
  - range `[0, top]`, where `top = max(60, ceil(MaxKnownSeconds / 60) * 60)`;
  - values snap to 15 s steps;
  - low at 0 means `MinSeconds = 0`; high at `top` means `MaxSeconds = 0` (no bound);
  - the label shows the "any" text when both bounds are unset, otherwise the from/to/range key, with
    times formatted by `LevelBrowserView.FormatDuration` (make it `public static` if it is not);
  - when `MaxKnownSeconds == 0`, disable the slider (`SetEnabled(false)`) and keep the toggle.
- **Reset** calls `filter.Reset()`, rewrites the controls and calls `changed()`.
- **Done** and **close** call `Close()`.
- `SetResultCount` sets Done's text through the `root_level-filters_done` key with the count as its
  argument.

Register in `RootScope.cs` beside `LevelDeleteView`:
`builder.RegisterViewUnmanaged<LevelFiltersView>(root, "level-filters-view");`.

### 6. `LevelBrowserView`

Constructor gains `LevelFilter filter` and `LevelFiltersView filters`, inserted after `menu`. Both
hosts pass them (step 7).

1. **State moves into the filter.** Delete `_mutedSources`, `_mutedTags`, `_tagButtons`, `_sort`,
   `_query`, `_tagChips`, `BuildTagChips`, `ToggleTag`, `ApplyTagChipStates` and `IsMutedByTags`.
   Read and write `_filter.Query`, `_filter.Sort`, `_filter.Reversed` and `_filter.MutedSources`
   instead.
   - In `Register`, after wiring: `_search.SetValueWithoutNotify(_filter.Query)`.
   - `BuildSourceChips` no longer clears the muted set. It removes from `_filter.MutedSources` every
     id not in `sourceIds`, then, if that leaves every source muted, clears the set.
2. **One rebuild per frame.**
   - `Refresh(levels, sourceOf, confidenceOf)` now only stores its three arguments and calls
     `ScheduleRebuild()`.
   - `ScheduleRebuild()` creates (once) `_rebuild = _root.schedule.Execute(Rebuild)` and otherwise
     calls `_rebuild.ExecuteLater(0)`. It holds no flag of its own, since the scheduler item is the
     flag.
   - `Rebuild()` is the old body of `Refresh`. It reads `levels` live: the host passes
     `_levelsCache.List`, which is the live list.
   - Add `public void RefreshNow()`, which runs `Rebuild()` synchronously. No caller is needed today,
     but the tests and the language change use it. `OnLanguageChanged` calls it after relabelling.
3. **Debounced search.** `OnSearchChanged` stores the query. An empty query raises `RefreshRequested`
   at once. Otherwise it (re)arms `_searchDebounce = _root.schedule.Execute(() =>
   RefreshRequested?.Invoke())` with `ExecuteLater(SearchDebounceMs)`.
   `private const long SearchDebounceMs = 150;`
4. **Rebuild body.**
   - Compute `var now = DateTime.UtcNow`, `var hasProgress = _progress != null`.
   - Collect the present tags into a `Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)`
     (key → first-seen spelling) and the longest known duration, both for the window's context.
   - For each valid level, build `LevelFacts.Of(info, sourceOf(info), _progress)` and skip it unless
     `LevelFilterMath.Matches(_filter, facts, hasProgress, now)`.
   - Resolve the title ONCE into a `Dictionary<LevelMetaInfo, string>`, or into a parallel field of
     the match tuple. Bind and Compare read from there; neither calls `_localization.Resolve` on the
     name again.
   - **Search tiers.** The tuple becomes
     `(SearchMatch Match, int Tier, string Title, float Progress, LevelMetaInfo Info)`.
     - Title hit: `Tier = 0`, the match as is.
     - Otherwise an author hit: `Tier = 1`, using that author's `SearchMatch` (scored, no highlight
       is drawn: pass `default` ranges to `SetTitle` for tier > 0).
     - Otherwise a tag hit (tags matched with the same `SearchMatcher.TryMatch`): `Tier = 2`.
     - `MatchesAuthor` becomes `TryMatchAuthor(info, out SearchMatch)` returning the best-scoring
       author.
   - Precompute `Progress` (`ProgressOf`) into the tuple once.
   - After sorting and drawing: count the levels that passed the filter, set the result-count label
     (step 6.6), and if `_filters.IsOpenFor(_filter)`, call `_filters.SetResultCount(count)`.
     Store the context for the next `Open`.
5. **Comparator.**
   - Relevance: `Tier` ascending, then `Score` descending, then title. `Reversed` does not apply to
     Relevance.
   - Every other order computes its own key comparison as today and multiplies it by `-1` when
     `_filter.Reversed`. The unknown-duration-last rule holds in both directions: compare
     "is unknown" first, unreversed, and only then the reversible key. The title tie-break is never
     reversed. All keys read from the tuple, never from `_progress` or `_localization`.
6. **Bar.** In `LevelBrowser.uxml`'s `browser-filters` row:
   - after `browser-sort`, add `browser-reverse` (`btn-icon1`; glyph as a `background-image`,
     following the refresh button's comment, `Up.svg` normally and `Down.svg` when reversed,
     switched by the USS class `browser-reverse--on`);
   - add `browser-filters-open` (btn1, `runtime-text`);
   - remove `browser-tags`;
   - after the sources add `browser-count` (Label, `text2 runtime-text`) and `browser-reset`
     (btn1, `runtime-text`, starts `display: none`);
   - below `browser-empty` add `browser-empty-reset` (btn1, `runtime-text`, `display: none`).

   In C#:
   - reverse toggles `_filter.Reversed`, refreshes its class, raises `RefreshRequested`, and is
     `SetEnabled(false)` while `Sort == Relevance`;
   - `browser-filters-open` opens
     `_filters.Open(_filter, context, () => { RefreshButtons(); RefreshRequested?.Invoke(); })`;
   - its text is `root_level-browser_filters` when `ActiveCount == 0`, else
     `root_level-browser_filters-count` with the count;
   - `browser-count` shows `root_level-browser_count` with (shown, total valid);
   - `browser-reset` and `browser-empty-reset` are visible when `ActiveCount > 0`, and call
     `_filter.Reset()` then `RefreshRequested`;
   - while `ActiveCount > 0`, the empty label's text becomes `root_level-browser_empty-filtered`;
     otherwise it is the bound `root_level-browser_empty` again (store the bound text once on
     construction and write it back);
   - all labels are relabelled in `OnLanguageChanged`.

   In `LevelBrowserStyle.uss`:
   - remove `.browser-tags` and `.browser-tag` from every selector they appear in, and keep the
     `.browser-source` halves;
   - add `.browser-reverse` with the Up glyph and `.browser-reverse--on` with the Down glyph. Take
     each `guid` from the `.svg.meta` file, and write the `url(...)` by hand in the exact shape of the
     refresh button's;
   - give `.browser-count` `margin-left: 12px` and the `text2` look;
   - give `.browser-filters-open` and `.browser-reset` the same `flex-shrink: 0; margin-right: 12px`
     as the leading buttons.
7. **Close on hide.** `CloseMenu()` also closes the window when it is open for this filter. Both
   hosts already call `CloseMenu()` in `HideImpl`. `Dispose` does the same.
8. **Comments.**
   - Update the header comment's "SOURCES ARE CHIPS" paragraph only where it names tags.
   - Delete the comment above `IsMutedByTags` with the method.
   - Rewrite the comment above `Compare` to describe tier ranking and `Reversed`.

### 7. Hosts

- `LevelsView`:
  - inject `LevelBrowserStates` and `LevelFiltersView`, and pass `Get(Menu)` and the view to the
    browser;
  - fix the comment above the `BadgeUpdated` subscription: it no longer claims one row, it says the
    browser coalesces to one rebuild per frame.
- `EditorLevelsView`: inject the same two, pass `Get(Editor)`. It sets no progress source, so the
  window hides Progress and Recent there.
- The `Refresh` calls stay as they are. Coalescing is inside the browser.
- `EditorLevelsView` has `DetachWhenHidden => true`, so a scheduled rebuild waits while the tab is
  detached. `ShowImpl` rescans anyway, so nothing is lost. Do not add a workaround.

### 8. Strings and public docs

Read `Assets/Addressables/CLAUDE.md` and `DocsPublic/CLAUDE.md` before this step. Add these keys
to `DocsPublic/game/en.yaml`, keeping the file's sort order. The ru and zh values are written in the
same step; zh follows that file's section 9b (no Smart plural). Run the `localization-sync` skill's
import afterwards.

| Key | en |
|---|---|
| `root_level-browser_filters` | `Filters` |
| `root_level-browser_filters-count` | `Filters ({0})` |
| `root_level-browser_reverse` | `Reverse order` |
| `root_level-browser_count` | `{0} of {1}` |
| `root_level-browser_reset` | `Reset filters` |
| `root_level-browser_empty-filtered` | `Nothing matches these filters` |
| `root_level-filters_title` | `Filters` |
| `root_level-filters_ai` | `AI content` |
| `root_level-filters_ai-yes` | `With AI` |
| `root_level-filters_ai-no` | `Without AI` |
| `root_level-filters_ai-unspecified` | `Not specified` |
| `root_level-filters_length` | `Length` |
| `root_level-filters_length-any` | `Any length` |
| `root_level-filters_length-from` | `From {0}` |
| `root_level-filters_length-to` | `Up to {0}` |
| `root_level-filters_length-range` | `{0} to {1}` |
| `root_level-filters_length-unknown` | `Include levels of unknown length` |
| `root_level-filters_progress` | `Progress` |
| `root_level-filters_progress-unplayed` | `Not played` |
| `root_level-filters_progress-started` | `Started` |
| `root_level-filters_progress-cleared` | `Cleared` |
| `root_level-filters_progress-bot` | `Cleared by a bot` |
| `root_level-filters_age` | `Age rating` |
| `root_level-filters_age-any` | `Any` |
| `root_level-filters_age-unrated` | `Include unrated levels` |
| `root_level-filters_recent` | `Played recently` |
| `root_level-filters_recent-any` | `Any time` |
| `root_level-filters_recent-day` | `Last 24 hours` |
| `root_level-filters_recent-week` | `Last 7 days` |
| `root_level-filters_recent-month` | `Last 30 days` |
| `root_level-filters_other` | `Other` |
| `root_level-filters_hide-protected` | `Hide password-protected levels` |
| `root_level-filters_hide-newer` | `Hide levels from a newer version` |
| `root_level-filters_tags` | `Tags` |
| `root_level-filters_tags-all` | `Has all selected` |
| `root_level-filters_tags-any` | `Has any selected` |
| `root_level-filters_reset` | `Reset` |
| `root_level-filters_done` | `Show ({0})` |

No en dash or em dash in any value (Rule 3). Ranges read "{0} to {1}".

`DocsPublic/<lang>/docs/1_game/2_playing-levels.md`, section "The level list", in en, ru and zh:

- name the new reverse button (`{{ui:root_level-browser_reverse}}`) and say Best match has no
  direction;
- describe `{{ui:root_level-browser_filters}}` and list its groups by their `{{ui:...}}` keys,
  stating that Progress and Played recently appear only in the main menu's list;
- say that the search matches names first, then authors, then tags;
- say that filters last until the game is closed;
- fix the line that writes `Progress` as a literal into `{{ui:root_level-browser_sort-progress}}`
  while editing that sentence.

### 9. Folder docs, then the final run

- `Assets/Code/Services/Shared/Levels/CLAUDE.md`:
  - rewrite the "Ordering is FIVE orders and no direction flag" bullet: five orders, a session
    `Reversed` flag, Relevance never reversed, unknown length last in both directions;
  - add a bullet on `LevelFilter`/`LevelFilterMath`/`LevelBrowserStates`: session-only per host, why
    not persisted, unread (`NewerFile`) levels skip the metadata groups, last-chip-stays-on;
  - add a bullet on the per-frame rebuild coalescing and why: the three per-level event streams;
  - add a bullet on search tiers;
  - remove every mention of tag chips in the bar.
- `LevelSort.cs` header: replace "FIVE ORDERS, AND NO DIRECTION FLAG" with the reversible
  description. The enum itself does not change.

Final verification, Pinpoint assemblies mode (`Docs/TESTING.md`): `Services.Shared.Tests`,
`Services.Root.Tests`, `Services.Menu.Tests` and `Services.GameEditor.Tests`, minus `5_extreme`.
Expected: no failures beyond those the same run shows on a clean checkout. Use `git stash` only if a
failure needs that comparison, and say so in the report. `LocalizationCoverageTests` and
`LocalizationTableTests` in `Services.Shared.Tests` must pass. They catch a key missing from the
table, or markup text left without `runtime-text`.

## Verification by hand (for the author)

1. Menu → Levels.
   - The bar shows sort, reverse, Filters, the source chips, and "N of M".
   - Type quickly: the list does not stutter, and settles about 150 ms after the last key.
2. Search an author's name.
   - Their levels appear and rank below any title hit.
   - A tag word finds the tagged levels.
3. Filters.
   - Each AI chip narrows the list live behind the window.
   - The last chip that is on cannot be switched off.
   - Done reads "Show (N)" and N matches the bar.
4. Length: drag the slider to 1:00-3:00.
   - Only levels whose card reads between 1:00 and 3:00 remain.
   - Untick unknown length and the cards without a length disappear.
5. Progress: only Cleared, and only cards with a check mark remain. Played recently, 24 hours: only
   what was played today.
6. Tags.
   - Tap a tag once: required. Tap it twice: excluded.
   - All/Any changes the result when two tags are required.
7. Leave to a level and come back: the query, sort, direction and filters are all still set. Restart
   the game: everything is default.
8. Editor → Open Level.
   - Filters has no Progress or Played-recently groups.
   - Its state is independent of the menu's.
9. On a phone-sized Game view (or a device), the window fits, scrolls, and Back/Esc closes it
   without closing the browser.
10. Rescan a large folder: the list fills in without a visible hitch per level.

## Out of scope

- Persisting any of this to disk (this would be a `UserSettings` change and a generation bump).
- Favourites, difficulty, BPM, creation date. None of them is in the level metadata.
- Searching descriptions.
- A per-row redraw for `BadgeUpdated`. Coalescing makes the whole-list rebuild cheap enough, and a
  row-level path is a separate change.
- Virtualising the results (`ListView`).
- Changing the `LevelSort` enum or the default order.
- `CHANGELOG.md` texts (written at release time by the `changelog` skill).

## Execution notes

Executed 2026-10-02 in one session. What differs from the steps above, and why:

- **`browser-empty` lost its UXML binding** and became `runtime-text`, written from C# in
  `RefreshBar`. Step 6.6 said to keep the binding and write the bound text back. A binding re-applies
  itself on a language change and would race the C# write, so one owner is safer.
- **`LastPlayedUtc` is explained in its own `<summary>`**, not in the badge's header comment (Rule 3:
  a small note belongs in the summary).
- **`FormatDuration`'s `<summary>` had been split from its member** by the `Flatten` comment block, a
  pre-existing defect. It was moved onto `FormatDuration`, and its explanation block was moved down
  with it.
- **The window is centred and capped** (`ExitGameStyle.uss`'s pattern, plus a `.portrait` rule)
  instead of using percentage insets. That pattern is the one step 5 told the executor to look for.

Verification:

- Pinpoint: `LevelFilterMathTests` and `LevelFilterTests` passed 28/28.
- Pinpoint assemblies: `Services.Shared.Tests`, `Services.Root.Tests`, `Services.Menu.Tests` and
  `Services.GameEditor.Tests` at difficulties 1-4. Of 2207 tests, 2206 passed and 1 failed:
  `LocalizationTableTests.EveryKeyDeclaredInCode_HasAnEntry`. The keys it reports are
  `editor_video-export_*`, which belong to the video export work (`VIDEO_EXPORT_PLAN.md`) that was
  staged in the same tree at the time. Every `root_level-browser_*` and `root_level-filters_*` key is
  present in the table.
- Localization import logged `files: 3, keys: 3438, added: 114, changed: 0, unchanged: 10200`.
