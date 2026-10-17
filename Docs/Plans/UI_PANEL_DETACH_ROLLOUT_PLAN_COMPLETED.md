# Detaching the rest of the closed windows

## Goal

Every closed window that is safe to take out of the panel gets `DetachWhenHidden`. The three places
that would misbehave on a detached view get fixed first. Nothing that lives on the scheduler or is a
docked panel changes.

## Context

`Docs/Plans/UI_PANEL_COST_PLAN_COMPLETED.md` is the finding, the mechanism and the list of what detaching breaks.
Read its "Where detaching breaks" and "What is done" sections before starting. In short:

- `View.DetachWhenHidden` (`Assets/Plugins/SimpleUITK/View.cs:65`) is a protected virtual bool.
- `ApplyShow` attaches BEFORE `ShowImpl`, and `ApplyHide` detaches AFTER `HideImpl`.
- `IsVisible` is a field, so it is safe on a detached view.
- `IsDisplayedInHierarchy()` (`Assets/Code/Shared/Extensions/UIElementsExtensions.cs:155`) is NOT
  safe. It answers `true` for a detached subtree, because it walks `display` only.

**Opted in today (do not touch):**

- `SettingsView`, `EditorSettingsView` and `LevelSettingsView`.
- `LogView`, `GeneratorsView`, `ClipboardView`, `InteropReportView` and `SearchPaletteView`.
- `ExpansionMaskView`, `ResourceDeleteConfirmView`, `SearchPickerView` and `ThemeRefSelectorView`.
- `CurveEditorView`, `GradientEditorView` and `StringLocalizedEditorView`.

**What must not break:**

- **An error report must still open.** `ErrorView` bails out when it has no panel.
- **The resource conflict dialog must still pick the right host.**
- **A colour edited in the Beat window must not be lost** when the window closes within the 250 ms
  slider settle.

**Scheduler behaviour this plan relies on.** UI Toolkit pauses an element's scheduled items while it
is out of the panel and resumes them when it comes back. `LevelSettingsView.cs:325-328` and
`BaseTimelineView.cs:2187-2189` already depend on that. The hazard is not the pause itself; it is:

- code outside the scheduler that trusts `IsDisplayedInHierarchy()`;
- a settle deadline that fires only after the view has been rebound.

**Interaction with `COLLIDERS_ONLY_PLAN.md`.** That plan moves `ColorWheelView` out of
`Assets/Code/GameEditor/Composites/Values/`. Step 3 edits `ColorWheelView`, so edit it wherever it
lives when this plan runs. The two plans are otherwise independent and can run in either order.

## Files

Modified:

- `Assets/Plugins/SimpleUITK/View.cs` - add `HostPanel`.
- `Assets/Code/Services/Root/Views/ErrorView.cs` - use `HostPanel`.
- `Assets/Code/Services/GameEditor/Timelines/BaseTimelineView.cs` - add `IsOnScreen` and use it in
  two guards.
- `ColorWheelView.cs` (see Context for where it lives) - add `FlushPendingCommit`.
- `Assets/Code/Services/GameEditor/ViewsUnmanaged/BeatWindowView.cs` - flush on hide; opt in.
- `Assets/Code/Services/GameEditor/Views/EditorSettingsView.cs` - guard `Tick`.
- The views listed in steps 5-7 - one override each.
- `Assets/Code/Services/Shared/Tests/ViewDetachTests.cs` - two cases.
- `Docs/Plans/UI_PANEL_COST_PLAN_COMPLETED.md` - correct the stale facts listed in step 9.

## Steps

### 1. `View.HostPanel`

In `View.cs`, next to `IsDetached`, add:

```csharp
/// <summary> The panel this view belongs to, whether or not its subtree is attached right now -
/// the panel of the parent it was detached from while <see cref="IsDetached"/>. Null only when the
/// view is on no panel at all (never added, or the screen was torn down). </summary>
public IPanel HostPanel => _detachedParent != null ? _detachedParent.panel : Root?.panel;
```

Check: the project compiles.

### 2. `ErrorView` uses it

`ErrorView.cs:114`: replace `if (Root?.panel == null) return;` with `if (HostPanel == null) return;`.
Leave the comment above it unchanged; it still describes the teardown case, which `HostPanel`
answers the same way. Do NOT opt `ErrorView` in during this step - that is step 6.

