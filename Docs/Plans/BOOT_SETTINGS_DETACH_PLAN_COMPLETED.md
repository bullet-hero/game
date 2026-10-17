# Boot: keep the settings screen out of the panel's first frame

## Goal

`settings-screen` is out of the panel from the moment the tree is built until `RootScope.Build`, so
the first frame's binding pass and style pass no longer walk the 694 elements of a screen nobody has
opened.

## Context

**Gate: this plan runs only after `Docs/Plans/BOOT_PROPERTY_BAG_WARMUP_PLAN.md` is `_COMPLETED`,
and only if its step 0 below says it is still worth it.** The author asked for both, warm-up first;
the warm-up removes most of what made the first frame's bindings slow, and what is left for this plan
is a smaller remainder whose size is measured first.

### Where settings stands today

- `Root.uxml`'s `overlay-host` instances `SettingsScreen.uxml` as `settings-screen`, authored
  `display: none`. It is 694 of the tree's 1016 elements and 342 of its 361 `LocalizedString`
  bindings.
- `SettingsView` already opts into `DetachWhenHidden`
  (`Assets/Code/Services/Root/Views/SettingsView.cs`, ~line 429), so once it is initialized its
  subtree is out of the panel whenever it is closed; `View.Initialize` detaches a view authored hidden
  right after `InitializeImpl` (`Assets/Plugins/SimpleUITK/View.cs`). Steady state is already right.
- **The first frame is the gap.** The tree is built inside the first `UIElementsUpdatePanels`
  (`PreUpdatePanelRenderers`), the same call then runs `UpdateRuntimeBindings`, `UpdateStyle` and
  layout over everything attached, and only afterwards, in `PostLateUpdate` of that frame,
  `RootScope.BuildWhenPanelReady` calls `Build()`, whose `SettingsView.Initialize` detaches it.
  Traced on the phone (2026-10-17, `Docs/Issues/BOOT_TIME_HISTORY.md`, "Inside the first frame"):
  `Process Binding Requests` 535 ms (254 ms of it two localization bundles, the rest unmarked) and
  `UIElements.UpdateStyle` 105 ms for the whole tree, besides the property bags the warm-up plan
  takes away.

### The approach

`ScreenPanel.OnUIReload` receives the root as soon as `PanelRenderer` has built it - before that
frame's binding pass. It removes `settings-screen` from the hierarchy there and remembers its parent
and index. `RootScope.BuildWhenPanelReady` puts it back right before `Build()`, so the container's
`root.Q("settings-screen")` and the 14 sub-view lookups inside it (`ConfigureSharedUI`) find exactly
the tree they find today; `SettingsView.Initialize` then detaches it again inside the same `Build()`
call, before any later panel update. **Everything from `Build()` on sees the same state as today.**

Rejected: cloning `SettingsScreen.uxml` on first open. It would also take `SettingsView.Initialize`
and its adopted sub-views off the boot (139 ms + 35 ms `Hide`, traced), but it means registering the
settings screen and its 14 sub-views against a tree that does not exist at `Build()`, across
`ConfigureSharedUI`'s whole block - a different plan, if this one's numbers ever ask for it.

### What must not break

- Settings opens from the menu (`StartMenuView`), the pause menu, the result screen, Quick Setup and
  the launch argument `MenuEntryPoint` resolves (~line 78), with every tab and every adopted panel
  working (`Docs/Architecture/SETTINGS_SCREEN.md`).
- **Sibling order inside `overlay-host`**: settings sits first there, under Quick Setup, the
  dangerous-action dialog and the hints (`Root.uxml` comments). Restoring by the recorded index puts
  it back exactly; nothing else is added to `overlay-host` between the reload and `Build()`.
- A reload that builds a NEW tree before `Build()` (normal startup traffic, `ScreenPanel` comment)
  must defer the new tree's element, not restore the old one.
- If `Build()` never runs (`PanelReadyFrameBudget` error), settings stays out - acceptable, nothing
  can open it then anyway.

## Files

