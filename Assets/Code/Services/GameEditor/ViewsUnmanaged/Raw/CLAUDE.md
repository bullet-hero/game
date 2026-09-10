# CLAUDE.md — Assets/Code/Services/GameEditor/ViewsUnmanaged/Raw

Read `Assets/Code/Services/GameEditor/CLAUDE.md` first — it carries the composition root, the folder index and the assembly-wide conventions. This file is folder-local.


## ViewsUnmanaged/Raw/

the Level Settings **Raw** tab: the whole persisted model as one tree of
  `[JsonProperty]` slots (`GameEditor`'s `Raw/` folder is the domain half — read its CLAUDE.md section
  first, especially the note on why nothing here validates anything). Four things about this UI are
  decisions rather than accidents:
  - **It is a `ListView` over a FLAT list of visible rows, not a `TreeView`**, and that is not taste:
    `TreeView.SetRootItems` wants the whole tree materialized up front, and the Raw tree over a real
    level is every field of every keyframe of every object. `FrameHierarchyView` can afford a `TreeView`
    because it only ever shows one frame's objects. Here both the reflection work and the element count
    stay proportional to what is on screen — the timeline drawers' rule, in a stock container.
  - **Rows are hand-built rather than cloned from a `.uxml`** (the same call `LevelRulesView`'s journal
    rows make): a row assembled once per POOLED element has nothing to lay out in UI Builder, and a
    template would need a serialized slot on `EditorSettings` that must be assigned by hand before the
    tab works at all. One element type, because `ListView.makeItem` is a single factory and two pooled
    element types break recycling.
  - **A row owns ALL THREE editing controls from creation** (`RawFieldFactory`: a `Toggle`, a
    `DropdownField` and a `TextField`), and a bind only decides which one is displayed. Building the
    matching control on demand was the obvious first shape and the wrong one: a `ListView` recycles its
    elements, so a control created per bind is rebuilt on every scroll AND on every switch in or out of
    Edit Mode — visible as the row flickering and as a focused field losing focus the moment the mode
    changed. **Read-only is the same row with its controls hidden**, falling back to the summary label;
    there is no separate "start editing this field" button and no per-node editing set.
  - **Keyboard: all four arrows are handled here, by necessity.** `EditorScope.ConfigureUI` calls
    `UIFocusUtils.DisableFocusNavigation` on the whole panel, which swallows `NavigationMoveEvent` —
    exactly the event UI Toolkit's own `KeyboardNavigationManipulator` drives a collection view off, so
    `ListView`'s built-in up/down does not exist in this project. `RawView` registers one `KeyDownEvent`
    on the TAB (not the list, so focus anywhere inside it works) in the capture phase, guarded by
    `UIFocusUtils.IsEditingText` so a focused field keeps its caret keys. Up/down walk the visible rows,
    right unfolds then steps IN, left folds then steps OUT. The selection is remembered as the NODE,
    never as a row index — every expand, collapse and structural edit renumbers the visible list.
  - **A versioned aggregate root shows `(v1.0)` beside its name**, in its own dimmed label rather than
    appended to the name text: it describes the FILE's structure — which envelopes the level is split
    into (`GameEditor`'s `RawVersionUtils`) — not the field, and reading as loudly as the name would say
    otherwise. Absent rows hide the label outright so it costs no width.
  - **`UXML/Utils/RawStyle.uss` exists for exactly one reason**: the default runtime theme hovers a
    collection item with a near-white background, which leaves the project's light text unreadable, and
    a `:hover` state is the one thing an inline style cannot express. It reuses the hierarchy tree's own
    two colours (`--color-background-hovered` / `--color-background-checked`).
  - **Everything that can outlast a frame yields.** The first expansion chunk runs inline so a
    five-field object opens in the same frame; a dictionary of a hundred thousand objects walks chunk by
    chunk and stops after `RawRules.ChunksPerExpansion`, leaving the rest behind a `… +N more` row. One
    `CancellationTokenSource` per visibility, so a closed tab loads nothing in the background.
  - **The override dot is session state, not a prefab override** (`Models/RawTouchedPaths`): filled
    means "this field was rewritten in this session", hollow means "something under this was". Without
    the second one a change three levels down a collapsed branch is invisible and a session looks empty.
    `HasChanges` off the same set is what makes `Apply` **absent** rather than disabled with nothing to
    commit — an empty commit is a level swap pushed onto the undo stack for no reason.
  - `RawAddView` is the `+` modal, generated per opening from the target slot (candidate types, a key
    row only for a dictionary, and the new element's own LEAF fields through the same
    `RawFieldFactory` the tree uses — anything nested keeps its default and is edited in the tree).
    It lives in `LevelSettingsScreen.uxml` rather than `EditorScreen.uxml` because that screen is a
    sibling instance drawn OVER the editor screen: a modal declared on the other side opens underneath
    it, which is the same effect `LevelSettingsView.OnOpenGeneratorRequested` closes the screen to
    avoid. That is also why the disclaimer here is a permanent in-tab banner rather than the shared
    `DangerousActionView`, which is unreachable from this screen. There is **no confirmation checkbox**
    — the banner is always on screen, and a tickbox that has to be found before the one button below it
    becomes usable is a step, not a warning.