Check: the project compiles.

### 3. `ColorWheelView.FlushPendingCommit`

The settle commit (`Emit`, around `:197-218`) is `_commitSchedule.ExecuteLater(CommitSettleMs)`. Add
a pending flag:

- field `private bool _commitPending;`;
- in `Emit`, set `_commitPending = true;` right before `_commitSchedule?.ExecuteLater(CommitSettleMs);`;
- in `Commit`, set `_commitPending = false;` as its first line;
- a new public method, placed after `Commit`:

```csharp
/// <summary> Commits a slider edit still waiting out its settle, now. A host that hides this wheel
/// calls it first: a detached subtree's scheduler is paused, so the settle would otherwise fire on
/// the next open - after the host has rebound the wheel to another value. </summary>
public void FlushPendingCommit()
{
    if (_commitPending) Commit();
}
```

- in the dispose path (around `:462`, where `_commitSchedule` is paused and nulled), also set
  `_commitPending = false;`.

Check: the project compiles, and `grep -n "_commitPending"` shows exactly five hits (field, Emit,
Commit, FlushPendingCommit, dispose).

### 4. `BaseTimelineView.IsOnScreen`

Add near the other private helpers:

```csharp
/// <summary> On screen = on a panel AND displayed all the way up. <c>IsDisplayedInHierarchy</c>
/// alone answers true for a detached subtree. </summary>
private bool IsOnScreen => Root.panel != null && Root.IsDisplayedInHierarchy();
```

Replace `Root.IsDisplayedInHierarchy()` with `IsOnScreen` in exactly two places:

- `OnMarqueeCancelPressed` (`if (!Root.IsDisplayedInHierarchy()) return;`, around `:1443`). It is
  subscribed to the keybinding service, not to an element event, so it runs while the view is out of
  the panel.
- `RequestScrollIntoView` (around `:1306`).

Leave the other readers (`:1263`, `:2087`, `:2184`) as they are: they already check `panel`, or run
from the scheduler, which does not tick while detached.

Check: `grep -n "IsOnScreen" BaseTimelineView.cs` shows the property and two uses.

### 5. The Beat window

In `BeatWindowView.cs`:

- In `HideImpl`, call `_color.FlushPendingCommit();` as the FIRST line, before `base.HideImpl()` or
  anything else. `_color` is the `ColorWheelView` whose `ColorCommitted` is subscribed at `:220`.
- Add the override, with the same comment the other opted-in windows carry (see
  `ClipboardView.cs:118-120`) plus one sentence on why this one is different:

```csharp
// A window that stays closed for most of a session. Its strip lives on the scheduler, which
// pauses while detached and resumes on attach - BaseTimelineView's visibility latch already
// handles "reattached without having been seen hidden", and its two out-of-scheduler guards
// check the panel (IsOnScreen). Docs/Plans/UI_PANEL_COST_PLAN_COMPLETED.md sets the conditions.
protected override bool DetachWhenHidden => true;
```

Check: the project compiles.

### 6. Root overlay views

Add `protected override bool DetachWhenHidden => true;` to each view below. Use the `ClipboardView`
comment verbatim, placed above the override. Find each class by its UXML name in
`Assets/Code/Services/Root/RootScope.cs:543-627`.

| UXML name | Note |
|---|---|
| `error-screen` (`ErrorView`) | safe only after step 2 |
| `quick-setup-view` (`QuickSetupView`) | |
| `dangerous-action-view` | |
| `level-delete-view` | |
| `storage-consent-view` | |
| `tutorial-offer-view` | |
| `update-required-view` | first confirm that `_keep.Focus()` (around `:151`) runs AFTER `Show()`. If it runs before, move it after `Show()`; that is the whole change |
| `hint-window-view` | |
| `stats-overlay` | |

Do NOT opt in these:

- `loading-screen` - `ScopeManager` counts frames to paint it.
- `context-menu-view`, `tooltip-view`, `hint-tooltip-view` - shown on every press or hover, tiny
  subtrees.
- `field-input-view` - too small to be worth it.

Check: the project compiles.

### 7. Editor views and the settings-screen tabs