Modified:
- `Assets/Code/Services/Root/Utils/ScreenPanel.cs`
- `Assets/Code/Services/Root/RootScope.cs` (one line in `BuildWhenPanelReady`)
- `Docs/Architecture/COMPOSITION.md`, `Assets/Code/Services/Root/Utils/CLAUDE.md`,
  `Docs/Issues/BOOT_TIME_HISTORY.md`

Created:
- `Assets/Code/Services/Root/Tests/DeferredRootsTests.cs`

## Steps

### 0. The gate

Take the post-warm-up trace (`Temp/boot-after-trace/run1.atrace.txt` from the warm-up plan's step
6, or capture a new one: `python Helpers/Profiling/boot_trace.py capture Temp/boot-settings-before-trace --runs 1 --trace`)
and run:

```
python Helpers/Profiling/boot_trace.py under <trace> "PreLateUpdate.UIElementsUpdatePanels" --depth 3
```

The first `PreLateUpdate.UIElementsUpdatePanels` is the first frame's. Add `Process Binding Requests`
minus its `AssetBundle.asset` children, `Update Binding`, and `UIElements.UpdateStyle`. **If the sum
is under 150 ms traced, stop**: write the numbers into this file, rename it
`BOOT_SETTINGS_DETACH_PLAN_CANCELLED.md`, and report. Otherwise go on, and keep the numbers for step 6.

Also capture how long opening Settings costs today, for step 6's comparison: with the phone on the
menu, the author starts `python Helpers/Profiling/boot_trace.py capture Temp/settings-open-before --runs 1 --trace`
and taps Settings once the menu is up (within the 16 s window), then
`python Helpers/Profiling/boot_trace.py calls Temp/settings-open-before/run1.atrace.txt "BH.View.Show SettingsView"`
and the `under ... "PreLateUpdate.UIElementsUpdatePanels"` of the frame after it (read it off
`tree --from <show time> --to <show time + 1>`).

### 1. The defer/restore helper (pure, testable)

In `ScreenPanel.cs`, add a nested or file-level internal type that does the tree surgery on plain
`VisualElement`s, so it can be tested without a `PanelRenderer`:

```csharp
    /// <summary> Subtrees taken out of a tree and put back where they were. </summary>
    internal sealed class DeferredRoots
    {
        private readonly List<(VisualElement Element, VisualElement Parent, int Index)> _taken = new();

        /// <summary> Removes every named element found under <paramref name="root"/>, remembering
        /// where it was. A name not found is skipped. Forgets any earlier, unrestored set. </summary>
        public void Take(VisualElement root, IReadOnlyList<string> names)
        {
            _taken.Clear();
            foreach (var name in names)
            {
                var element = root.Q(name);
                var parent = element?.hierarchy.parent;
                if (parent == null) continue;

                _taken.Add((element, parent, parent.hierarchy.IndexOf(element)));
                element.RemoveFromHierarchy();
            }
        }

        /// <summary> Puts every taken element back at its index, last taken first. </summary>
        public void Restore()
        {
            for (var i = _taken.Count - 1; i >= 0; i--)
            {
                var (element, parent, index) = _taken[i];
                parent.hierarchy.Insert(Math.Min(index, parent.hierarchy.childCount), element);
            }

            _taken.Clear();
        }

        public int Count => _taken.Count;
    }
```

(`using System; using System.Collections.Generic;` as needed.)

### 2. `ScreenPanel` uses it

- A constant list with a short comment above it, pointing at `Docs/Architecture/COMPOSITION.md`:

```csharp
        // Out of the panel until the container is built, so the first frame's binding and style passes
        // skip them; their views detach them again in Initialize. COMPOSITION.md, "ScreenPanel".

        /// <summary> Root-level subtrees kept out of the first frame. </summary>
        internal static readonly string[] DeferredUntilBuilt = { "settings-screen" };

        private readonly DeferredRoots _deferred = new();
```

