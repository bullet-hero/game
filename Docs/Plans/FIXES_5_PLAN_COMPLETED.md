# Fixes, round 5

**Status:** the Easy and Medium buckets are DONE (2026-09-22) and two more items closed without a
change. The three Hard items were closed by the author as well (recorded 2026-09-23), so nothing
in this file is open. Every item below carries
its measured cause rather than a guess - the reconnaissance was done before any of it was written.

The author's fifth pass over the in-game editor, written the same way as
`Docs/Plans/FIXES_4_PLAN_COMPLETED.md`. Like `TODO-TRIAGE.md` this is a **queue, not a plan** - it
sorts the items by how a session should approach them, and an item becomes a plan in `Docs/Plans/`
only when someone takes it and it needs steps.

Three buckets, and the bucket decides the working mode:

| Bucket | Mode | Batching |
|---|---|---|
| [Easy](#easy--auto-mode-one-batch) | auto | all of them in one pass |
| [Medium](#medium--plan-mode-one-batch) | plan mode | one plan covering the whole bucket |
| [Hard](#hard--one-plan-each) | plan mode | **one plan per item**, never merged |

Decisions the author made while the queue was being written: deselect wants **shortcuts**, not
another button; the effect picker needs a **None** option; export overwrites **by id**; a tooltip
moves into a window past **300 characters**.

## Closed without a change

- [x] **New levels are already horizontal.** `LevelSettings` assigns
      `Orientation = LevelOrientation.Horizontal` in both constructors, `LevelOrientation.Horizontal`
      documents itself as the default, and no generator under `Generators/` or `Interop/` assigns
      `Orientation` at all - a new level inherits it. Pinned by
      `OrientationMathTests.ResolveLock_WithTheShippedDefaults_FreesEverythingButTheLevelAndTheEditor`;
      the design record is `Docs/Issues/ORIENTATION_HISTORY.md`.
- [x] **The collapse rung on a freshly opened level is the author's own setting, not a bug.**
      `EditorInterfaceSettings.ResetOwn` gives `Partial` to both surfaces - that is what `FIXES_4`
      closed, and it noted then that "an existing `settings.json` keeps its old values". The file on
      this machine holds `hierarchy_expansion: 2` (Collapsed) and `timeline_expansion: 0` (Expanded),
      the old pair. `ExpansionService.OnSettingsChanged` applies a moved rung immediately, so the two
      dropdowns under Settings → Game Editor → Interface are the whole answer.

## Easy - auto mode, one batch

Localized, single-surface changes. No design decision left to make.

- [x] The Delete button overflows its row in all four library modals. The button is `btn1` carrying
      an `icon-image`, so its content is `max(icon 34, text 30) = 34`, plus 20 padding, 8 border and
      4 margin - **66px** of outer height inside a `fixed-item-height="60"` whose usable area is 48.
      A size modifier beside `.btn1` (`padding: 2px; border-width: 2px; margin: 2px` → 46px) on the
      Delete button of `EffectLibraryItem`, `ThemeLibraryItem`, `ColliderLibraryItem` and
      `PrefabLibraryItem`. Row heights stay; the in-level lists are unaffected at 90.
      *Shipped as `.btn1--item`, the modifier a `.btn1` takes when it has to fit a fixed-height list
      row. Named for the job rather than for the modals, since the next list with the same problem
      will not be a library.*
- [x] A `?` beside a control must not be able to scroll a settings list sideways. The cause is
      already written down in the comment above `.field1` in `Style.uss`: the hint button is 54px
      plus 8 of margin and carries `flex-shrink: 0`, so a neighbour whose `min-width` is still `auto`
      makes the row's minimum wider than the panel. Audit every control class that appears beside a
      hint button for `min-width: 0`, and add `horizontal-scroller-visibility="Hidden"` to the
      editor's own ScrollViews the way `SettingsScreen.uxml` already does on every one of its own.
      The `min-width` is the fix; the attribute is the backstop. Both.
      *The audit found exactly two classes missing it - `.dropdown1` and `EditorStyle.uss`'s
      `.picker-btn`, the inspector's reference button, which holds a resource name of any length the
      author cares to type and sits in the one panel the report named. `.toggle1`, `.field1`,
      `.slider1` and `.dropdown2` already carried it. 23 ScrollViews took the backstop; the
      timelines' own three were left alone, since they scroll horizontally on purpose.*
- [x] `--autosave on/off`, optional - unset means the user's setting. Five points: the nullable field
      and constructor in `LaunchArgs`, a `case` plus an on/off reader in `LaunchArgsParser` (**not**
      inside the "run options apply to `--game` only" block - this one is about the editor), the
      hand-written argument list in `LaunchArgsScriptable`'s tooltip, the table in
      `Docs/LAUNCH-ARGUMENTS.md`, and `AutosaveService.Tick`, which reads
      `Args.Autosave ?? settings.Autosave`. The project spells bool arguments as a pair of flags
      (`--checkpoints` / `--no-checkpoints`) and this one deliberately does not - the author asked
      for a value.
      *The exemption from the "run options apply to `--game` only" rule is the part worth
      remembering, and it is written on the field itself: the others override a control the player
      is standing in front of, this one overrides a saved setting no screen on the way to the editor
      shows. It overrides for the process and never writes the setting back. Ten parser cases.*
- [x] The effect picker offers no **None**, which is what "I cannot pick anything" turned out to
      mean: `EffectSearchProvider` never overrides `CollectFixedOptions` and
      `InspectorObjectEffectView` passes no extra options, so `EffectId.Null` is unreachable once a
      value is set. Add the fixed option, following whichever domain already draws a "(none)" cell
      rather than inventing a second shape for it.
      *Offered by the CALLER rather than by the provider, which is what `SearchFixedOption`'s own
      header asks for and what the Shape and Texture rows in the same file already do - a generator
      parameter asking for an effect is not obliged to accept None. New subtitle key
      `editor_search-option_no-effect`.*

## Medium - plan mode, one batch

Cross-surface behaviour: one gesture, one load order, one keybinding pair. They share few files but
all three are about something firing at the wrong moment.

- [x] **A double click near the timeline's edge drags the object a layer up and eats the click.** One
      cause covers every half of it: the edge-scroll delay (0.3 s) is shorter than the double-click
      window (0.35 s), and `BeginEdgeScroll` is armed at pointer-down, before the drag threshold. A
      second click held inside the 48px band therefore starts the view scrolling under a stationary
      pointer; `UpdateDrag` recomputes its delta from `WorldToLocal`, so the delta grows on its own,
      crosses the 4px threshold, and the pointer-up commits a lane change instead of raising the
      click. Arm the edge scroll where the drag is actually recognised, not at pointer-down.
      *One moved call: `BeginEdgeScroll` now fires from `UpdateDrag`, inside the branch that flips
      `_dragging` true. That makes the two states exclusive - a gesture is either still a click or
      already a drag, and only a drag can scroll - and the 0.3 s delay keeps doing the job it was
      added for, starting from the moment the drag is recognised instead of from the press.*
- [x] **Switching levels inside the editor leaves the timeline and the object list stale.** Two
      independent holes. `PlayerService.InitLevel` emits `LevelInitialized` one line *before* it sets
      `levelInitialized = true`, and every surface that guards on that flag - the hierarchy's
      `UpdateFrame` among them - returns early and never rebuilds, while `LevelTimelineView` survives
      because it happens to guard on a different flag. Separately, `PrefabModeService` subscribes to
      nothing and `EditorService.DisposeLevel` never resets the active scope, so a prefab session
      outlives the level it belongs to and the Pfb tab rebuilds against a dead template.
      *The flag moved above the event rather than the event below `Restart`, which keeps
      `LevelInitialized` ahead of the `LevelStarted` that `Restart`'s Stop/Resume pair raises. The
      prefab half went the other way round from what the queue proposed: calling
      `ExitAllPrefabModes` from `EditorService` WOULD have closed a VContainer cycle - EditorService
      to PrefabModeService to EditorPanelsService to EditorSettingsView to EditorLevelsView and back
      - so `PrefabModeService` subscribes to `PlayerService.LevelDisposed` instead, which is a Root
      service and fires while the old level is going away rather than after the new one arrived. It
      became `IInitializable, IDisposable` in the process and now disposes its three Subjects.*
- [x] **Shortcuts for "drop the selection" and "leave Prefab Mode".** Both already have working
      buttons - `multi-select-status` clears all four selection domains including keys, and three
      separate buttons leave Prefab Mode - but neither has a key. Escape only clears under the
      Marquee tool and otherwise opens the editor settings. The existing
      `EditorCommandIds.SelectionSummary` command is the one to hang the first shortcut on; it has a
      null `ShortcutId` today.
      *`Ctrl+Shift+A` and `Ctrl+Shift+E`, both `Category.Selection`. Exit needed a command of its own
      (`EditorCommandIds.ExitPrefab`) since a shortcut reaches nothing else here. Three keys rather
      than one: a `ShortcutEntry` builds its own `LabelKey` out of its id, which no scanner can
      follow, so the catalog rows needed `settings_keybindings_editor_deselect` and
      `settings_keybindings_editor_prefab_exit` as well. Recorded in `KEYBINDINGS.md`, including why
      neither is Escape.*

## Hard - one plan each

Every item here gets its **own** plan in `Docs/Plans/`. Do not merge them.

- [ ] **What "missing" means for a resource, and how a dead reference reads.** The author asked for
      two things - an effect whose resource is gone should say so, and a timeline clip holding a dead
      reference should draw in a different colour (red, but not a shouting one). Both are the same
      question, because the concept barely exists: the runtime falls back to `EffectState.Default`
      *by design*, the only real status is the Effect tab's brief line, and the object box merely
      greys its fields. Shapes are the one resource with a `(missing)` placeholder; textures, audio
      and prefabs have nothing. The timeline half is mechanically ready - `GetItemTint` with the set
      collected in `RebuildFromLevelState`, the way `_prefabTaggedIds` and `_inactiveIds` already
      are, and a code-side tint rather than a new field in `EditorSettings.asset`. What needs
      deciding first is the answer for every resource kind at once, and the editor/runtime
      disagreement about game presets, which the inspector does not resolve and the renderer does.
- [ ] **Export to the library becomes Update when the entry already exists.** Decided: overwrite by
      `EffectId`. `SaveEffect` throws outright today and has no overwrite path; the library is keyed
      by Guid rather than by name, so the author's "an effect with that name" and the model disagree
      and that has to be said out loud. The row cannot tell whether an entry exists without fetching
      the library, which only the browser modal does. Overwriting library content is destructive and
      has no undo, so it needs its own policy - confirmation, what happens to a copy already imported
      elsewhere - and the same answer has to cover themes, shapes and prefabs, whose export is
      identical.
- [ ] **Tooltips past 300 characters move into hint windows.** Measured over `Strings.csv`: 251
      tooltips, median ~100 characters, longest 718; the threshold catches about sixteen, headed by
      screen orientation, vsync, window mode and render scale. The mechanism is ready - swap
      `HintTooltipButton` for `HintWindowButton` and replace the single entry with a `_header` /
      `_body` pair. What makes it a plan is the text: a sentence written as a tooltip reads badly as
      a window, so sixteen texts have to be split into a title and a body in two languages, in the
      author's own voice, and pushed through the full localization round trip.