**a. The resource editors.** Add the override to `ShapeEditorView`, `ThemeEditorView` and
`EffectEditorView` (`Assets/Code/Services/GameEditor/ViewsUnmanaged/Resources/`).

- `ThemeEditorView` holds a `ColorWheelView`. Grep that file for `ColorCommitted`.
- If it subscribes to `ColorCommitted`, call `FlushPendingCommit()` on that wheel first thing in
  `HideImpl`, as in step 5.
- If it only uses `ColorChanged` (expected), nothing more is needed.

**b. `UnsavedChangesView`.** Add the override.

**c. Tabs adopted by `LevelSettingsView`.** Its adopt list is around `:172-212`.

- Opt in every adopted view EXCEPT `level-resource-conflict-view` (`LevelResourceConflictView`).
- Those tabs are switched by `ButtonMaskGroupWrapper`, which calls `Show`/`Hide`, so an unselected tab
  now leaves the panel while the screen is open.
- Before opting each one in, run this check on that view's own file:
  - If it contains `IsDisplayedInHierarchy(` without a `panel` check next to it, skip that view.
  - List every skipped view in the report.

**d. Tabs adopted by `EditorSettingsView`.** The adopted views are at `:74-87`, plus `community-view`,
bound at `:121`. Opt them in: `EditorLevelsView`, `EditorCreateLevelView`, `LibraryView`,
`CopyLevelView` and `CommunityView`. Apply the same `IsDisplayedInHierarchy(` check as in 7c.

**e. Guard `EditorSettingsView.Tick`.** This is a pre-existing bug. The tab's own `IsVisible` stays
true while the whole screen is closed, so `LoadingImageView.Tick` runs every frame. Change it to:

```csharp
public void Tick()
{
    if (!IsVisible) return;
    _levelsView.Tick();
}
```

Do NOT opt in these:

- `ResourceConflictView` / `LevelResourceConflictView`. The resolver `ScreenIsDisplayed`
  (`ResourceConflictView.cs:242`) walks `host.parent`, and a detached host has none, so the editor
  host would always win. `ViewsUnmanaged/CLAUDE.md` already says so.
- `NotificationView`, and every docked panel and tab: the hierarchy, the inspector tabs, the timeline
  tabs and `input-camera`.

Check: the project compiles.

### 8. Tests

In `Assets/Code/Services/Shared/Tests/ViewDetachTests.cs`, add two cases. Use the file's existing
three attributes (`[Author(Metadata.Author.Vertoker)]`, `[Category(Metadata.Category.Self)]`,
`[Category(Metadata.Category.Normal)]`) and its `DetachingProbeView` and `Host(...)` helpers.

- `HostPanel_WhileDetached_AnswersForTheParentItWasTakenFrom`:
  - host a `DetachingProbeView`, `Initialize`, `Hide`;
  - assert `IsDetached` is true;
  - assert `HostPanel` equals the parent element's `panel`.
  - Both are null in an EditMode test with no panel. The assertion still pins that the property reads
    the parent rather than throwing on the detached root.
- `HostPanel_WhileAttached_IsTheRootsOwnPanel`:
  - same setup, `Show` instead of `Hide`;
  - assert `HostPanel` equals `view.Root.panel`.

### 9. Correct the finding document

In `Docs/Plans/UI_PANEL_COST_PLAN_COMPLETED.md`, "What is done" and "What is left":

- "Ten windows opted in" becomes the real list: the twelve from Context plus what this plan added.
- "nine cases" becomes the current `ViewDetachTests` count.
- The census counters line gains `BH.UI.DetachedViews`.
- Delete the bullet "The two settings screens ... Same question, more of it". Both have been opted in
  since the first pass.
- The `beat-view` bullet: it is now opted in, via `IsOnScreen` and `FlushPendingCommit`.
  - Also correct its facts: the poll is `_visibilityPoll`, not `_hiddenRetry`.
  - `BeatTimelineView` has no `.Every(...)` arrow sync.
- Remove the stale line numbers of `EditorScreen.uxml` (`:1836`, `:1851`) rather than updating them.
- Add one line under "What is left": "The rollout is `UI_PANEL_DETACH_ROLLOUT_PLAN_COMPLETED.md`; what it
  deliberately skipped is listed there."