- In `OnUIReload`, after `root.StopLabelValueEchoes();` and before the `if (!_built) return;`
  line, when `!_built`: `_deferred.Take(root, DeferredUntilBuilt);`. (A reload with a new version
  before `Build()` replaces the set: `Take` clears first.)
- A public method:

```csharp
        /// <summary> Puts the subtrees kept out of the first frame back, for the container to
        /// find. </summary>
        public void RestoreDeferred() => _deferred.Restore();
```

### 3. `RootScope` puts them back

In `BuildWhenPanelReady`, directly before `Build();`:

```csharp
            // Back before the container queries them; SettingsView detaches its own again in Initialize.
            _panel.RestoreDeferred();
```

### 4. Tests

`Assets/Code/Services/Root/Tests/DeferredRootsTests.cs`, namespace `BH.Services.Root.Tests`, the
three attributes on each, **`Normal`** (UI Toolkit elements):

- `Take_RemovesTheNamedElement` - a host with children `a`, `settings-screen`, `b`; after `Take`,
  the host has `a`, `b`, and `Count` is 1.
- `Restore_PutsItBackAtItsIndex` - the same tree; after `Take` then `Restore`, the host's children
  are `a`, `settings-screen`, `b` again and `Count` is 0.
- `Take_SkipsAMissingName` - no element of that name: nothing removed, `Count` 0, `Restore` is a no-op.
- `Take_Again_ForgetsTheEarlierSet` - `Take` on tree 1, then `Take` on a fresh tree 2: `Restore`
  puts back tree 2's element and leaves tree 1 untouched.
- `DeferredUntilBuilt_NamesAnElementOfRootUxml` - `Hard` (reads a file): every name in
  `ScreenPanel.DeferredUntilBuilt` appears as `name="<name>"` in `Assets/UI Toolkit/UXML/Root.uxml`
  read as text (`SettingsTabLayoutTests` is the pattern).

### 5. Compile and run

As the warm-up plan's step 5: refresh, Bee log on `total: 0`, grep the edited files, **Pinpoint**
`BH.Services.Root.Tests.DeferredRootsTests`, then **Pinpoint assemblies** `Services.Root.Tests`.

