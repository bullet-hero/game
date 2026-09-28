# Nested Prefab Mode - a context stack

## Goal

A prefab placed inside another prefab's template can be opened for editing from inside the session
that is already editing the outer one, and closing it returns to the outer template rather than to
the level.

## Context

`Docs/FIXES_3.md` carries this as a Hard item and records that "the reason it was forbidden is no
longer remembered". It IS remembered, in the code - `PrefabModeService.cs:91-102`:

> Nested Prefab Mode isn't supported in v1 - there's no context stack, so Exit always returns
> straight to the level, not to whichever outer prefab was being edited. Refusing to re-enter while
> already active is safer than silently losing that outer context.

So the restriction is not about the data model. **The model, the materializer, the expander and all
three timelines already handle a prefab inside a prefab**, with tests to prove it
(`PrefabExpandParityTests.Expand_ReproducesWhatTheMaterializerWrote_ForANestedTemplate`,
`PrefabFlattenResyncTests`, `PrefabPackUtilsTests`); `PrefabTimelineView.cs:300-302` says in as many
words that "prefab inside a prefab needs nothing of its own here". The one missing piece is the
session stack, and `PrefabModeService.CanEnter`'s `!IsActive` is the placeholder standing in for it.

What this must not break:

- **Prefab Mode stays a self-contained data editor.** It still repoints
  `GameData.ActiveObjectScope`/`ActivePrefabId` and builds no synthetic `Level` and no isolated undo
  stack. A push and a pop are both just another repoint.