## Verification

1. **Compile.** `read_console` shows no `error CS`. If the console is empty and a test run reports
   `total: 0`, read `Library/Bee/tundra.log.json`.
2. **Tests, Pinpoint assemblies** (`Docs/TESTING.md`): `Services.Shared.Tests` and
   `Services.GameEditor.Tests`. Everything passes, and the `Services.Shared.Tests` total is two higher
   than before the run.
3. **By hand, by the author.** Editor Play mode; turn on Settings > Interface > profiling statistics
   (`stats_profile`) so the overlay prints `elements N (H hidden)`.
   - **Menu:** note N and H. Open and close Settings, then Quick Setup. H must not grow after they
     close.
   - **Editor, idle, no window open:** H must be lower than before this plan. Read it before pulling
     the change, or from `git stash`.
   - **Beat window:**
     - Open it, drag the R slider, and close the window within a quarter of a second of letting go.
     - Reopen it: the new colour stays, and one undo step exists for it.
     - With the Beat tool on Marquee, close the window, select some beats elsewhere and press Escape.
       The selection is not cleared.
   - **Level Settings:** switch through every tab. Each renders fully on first open, and History
     timestamps keep updating while that tab is up.
   - **Resource conflict:** import a level whose resources clash with the open level's.
     - With Level Settings open, the dialog appears inside Level Settings.
     - With it closed, the dialog appears over the editor.
   - **Error report:** trigger an exception, e.g. the console command that throws, if the build has
     one. Otherwise ask the author. The error window opens.
   - **Theme editor:** edit a colour and close within the settle. The colour is kept.

## Execution notes (2026-09-30)

- Steps 1-9 landed. `ColorWheelView` had meanwhile moved to `Assets/Code/Shared/UI/` (the
  colliders-only plan); step 3's edit is there.
- **Skipped in 7d: `CommunityView`.** Its tab is not shown through the `CommunityView` instance:
  `EditorSettingsView` registers it by NAME (`_buttonGroupWrapper.Add(Root, "community",
  "community-view")`), and that overload wraps the element in a second, plain `View`. Opted in,
  `CommunityView.Initialize` would detach the element and nothing would ever reattach it - the
  wrapper only writes `display`, so the tab would stay empty. Opting it in needs the tab registered
  through the instance first.
- Skipped by the 7c/7d `IsDisplayedInHierarchy(` check: none. The two views with deferred work on
  the scheduler (`LevelHistoryView`, `RawView`) pass it; that work waits for the next show.
- Step 9: the finding document's real count is fifteen first-pass views (the Context list), not
  twelve; 57 views are opted in now.
- Verification step 2 could not run on 2026-09-30: the Editor was blocked by a compile error in
  another session's file (`GamePlayer/Tests/CollidersOnlyMathTests.cs(72,13): CS1654`).

## Verification run (2026-10-17)

- Step 1: no `error CS` in the console after a forced refresh.
- Step 2, Pinpoint assemblies `Services.Shared.Tests` + `Services.GameEditor.Tests` (`1_very_easy`
  … `4_hard`): 2537/2537 passed, 16.5 s. Pinpoint `ViewDetachTests`: all fourteen cases pass, both
  `HostPanel` cases among them. The "two higher than before" comparison was not possible any more -
  the baseline total from before the plan was never recorded.
- Step 3 (by hand) is the author's and has not been done.

## Out of scope

- Docked panels, inspector tabs and timeline tabs. That is virtualization, a separate job.
- `ContextMenuView`, the tooltips, `loading-screen` and `field-input-view` (see step 6).
- The resource conflict views (see step 7).
- Menu, Game and Sandbox screens (`LevelsView`, `level-view`, `game-pause-view`,
  `game-result-screen`, ...). After `SettingsView` detached, the menu's hidden mass is about 36
  elements, not worth the risk.
- `UINavigationService`'s three log flags. Turning them off depends on whether the report they were
  turned on for is closed, which is the author's call.
- The Beat strip's playhead. `BeatTimelineView` never writes its `TimeArrowDrawer` from `PlayData`, so
  it probably does not follow playback. That is a possible pre-existing bug, not this plan's.