Editor Play mode (the author's unless granted): the menu comes up; Settings opens from the menu with
every tab populated (General, Audio, Graphics, Interface, Controls with its device panels,
Keybindings, Game Editor with the MCP foldout, Other with storage/cloud/profile rows, Profile);
closes; opens again. `SettingsView.IsDetached` is true while closed (`execute_code`, resolving
nothing: read it through the Editor only if the author grants it, else skip).

### 6. After, on the phone (a new Debug build: the author's)

Repeat step 0's boot trace and the Settings-open trace on the new build.

Expected:
- First frame: `Update Binding` count about 19 (was 361); `Process Binding Requests` minus bundles and
  `UpdateStyle` together down by most of step 0's sum.
- milestones over three runs: `first render` minus `scene` smaller than the warm-up plan's step 6.
- Opening Settings: the `BH.View.Show SettingsView` call and the following frame within 20% of step
  0's - the first open now pays what every open already paid, since `DetachWhenHidden` reattaches it
  on every show.

**Stop conditions**: Settings opens empty, a tab is missing its rows, or the open cost grows more than
20% - report with the trace numbers; do not keep settings attached "for now". The first frame's
`Update Binding` still near 361: `OnUIReload` runs AFTER that frame's binding pass, which this plan
assumed and did not measure - report it; do not move the detach elsewhere.

### 7. Record and document

- `Docs/Issues/BOOT_TIME_HISTORY.md`: step 0 and step 6 numbers side by side; the "Open" bullet
  "`SettingsScreen.uxml` attached in the first frame" becomes done, with the gain.
- `Docs/Architecture/COMPOSITION.md`, the `ScreenPanel` paragraph: one or two sentences - what
  `DeferredUntilBuilt` is, that `OnUIReload` takes those subtrees out and
  `RootScope.BuildWhenPanelReady` restores them right before `Build()`, so the container sees the
  tree it always saw.
- `Assets/Code/Services/Root/Utils/CLAUDE.md`, the `ScreenPanel` line: add "keeps
  `DeferredUntilBuilt` out of the first frame; `RestoreDeferred` must run before `Build()`".

## Verification

| Check | Expected |
|---|---|
| Step 0 | the gate sum recorded; stop under 150 ms traced |
| Step 4-5 tests | Pinpoint and Pinpoint assemblies pass, numbers as returned |
| Step 5 Editor | Settings opens with every tab populated, twice |
| Step 6 first frame | `Update Binding` about 19 calls |
| Step 6 Settings open | within 20% of step 0 |

## Out of scope

- Creating `SettingsScreen` on first open, and taking `SettingsView.Initialize` off the boot (see
  "The approach").
- The other authored-hidden overlays (`error-screen`, `stats-overlay`, `benchmark-overlay`,
  `loading-screen`): 11-13 elements each.
- The two localization bundles loaded synchronously by the first binding: still loaded by the
  remaining 19 bindings.
- The stale "The Controls tab's panels ... adopted by SettingsView" comments left in `GameScope.cs`
  (~line 57) and `EditorScope.cs` (~line 380), which describe registrations that now live in
  `RootScope.ConfigureSharedUI`. A separate one-line cleanup, not this plan.

## Execution, 2026-10-17

The warm-up plan failed and was reverted (`BOOT_PROPERTY_BAG_WARMUP_PLAN_FAILED.md`), so the gate's
"after the warm-up" premise is gone; the author asked for this plan anyway.

Step 0 on the trace of the build WITHOUT the warm-up (`Temp/boot-before-trace`, 2026-10-17): first
frame `Process Binding Requests` 446 ms minus 198 ms of `AssetBundle.asset` = 248, `Update Binding`
681, `UIElements.UpdateStyle` 96 - **about 1025 ms traced, the gate passes.**

What the missing warm-up changes, from the UXML (`Root.uxml` 336 bindings, 19 outside settings):
`Foldout`, `Slider`, `FloatField`, `Tab` and `HintTooltipButton` are bound ONLY inside
`SettingsScreen.uxml`; `Toggle`, `DropdownField`, `IntegerField` are bound in settings and in the
menu's screens, `TextField` in the menu only. With settings deferred, those five types build their
property bags on the FIRST Settings open, and the menu's first binding frame builds the menu's own.
Step 6's "Opening Settings within 20%" therefore cannot hold for the first open.

**Author's call:** accept the one-off cost. Step 6's Settings-open expectation becomes: the FIRST
open may cost up to the five bags more (about 300-400 ms traced) and is reported as measured; every
LATER open stays within 20% of step 0's.

Steps 1-5 as written. `DeferredRootsTests` 5/5; Pinpoint assemblies `Services.Root.Tests` (no
`5_extreme`) 259/259; `CommentLimitTests` 1/1. Editor Play mode, through `execute_code`: before any
open `SettingsView.IsDetached` is true; after `Show()` the screen is back at `overlay-host` index 0,
nine localized tabs, every `Toggle` labelled (the nine empty labels are the status lines code fills);
hide, show, hide again detaches each time.

Step 6, the same phone. Step 0's Settings-open baseline came from the warm-up build (it opens a screen
built at boot, as the old build did). Results and the A/B control (`DeferredUntilBuilt` empty, the
same tree) are in `Docs/Issues/BOOT_TIME_HISTORY.md`, "The settings screen out of the first frame":
- first frame `Update Binding` 19 calls ✓;
- step 0's sum 1025 → 430 ms traced ✓;
- menu 0.44 s sooner (median of 8 against 8). The plan's "smaller than the warm-up plan's step 6"
  has no reference any more; the A/B replaces it;
- first Settings open 202 → 559 ms traced, once (the author's accepted cost). LATER opens were not
  measured on the device - the screen cannot be tapped from `adb` here (the game surface does not
  screenshot); by construction they are unchanged, since `DetachWhenHidden` already reattached it on
  every show.

The author checked Settings by hand on the phone, every tab and a second open: all working. Completed.