- **Selection stays cleared across every transition.** That is a recorded decision
  (`PrefabModeService`'s header): an id selected in one scope is meaningless in another. What IS
  restored on a pop is the Prefab timeline's own *highlight*, which is per-template and the thing the
  author will otherwise have to hunt for again.
- **`ExpansionService` hands out a different fold state per scope, resolved on read off
  `GameData.ActivePrefabId`.** Every transition must still call `NotifyFoldScopeChanged()`, exactly
  once, or the folding surfaces draw by a state they were not built with.
- **`ModeChanged` keeps its `bool` payload and its meaning ("is a session active now").** Every
  existing subscriber (`PrefabTimelineView`, `InspectorPrefabView`, `InspectorPrefabModeView`,
  `EditorView`, `EditorSoundService`) then keeps working: a pop from depth 2 to depth 1 emits `true`,
  which is what makes the timeline rebuild at the new top, and only a pop to depth 0 emits `false`.
- **`ActivePrefab` / `ActivePlacement` keep meaning "the one being edited right now"** - i.e. the top
  of the stack. Around 25 read sites depend on that and none of them change.

## Files

Created:

- `Assets/Code/Services/GameEditor/Models/PrefabModeFrame.cs`
- `Assets/Code/Services/GameEditor/Models/PrefabModeStack.cs`
- `Assets/Code/Services/GameEditor/Tests/PrefabModeStackTests.cs` (+ its `.meta`, which Unity writes)

Modified:

- `Assets/Code/Services/GameEditor/Services/PrefabModeService.cs`
- `Assets/Code/Services/GameEditor/Timelines/PrefabTimelineView.cs`
- `Assets/Code/Services/GameEditor/Inspector/InspectorPrefabView.cs`
- `Assets/Code/Services/GameEditor/Views/EditorView.cs`
- `Assets/Code/Services/Shared/GameData.cs` (one comment)
- `Docs/Editor/PREFAB_MODE.md`
- `Assets/Code/Services/GameEditor/Services/CLAUDE.md`
- `Assets/Addressables/Strings/Strings.csv` + the string table (through the `localization-sync` skill)
- `Docs/FIXES_3.md` (tick the item)

Not modified, and worth knowing: `LevelPrefabsView.cs:219/226`, `EditorView.cs:925`,
`EditorView.cs:1467` and `FrameHierarchyView.cs:381` already ask `CanEnter`, so they start offering
the nested case the moment `CanEnter` stops refusing it. No edit needed there.

## Steps

### 1. `PrefabModeFrame` - one open session

New file `Assets/Code/Services/GameEditor/Models/PrefabModeFrame.cs`, namespace
`BH.Services.GameEditor.Models`. A plain class (not a struct - `Highlight` is written while the frame
sits in the stack):

- `public PrefabId PrefabId { get; }`
- `public Prefab Prefab { get; }`
- `public PrefabObject Placement { get; }` - may be null, exactly as `ActivePlacement` may be today
  (a session opened from the resource list has no placement to attribute itself to).
- `public ObjectId? Highlight { get; set; }` - what the Prefab timeline was highlighting in this
  template when the author descended out of it. Null when nothing was.
- Constructor takes the three readonly ones.

XML doc on the type: one frame is one open template; the stack of them is the thing that used to be
missing and is why nesting was refused.

### 2. `PrefabModeStack` - the pure half

New file `Assets/Code/Services/GameEditor/Models/PrefabModeStack.cs`, same namespace. Plain C#, no
Unity types, no DI - this is the part that gets unit-tested, because `PrefabModeService` cannot be
constructed in an EditMode test (`EditorPanelsService` takes views and a `VisualElement` root).

- `private readonly List<PrefabModeFrame> _frames = new();`
- `public int Depth => _frames.Count;`
- `public bool IsActive => _frames.Count > 0;`
- `public PrefabModeFrame Top => _frames.Count > 0 ? _frames[^1] : null;`
- `public IReadOnlyList<PrefabModeFrame> Frames => _frames;` - outermost first, which is the order
  the breadcrumb reads.
- `public bool Contains(PrefabId prefabId)` - linear over `_frames`, the depth is bounded by 8.
- `public bool CanPush(PrefabId prefabId)` - `Depth < PrefabRules.MaxInheritanceLevel &&
  !Contains(prefabId)`.
- `public void Push(PrefabModeFrame frame)`, `public PrefabModeFrame Pop()` (null at depth 0),
  `public void Clear()`.

Two `//` blocks above the type, and they are the fundamental part of this file:

- **A template already on the stack may not be pushed again.** Not a safety belt against a crash - a
  template that transitively places itself is illegal data (`GraphRule.PrefabCycle`), and on legal
  data descending into a template that is already open is a navigation loop with no bottom: the
  author would push A → B → A → B and each pop would return to a copy of a scope they already have
  open. The refusal is what makes `Pop` a return rather than a guess.
- **The depth bound is `PrefabRules.MaxInheritanceLevel` (8) and is the SAME bound the format
  already carries**, not a second one invented here: a stack of open templates IS a chain of
  placements, so anything the materializer refuses to nest the editor must refuse to descend into.

### 3. `PrefabModeService` - hold the stack instead of three fields

`Assets/Code/Services/GameEditor/Services/PrefabModeService.cs`.

3.1 Replace the three pieces of local state with the stack, keeping the public surface:

```csharp
private readonly PrefabModeStack _stack = new();

public bool IsActive => _stack.IsActive;
public int Depth => _stack.Depth;
public IReadOnlyList<PrefabModeFrame> Frames => _stack.Frames;
public PrefabObject ActivePlacement => _stack.Top?.Placement;
public Prefab ActivePrefab => _stack.Top?.Prefab;
```

`IsActive` stops having a private setter; `ActivePlacement`/`ActivePrefab` stop being assigned. Their
XML docs stay accurate word for word (`ActivePlacement` is still "the placement Prefab Mode was
entered through", now of the innermost session) - extend each with "of the innermost open session".

3.2 Rewrite `CanEnter(PrefabId)`, replacing `!IsActive`:

```csharp
public bool CanEnter(PrefabId prefabId)
{
    return prefabId.IsEnabled() && _gameData.ValidLevel
                                && _gameData.Level.Resources.Prefabs.ContainsKey(prefabId)
                                && _stack.CanPush(prefabId);
}
```

`CanEnter(PrefabObject)` is unchanged. `PrefabRules` is in `BH.SDK.Utils`, already imported.

3.3 Replace the `// Nested Prefab Mode ... isn't supported in v1` block above `CanEnter` with what is
true afterwards: nesting is supported through the stack; what `CanEnter` still refuses is a template
already open further out and a descent past `PrefabRules.MaxInheritanceLevel`, both for the reasons
in step 2. **Keep the second paragraph of that comment verbatim** - the one explaining that a
`PrefabId` is the whole entry condition and a placement is not part of it. It is still true, and the
sentence about a template reachable only from inside another one is now describing the ordinary
route rather than a workaround, so re-word only that clause.

3.4 Rewrite `Enter` as a push:

```csharp
private void Enter(PrefabId prefabId, PrefabObject placement)
{
    if (!CanEnter(prefabId)) return;

    var prefab = _gameData.Level.Resources.Prefabs[prefabId];

    _transitioning = true;
    _selection.DeselectAll();
    _keySelection.DeselectAll();

    _stack.Push(new PrefabModeFrame(prefabId, prefab, placement));
    _gameData.SetActiveScope(prefab);

    _panels.SetBottomPanelTab(BottomPanelTab.Prefab);
    _panels.SetRightPanelTab(RightPanelTab.Prefab);
    NotifyFoldScopeChanged();
    _modeChanged.OnNext(true);
    _transitioning = false;
}
```

The template is still resolved out of the level's own dictionary rather than taken from the caller -
keep that comment.

3.5 Rewrite the exit side as a pop, with a public "all the way out" beside it:

```csharp
/// <summary> Closes the innermost session, returning to the template that opened it - or to the
/// level when it was the only one. </summary>
public void ExitPrefabMode() => PopTo(_stack.Depth - 1);

/// <summary> Closes every open session at once, returning straight to the level. </summary>
public void ExitAllPrefabModes() => PopTo(0);
```

`PopTo(int depth)`:

- returns immediately when `depth >= _stack.Depth` or `!IsActive`;
- clamps a negative `depth` to 0;
- sets `_transitioning = true`, clears both selections **once**, then pops until `_stack.Depth ==
  depth`;
- repoints the scope: `_gameData.SetActiveScope(_stack.Top.Prefab)` when the stack is not empty,
  `_gameData.ResetActiveScope()` when it is;
- sets the bottom panel tab to `BottomPanelTab.Level` **only when the stack became empty** - a pop to
  another template stays on the Prefab tab, which is where that template is drawn;
- `NotifyFoldScopeChanged()`, then `_modeChanged.OnNext(IsActive)` - one emission per call, whatever
  the number of frames popped;
- `_transitioning = false`;
- finally, when the stack is not empty and `_stack.Top.Highlight is { } id`, `RequestHighlight(id)`.

That last line is the point of the whole feature and its ordering is the same one `OpenAndHighlight`
already relies on: `ModeChanged` is synchronous, so the timeline has rebuilt at the new top before
the highlight is requested.

3.6 The highlight bridge, inbound. `PrefabModeService` cannot reference `PrefabTimelineView` (the
view already depends on `InspectorView`, which is a cycle), which is why `RequestHighlight` exists in
the first place. The return direction gets the same treatment - a method the view calls, not a
reference the service holds:

```csharp
private bool _transitioning;

// The RETURN LEG of the RequestHighlight bridge, and it exists so a pop can put the author back
// where they were. PrefabTimelineView owns the highlight and cannot be referenced from here, so it
// reports the highlight it just set and this records it on the frame that owns it. Reports made
// while _transitioning are DROPPED: entering and leaving both make the view clear its highlight as
// part of rebuilding, and that clear would otherwise erase the very frame the pop is about to
// restore.

/// <summary> Records what the Prefab timeline is highlighting in the innermost open template. </summary>
public void ReportHighlight(ObjectId? objectId)
{
    if (_transitioning) return;
    if (_stack.Top is not { } frame) return;
    frame.Highlight = objectId;
}
```

3.7 Update the type's XML doc: the "isolated from the rest of the editor" paragraph stands; add that
sessions now nest, that the stack is the state, and that the pop restores the outer template's
highlight while selection is still cleared on every transition.

### 4. `PrefabTimelineView` - report the highlight, draw the chain

`Assets/Code/Services/GameEditor/Timelines/PrefabTimelineView.cs`.

4.1 In `HighlightObject` (around `:619`), after `_highlightedId = objectId;`, call
`_prefabModeService.ReportHighlight(objectId);`.

4.2 In `ClearHighlight` (around `:636`), after `_highlightedId = null;`, call
`_prefabModeService.ReportHighlight(null);`.

Both are unconditional - dropping a report during a transition is `PrefabModeService`'s job, not the
view's, and splitting that decision across the two files is how it rots.

4.3 In `Rebuild` (around `:300`), the title becomes the chain. Build it from
`_prefabModeService.Frames`, outermost first, joining each frame's display name with `" › "`:

```csharp
_title.text = _text.Get("editor_prefab-timeline_title", PrefabModeNames.Chain(_prefabModeService.Frames));
```

Add `PrefabModeNames` as a small internal static helper beside `PrefabModeStack` in
`Assets/Code/Services/GameEditor/Models/`, with `Chain(IReadOnlyList<PrefabModeFrame>)` and
`NameOf(PrefabModeFrame)`. `NameOf` is the rule the two call sites already share and now must not
diverge on: `string.IsNullOrEmpty(frame.Prefab.Root.Name) ? frame.PrefabId.ToString() :
frame.Prefab.Root.Name`. At depth 1 `Chain` returns exactly what the label showed before, so the
localized string keeps its single `{0}` and no key changes.

4.4 Leave `Close` calling `ExitPrefabMode()` - "Save & Close" now closes one level, which is what the
button is next to.

### 5. `InspectorPrefabView` - stop greying "Edit Prefab" inside a session

`Assets/Code/Services/GameEditor/Inspector/InspectorPrefabView.cs:134`:

```csharp
_editPrefab.SetEnabled(!IsMulti && template != null && _prefabModeService.CanEnter(Object));
```

`isEditingThis` at `:130` is unchanged - it compares against `ActivePlacement`, which is the innermost
frame, so the button pair still swaps for the placement actually being edited and for no other.

Rewrite the `// Nested Prefab Mode isn't supported` sentence in the comment block at `:119-124`: the
button is now disabled only when this particular template cannot be pushed (already open further out,
or the depth bound), and the reason it is disabled rather than hidden is unchanged.

### 6. `EditorView` - the toolbar status shows the chain and leaves entirely

`Assets/Code/Services/GameEditor/Views/EditorView.cs`.

6.1 `RefreshPrefabModeStatus` (`:1172`): replace the single-name format argument with
`PrefabModeNames.Chain(_prefabModeService.Frames)`. The inactive branch is unchanged.

6.2 `OnPrefabModeStatusClicked` (`:1248`): `_prefabModeService.ExitAllPrefabModes();`.

6.3 Extend the comment above `RefreshPrefabModeStatus` with the split that now exists and is not
guessable from either call site: **the toolbar status leaves Prefab Mode entirely, the Prefab tab's
"Save & Close" leaves one level.** The toolbar one names the level it returns to; the tab one sits
beside the template it closes.

### 7. `GameData` - one comment

`Assets/Code/Services/Shared/GameData.cs:111-116`. The block says `PrefabModeService` "keeps its own
local `ActivePlacement`/`ActivePrefab` for breadcrumb/UI-label purposes only". Still true, but say
what they are now: the top of its own session stack, sessions nest, and `ActivePrefabId` is the
innermost one. `ActivePrefabId is null exactly when ActiveObjectScope == Level.Game` stays true at
every depth and stays in the comment.

### 8. Tests

New `Assets/Code/Services/GameEditor/Tests/PrefabModeStackTests.cs`, namespace
`BH.Services.GameEditor.Tests`. Every test carries `[Author(Metadata.Author.Vertoker)]`,
`[Category(Metadata.Category.Self)]` and one difficulty category (`VeryEasy` for the first three,
`Easy` for the rest). Follow `TimelineToolModeServiceTests.cs` for shape, and give the fixture an XML
doc saying what the stack is for.

1. `Empty_IsInactiveAndHasNoTop` - `Depth == 0`, `IsActive` false, `Top` null, `Pop()` null.
2. `Push_MakesItTheTop` - one push: `Depth == 1`, `Top.PrefabId` is it, `IsActive` true.
3. `Pop_ReturnsToTheOuterFrame` - push A, push B, pop → `Top.PrefabId` is A and `Depth == 1`.
4. `CanPush_RefusesATemplateAlreadyOpen` - push A, `CanPush(A)` false, `CanPush(B)` true.
5. `CanPush_RefusesPastTheInheritanceLimit` - push `PrefabRules.MaxInheritanceLevel` distinct ids,
   assert the last push was allowed and `CanPush(oneMore)` is false. Assert against the constant, not
   against a literal 8.
6. `Highlight_IsPerFrame` - push A, set `Top.Highlight`, push B, assert `Top.Highlight` is null, pop,
   assert A's highlight came back unchanged.
7. `Clear_EmptiesEveryFrame` - push three, `Clear()`, `Depth == 0`.

Minting ids for the test: `PrefabId` and `ObjectId` are SDK primitives - mint them the way the
existing prefab tests already do (`Assets/Code/Core/Tests/PrefabFlattenResyncTests.cs` is the nearest
example); do not invent a second convention. A `PrefabModeFrame` needs a `Prefab`; `Placement` may be
null, and these tests should pass null for it to keep the fixture free of object graphs.

### 9. Localization

Two strings assert the opposite of what will be true. Do this through the `localization-sync` skill -
it is one of the three standing MCP exceptions and it carries the traps (`Strings.csv` is patched as
BYTES, and a text round trip reflows every multi-line value). Read `Assets/Addressables/CLAUDE.md`
first, as that folder's rule requires, before touching either.

- `hint_editor_prefab-mode_body` (record at `Strings.csv:269`): the line
  `<color=#E8B04B><b>Warning:</b></color> nested Prefab Mode is not supported yet` becomes a
  statement of how it works - templates open on top of each other, "Save & Close" returns to the one
  that opened this one, and the same template cannot be opened twice at once. Both `en` and `ru`;
  keep the `<color=#E8B04B><b>…</b></color>` markup shape the rest of the record uses, but this is no
  longer a Warning - use the `<color=#5EC8C8><b>Tip:</b></color>` form the guide article uses for a
  neutral note.
- `guide_workflow_reuse` (the line at `Strings.csv:3809`): `nested prefabs work, but editing a nested
  template while already editing another one does not` becomes "nested prefabs work, and so does
  editing one from inside another". Both languages.

No new keys. `editor_prefab-timeline_title` and `editor_prefab-mode_active` keep their single `{0}`
and now receive the joined chain.

### 10. Docs

10.1 `Docs/Editor/PREFAB_MODE.md`, the `PrefabModeService` section. Replace the "Nested Prefab Mode …
isn't supported - `CanEnter` refuses to re-enter while already active" sentence with the stack: a
push per session, `ExitPrefabMode` pops one and `ExitAllPrefabModes` pops all, the two refusals that
remain (already open, past `PrefabRules.MaxInheritanceLevel`) and why each. Add that the outer
template's **highlight** is restored on a pop while selection is still cleared on every transition,
and that this is what `ReportHighlight` is for. In the paragraph below it, the clause saying a
template placed only inside another "was otherwise unreachable … which `CanEnter` refuses" must be
re-worded: the resource list's per-row "Edit" is now a convenience, not the only way in.

10.2 `Assets/Code/Services/GameEditor/Services/CLAUDE.md` - its `PrefabModeService` line says nesting
is unsupported. One sentence, pointing at `PREFAB_MODE.md` for the rest.

10.3 `Docs/FIXES_3.md` - tick `- [ ] **A prefab inside a prefab** cannot be edited.` and replace the
"reason … no longer remembered" body with what was actually found and done, in the shape the ticked
items above it use: the reason was the missing context stack, the stack now exists, and the two
refusals that remain.

## Verification

Run after step 8 and again after step 10 (a docs-only edit cannot break a test, but the localization
step in between touches assets).

1. **Compile.** `refresh_unity`, **wait for the domain reload to finish** before anything else - a
   test run started on top of it is killed. If the console comes back empty with `total: 0`, the
   assembly never compiled and the real `error CS` lines are in `Library/Bee/tundra.log.json`, not in
   the console.
2. **Pinpoint.** `run_tests` on `PrefabModeStackTests` - 7 tests, 7 passed. Report the numbers the
   tool actually returned.
3. **Pinpoint assemblies.** `run_tests` over `BH.Services.GameEditor` and `BH.Core` (EditMode,
   excluding `5_extreme`), per `Docs/TESTING.md`. Compare the totals against a run made BEFORE step 3 -
   the count must go up by exactly 7 and nothing that passed before may fail. A total that DROPS
   means a `Write` overwrote an existing file; check `git status` for `M` where you expected `??`.
4. **`EditorFrameUtilsTests`** must still pass - it is the one existing test that touches
   `PrefabModeService`'s surface (through `ActivePlacement`).

### By hand, in the Editor

The suite cannot answer any of this.

1. Open the editor on a level that has a prefab placed inside another prefab's template. If there is
   none: place prefab B in the level, select it, Ctrl+G to pack it into a new template A, then open A.
2. Inside A, select the nested placement of B → hierarchy row menu → **Open in Prefab**. The Prefab
   tab must redraw as B's template, the breadcrumb must read `A › B`, and the object you pointed at
   must be highlighted.
3. Press **Save & Close**. You must land back in **A**, not in the level, with the placement of B
   highlighted exactly as you left it - that is the whole feature.
4. Press the toolbar's Prefab Mode status. You must land in the level, with the level timeline drawn
   and the Prefab tab showing its "Not editing a Prefab" placeholder.
5. Re-enter A, descend into B, and try to open A from inside B (place A in B's template first if it
   is not there). The Edit/Open entry points must be greyed or absent, not crash - that is the
   already-open refusal.
6. Fold a parent inside A, descend into B, come back out. A's fold state must be exactly as you left
   it, and the level's timeline must show the placement's children folded as the level's own state
   says - that is `NotifyFoldScopeChanged` firing on both legs.
7. Create an object inside B at depth 2. It must land inside B's template, parented to B's highlighted
   row, and must NOT appear in A or in the level.
8. Undo repeatedly from depth 2 back past the entry. Edits are one flat undo stack by design, so
   undoing an edit made in A while standing in B is expected to work and to leave you where you are;
   what must not happen is a scope change or an exception.

## Out of scope

- **Restoring the level's SELECTION on the final exit.** Selection is deliberately cleared on every
  transition and this plan keeps that. Only the per-template highlight is restored.
- **An isolated undo stack per session.** Prefab Mode has never had one; operations target
  `GameData.ActiveObjectScope` and that does not change here.
- **A clickable breadcrumb.** The chain is a label. Jumping to an arbitrary outer frame by clicking
  its name is a reasonable next feature and is not this one; `PopTo(int)` is written so that it takes
  one call, which is the whole preparation this plan makes for it.
- **A tooltip explaining a greyed "Edit Prefab".** A runtime tooltip is not drawn by
  `VisualElement.tooltip` in this project and needs `TooltipRouter`/`TooltipView`; that is its own
  piece of work.
- **`PrefabMaterializer.WouldCreateCycle` is dead code.** It is called from nowhere in the solution;
  the comment at `PrefabTimelineView.cs:755` claims the picker cycle-checks through
  `PrefabSelectorView`, which no longer exists (the picker is `SearchPickerView` +
  `PrefabSearchProvider`), and neither `PrefabSearchEntries.Collect` nor
  `InspectorPrefabView.OnPrefabPicked` filters a template that would create a cycle - so a prefab
  cycle is currently only reported after the fact by `LevelGraphAnalyzer`. **This is a real,
  separate bug.** It is not fixed here and this plan does not depend on it: `PrefabModeStack`'s
  `Contains` refusal makes an illegal cycle un-descendable regardless. Record it in
  `Docs/FIXES_3.md` rather than fixing it inside this plan.
- **Migrations.** Nothing here touches the on-disk format; rule 11 does not come up.
