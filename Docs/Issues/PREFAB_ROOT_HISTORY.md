# A prefab template owns its root

> **Status:** built and shipped; recorded 2026-09-13. Its "a placement has no length of its own"
> section was reversed on 2026-09-17 — see the dated subsection inside it.

**BUILT.** `ObjectId.PrefabRoot` (-3) used to be a sentinel standing in for an object that did not
exist: it meant "attach to this prefab's root" while pointing at nothing, and
`PrefabMaterializer.RemapParents` translated it into the placement at materialization time. It is an
ordinary reference now — `Prefab.Root` is a real `RectObject`, always present, whose own `ObjectId`
IS that value, and **a placement is its materialization**.

## What this bought, and what it cost

The redundancy it removes has no other cure: packing a group node used to yield
placement → node → children, two grouping nodes in a row, with no "merge a node into its parent"
operation anywhere to undo that by hand. The values an author had put on the node ended up one level
inside rather than on the thing the pack left selected.

What it costs is the item below labelled **the linchpin**: every template-owned field of a placement
is now rewritten from the root on every resync, so a placement that has been dragged keeps its
position only through a `Modification`. Get that wrong and a placement stops being movable at all.

## Why this shape

- **It removes a special case instead of adding one.** With a real root the translation in
  `RemapParents` is the same, but the thing on the other end exists and can be authored. `Null` as a
  parent still resolves to the same place, since "no parent in this template" and "attached to its
  root" describe one arrangement; the difference is which of the two an author SAID.
- **It is uniform across all five object types.** A pack always wraps, and the wrapper is a real,
  editable, always-present object — so a Shape as the selection's root is not a worse case than a
  Rect, which is what the promotion approach could never fix (`PrefabObject : RectObject` carries the
  rect half and nothing else: `ShapeObject` adds six fields, `TextObject` ten, `EffectObject` one).
- **Nothing disappears from the hierarchy.**
- **Nesting does not grow.** `ObjectDepthUtils.GetTemplateDepth` walks `Objects.Values` alone and
  stops on `ObjectId.PrefabRoot` without incrementing, so every existing cap still holds — see the
  one condition below.

## `Root` is a FIELD on `Prefab`, never an entry in `Prefab.Objects`

This is the condition the depth claim rests on, and it is stated on the member itself.
`MaterializePlacement` mints one outer copy per entry in `Objects`; a root living in that dictionary
would be minted as an ordinary object UNDER the placement — a second transform, a second node, one
extra level of depth per placement. As a field it is copied onto the placement itself, once, outside
the loop.

The consequence that shapes the editor: **nothing that resolves an `ObjectId` through
`scope.Objects` can see the root.** `BH.SDK.Utils.ObjectScopeExtensions`
(`TryGetObject`/`GetObject`) is the one place that resolution happens for the surfaces that must —
the three operation bases, the inspector's id→object resolver, and Prefab Mode's highlight. The many
loops that ENUMERATE a scope's contents deliberately do not go through it: they ask a different
question, and the root is not content but what content hangs off.

## What the template owns and what the placement owns

`BH.SDK.Utils.PrefabRootUtils` is this table as code, and it is in the SDK because there are **two**
consumers that only stay correct together: the edit-time `PrefabMaterializer` and the load-time
`PrefabVirtualizationUtils.Expand`. `Core` can reach the SDK; the SDK cannot reach `Core`.

| field of the root | owner | note |
|---|---|---|
| `Positions`, `Rotations`, `Scales` | **template** | |
| `Sizes`, `AnchorsMin`, `AnchorsMax`, `Pivots` | **template** | |
| `Name` | **template** | a placement is named after the thing it places |
| `ObjectId` | neither | always `ObjectId.PrefabRoot` |
| `Span` | neither | NOT READ by anything — see below |
| `Active` | placement | the template's root is always `true` |
| `Layer` | placement | the template's root is always `0` |

**Every positional track goes into the template, and that is a deliberate departure from Unity.**
Unity treats a prefab instance's root transform as per-instance and does not even record it as an
override. Here the opposite is required: a `PrefabObject` frequently has no parent at all, or is
pinned into a place where its TRS keyframes are the content — so a template that dropped them would
lose authored information every time one was made. Nothing is thrown away; divergence between two
placements is expressed as `Modifications`.

**No frame offset is applied to the root**, and that asymmetry is worth knowing because it is the
exact shape of the bug `ApplyPlacementFrameOffset`'s own header is about: an inner object's span is
local to the template's timeline and has the placement's start added back, while the root has no span
anybody reads and the placement's own span is the anchor being added. Shifting anything there would
count the origin twice.

## Three things the model had to answer that the design did not

- **The root's `ObjectId` is `ObjectId.PrefabRoot`.** An earlier reading left it `Null`, and
  `RuleObjectIdValid` reported every template in the corpus — correctly, since a `RectObject`'s
  identity must be user-space. Worse, its `Fix` wrote `ObjectId.MinLevel` (1) into the slot, which
  collided with a real template object and produced **6853 `PrefabRemapBroken` graph findings** on one
  Afterbeat corpus level. So the rule is contextual now, exactly as narrowly as
  `RuleParentObjectIdValid` already was: `PrefabRoot` is legal as an identity inside a template and
  nowhere else, and what stops an inner object claiming it is `Prefab.Objects`' own
  `RuleDictionaryKeyMatches`.
- **`Root.Active`/`Root.Layer`/`Root.ObjectId` are pinned by one OBJECT rule**,
  `RulePrefabRootFixed` (Warning, with a `Fix`). A property rule cannot do it: those members live on
  `RectObject`, shared by every object in the format, so a rule there would have to be true of every
  object rather than of this one slot. It is also the only thing that can say "and THIS slot must
  hold exactly `PrefabRoot`" — `RuleObjectIdValid` sees one value and no path.
- **`Root.Span` IS THE TEMPLATE'S TIMELINE, and the rule pins half of it.** It was read by nothing
  at first, with `Prefab.FrameDuration` beside it as the length and `Prefab` implementing
  `IFrameScope` to declare that — two spellings of one fact, free to drift the moment either was
  written without the other, and a `RectObject` in that slot carrying a `Span` nothing read was
  exactly the shape a later reader assumes means something. So the field went and the span took over:
  its **duration** is the template's whole timeline, its **start** is `FrameRules.MinFrame` and its
  anchors are none, both pinned by `RulePrefabRootFixed`, whose `Fix` carries the duration through
  rather than resetting it. `IFrameScope` was deleted with the field — "an object scope that also
  carries a timeline" was a category with exactly one member — and `Prefab` is a plain
  `IObjectScope`. `PrefabRootUtils.SetTemplateLength` is the one writer, so the pinned half is
  spelled once.

  Three consumers had to stop asking a type for its timeline and start reading the root's span:
  `RuleContext.ForRoot`/`WithScope` (which take the concrete `Prefab` now),
  `ContentRemoverGenerator`/`SpanFitGenerator`, and the editor's own
  `FrameSpanContextService`/`CreateObjectOperation`/`GeneratorsView`. The validation GENERATOR had to
  as well: it decided whether to emit `context = context.WithScope(this)` by looking for the marker
  interface, and now names the one concrete type (`ValidationSpecFactory.PrefabScope`) — which is a
  `BH.SDK.Roslyn.dll` rebuild, not just a source edit.

## A placement has no length of its own

Making `Root.Span` the template's timeline answered a question that had no good answer before:
**changing a template's length changed nothing about the placements of it.** The length was only a
default read at placement time (`OpLevelObjectPrefabPack`), so every existing placement kept whatever
duration it was created with, and nothing recorded that the two were meant to agree.

Three shapes were considered and one chosen:

1. **The duration is the template's, always** — `ApplyRoot` writes it onto the placement on every
   materialize and every load, the placement keeps its own start and anchors, and editing a
   placement's length is refused. *Chosen.*
2. The same, plus a new `ModificationFields` entry for the duration alone, so a placement could keep
   a length of its own without an ordinary drag freezing it. Rejected as a field id and an override
   surface bought for a divergence nobody asked for.
3. A one-shot propagation inside `OpLevelUpdatePrefabResource.Redo`/`Undo`. Rejected: it leaves a
   level saved with mismatched durations mismatched, and nothing anywhere says they should agree.

What (1) costs, and it is the only cost: **a placement cannot be resized.** The level timeline's
edge-drag declines to build the operation, the inspector greys Duration and End
(`FrameSpanView.SetLengthEditable`, disabled rather than hidden — both numbers stay worth reading),
and `OpLevelObjectSpan` refuses that half however it is reached, because a shortcut and the command
palette go through neither view. Only the length is refused: the start is still the placement's, so
moving one is ordinary, and the refusal compares against the length the object HAS rather than one
cached on the way in, which is what makes Undo pin the same number Redo did.

`ModificationFields.Span` is deliberately NOT in `IsPrefabRootField`, so there is no override to
lose and no second way to say it.

### 2026-09-17 — shape 2 was built after all, and what asked for it

**The divergence nobody had asked for turned out to be the level timeline's own two span tools.**
Edges (the edge drag) and Scissors (the cut) both need a placement that can keep a length of its
own, and Scissors additionally needs two placements to tile one span.

Shape 1 stands unchanged: `ApplyRoot` still writes the template root's duration onto every placement
on every materialize and every load, and changing a template's length still moves every placement
that has not diverged. What shape 2 adds is the override that wins afterwards, since
`ApplyModifications` runs after `ApplyRoot` in both consumers:

- **`ModificationFields.PlacementDuration` (0x0502)**, root-keyed, carried by
  `PrefabObject.PlacementDuration` — a DERIVED property (`Span.FrameDuration` in, `WithDuration`
  out) marked `[JsonIgnore]` + `[GenerateModelIgnore]`, so neither codec writes it and the file still
  holds the duration exactly once, in `sp`. Reverting it is an ordinary override removal, which is
  what puts a placement back on its template's length.
- `OpLevelObjectSpan` records it **only when the written duration actually differs** from the one the
  object has. A move records nothing, which is what keeps the propagation in shape 1 alive for every
  placement nobody has trimmed.
- `ModificationFields.Span` stays out of `IsPrefabRootField`. A whole-span override would restate the
  start and beat the next ordinary move, which is still the reason it was excluded.
- The generator gate had to move with it: `ModificationTableGenerator.Unaddressable` refused a member
  with no `[JsonProperty]`, and that test was never quite the right question — what has to be
  saveable is the MODIFICATION, not the member. A `[GenerateModelIgnore]` property is admitted now;
  the setter check did not relax.

Beside it, and the reason the cut works at all, **`PrefabObject.PlacementOffset` (key `off`) opens
band 0x05**: how many frames into its template a placement starts playing. It is a plain authored
field, not an override — where the LENGTH is the template's with an override on top, the IN-POINT is
the placement's own and always was, since there is nothing on the root to copy it from. It moves
everything the template contributes: every materialized copy's span (both `ApplyPlacementFrameOffset`
twins subtract it) and the placement's own instance origin (`PlacementTrimMath.InstanceSpan`, read by
`RectInstance`), so the placement's root-copied tracks and the children it places stay in step.

`Span.StartFrame - PlacementOffset` is therefore the number every frame a placement contributes is
measured from, and it is what the two gestures preserve: a start-trim moves both by the same delta,
and a cut gives the right half a deeper in-point in exchange for its later start. That is why
neither writes a single per-child override, and why an anchored child needs no special case - an
anchor moves a resolved edge and never an authored one. The bound is
`PlacementOffset <= Span.StartFrame - MinFrame`, enforced in `PlacementTrimMath.ClampOffset` rather
than by a property rule, because below it a copy's span start falls under frame 1 where `FrameSpan`
clamps silently.

One cost worth stating: **`PrefabFlattenUtils.Flatten` now rebases the flattened object's keys** by
the in-point and drops what falls outside the span. A flatten of an untrimmed placement (offset 0) is
untouched, but flattening one that was cut is the one lossy edge of this design.

The rename that came with the work also dropped two shortcut ids (`editor.tool_trim` /
`editor.tool_blade` became `editor.tool_edges` / `editor.tool_scissors`), so any rebinding of those
two in a player's `settings.json` reads back as the default. Pre-release, per Rule 11.

## What making the root a real object then owed the rest of the editor

Six things read "the root is not an object" through code that never mentioned it, and each one
surfaced only once a template actually had a root with a span:

- **`FrameSpanFitMath` never fitted a top-level template object at all.** Its parent probe was
  `scope.Objects.ContainsKey(parentId)`, and the root is a FIELD - so `PrefabRoot` read as "no
  parent" and fell into the branch that deliberately leaves a ROOT object unbounded (running past
  the end of a level is legal). Inside a template that branch is wrong: there is exactly one root
  object, `Prefab.Root`, and everything else hangs off it. Both lookups go through
  `ObjectScopeExtensions.TryGetObject` now, which is the one place that knows the root answers to an
  id. The symptom was an anchored child drawn longer than the template it lives in - the anchor had
  nothing to follow.
- **`PrefabTimelineView` drew authored spans** where `LevelTimelineView` draws resolved ones
  (`TryResolve`). With the fix above those are the same question, so it asks it the same way.
- **A pack rebased spans but not layers.** Every span moves onto the template's own timeline with
  the offset handed back for the placement to carry; the packed roots kept the layers they had in
  the level while the placement stayed on zero. The draw order came out right - an effective layer
  is the sum of the chain and the placement contributed nothing - but every number inside the
  template was the level's rather than the template's, i.e. the root was not accounted for. The
  lowest packed root now lands on the root's own layer and the offset goes to the placement, exactly
  mirroring `GetMinStartFrame`; a child is untouched, its `Layer` already being a distance from its
  own parent.
- **The parent picker offered two rows for one arrangement.** "No Parent" (`Null`) and "Prefab Root"
  (`-3`) resolve to the same place inside a template, and one of them was named for a state the root
  makes impossible. One row now, writing the id that says it.
- **A layer search reported the root's lane free.** `LayerMath.CollectUsedGlobalLayers` sweeps
  `Objects`, which is right for every other question it answers and wrong for this one - the Prefab
  timeline draws the root on lane zero, so the first object created inside a template was stacked
  onto the root's own row. The root is added to the sweep by hand, with the same overlap test as
  everything else.
- **A creation still positioned itself from the playhead.** That is the correct answer for a ROOT
  object in a level, which is bounded by nothing and therefore has no edge to follow; inside a
  template it dropped the object in the middle and left both edges to be dragged out by hand. A new
  object with a parent OBJECT now spans it, anchored at both ends, and inside a template that parent
  is the root even with the reference left unset - `CreateObjectOperation.ResolveNewSpan` resolves
  the id before asking for a span, for the same reason everything else here does.

And one that the root did not cause but that only a template exposes: the **"Resolved" foldout**
showed a full block of "unavailable" rows plus a note explaining that a template plays no frames of
its own. The foldout is hidden inside Prefab Mode and the note deleted with it.

One more thing the root changed without touching the root: **the prefab TINT**. It means "still
exactly what the template says", and the Local timeline answered it with "the bound object is a
placement, therefore yes" - true only while nothing was ever written onto a placement from a
template. `PrefabRootUtils.ApplyRoot` writes the seven tracks on every resync now, and dragging or
keyframing the placement records an override against that (the linchpin section below), so a
placement the author had taken over went on drawing in the colour that says they had not. All three
timelines ask `Services.GameEditor`'s `PrefabTintRules` now - one rule, and the per-track half of it
is "some placement owns this track and has stored no override for it", which covers a materialized
child and a placement's own half in the same sentence.

## Packing a placement is refused, opening it is offered

`PrefabPackService.CanPack` already refused a placement's materialized CHILDREN; it refuses the
**placement itself** now too. Wrapping a template in another template is legal in the format and is
never what "make a prefab of this" meant — the author pointed at something that already IS a prefab.

The complement is exact, and that is the point: an object that may be packed belongs to no template,
an object that may be OPENED belongs to one. `PrefabModeService.TryResolveOpenTarget` (and its
selection form) answers the second, for the placement and for its children alike, and every surface
that offered packing offers **Open Prefab** in its place — the hierarchy row menu, the viewport menu
and the command palette (`EditorCommandIds.OpenPrefab`). No surface shows both.

**Opening also highlights.** `OpenAndHighlight` resolves the template-inner object the pointed-at
one stands for - `ObjectId.PrefabRoot` for a placement, the `ObjectIds` key for a materialized child
(`PrefabRootUtils.TryGetInnerId`, which `ModificationRecorder` had a private copy of) - and requests
it through the `RequestHighlight` bridge. Order holds because `Enter` fires `ModeChanged`
synchronously, so the timeline has already rebuilt by the time the highlight lands. Without it the
author lands in a scope they have never seen, on whatever was highlighted last.

The row reads **"Open in Prefab"**, and so does the command.

The same change removed `InspectorRectView`'s own "Open Parent Prefab" button: the Object tab
describes one object in this scope, and a second way into a template on it duplicated the Prefab
tab's own "Edit Prefab" with no scope of its own to act in. The cost is a materialized child's
shortcut — a child has no Prefab tab, so reaching its template means selecting the placement first,
or using the row menu.

## `Prefab.Name` is gone

`Root.Name` is the only name a template has. Renaming a template is therefore an edit to
template-owned data and reaches every placement — which is what forced a third case into
`LevelEditor.ResyncIfPrefabScoped`: `IPrefabTargetedOperation`, implemented today only by
`OpLevelUpdatePrefabResource`. Without it the rename would write a name no placement heard about
until the next unrelated resync.

## The linchpin: an override, or the placement stops moving

`ModificationRecorder.TryFind` has two cases, and **the order between them is not interchangeable**:

1. The edited object is a materialized CHILD of some placement. Its owner is the placement that
   minted it; the key names it by its template-inner id. Checked FIRST, because a materialized copy
   of a NESTED placement satisfies both cases at once and the outer one is right — an override
   applies only within the prefab scope it lives in.
2. The edited object IS a placement, and the field is one the template owns. The key is
   `(ObjectId.PrefabRoot, field)` on that placement itself.

Case 2 is not a feature on top of the root. Dragging a placement writes `Positions`, which
`ApplyRoot` rewrites from the template on the very next resync — and `LevelEditor` resyncs a
placement whose own fields an operation touched. Without the override the drag is undone before the
author lets go.

**Narrowed to the template-owned fields** (`ModificationFields.IsPrefabRootField`): `Span`, `Active`,
`Layer` and `ParentObjectId` stay the placement's own authored fields, nothing copies them off the
root, and an override on one of them would restate what the author already said directly — and win,
`ApplyModifications` running last. `RuleModificationKeyValid` enforces the same list, so
`OpLevelObjectMove` (span + layer in one step) records nothing.

`ApplyModifications` needed a branch in BOTH implementations: the root is never a key in
`placement.ObjectIds` — it has no outer copy, being the placement — so a root-keyed entry used to be
skipped silently. That is `PrefabRootUtils.TryGetModificationTarget`, and without it an override on
the root would be recorded, saved, listed as present and never applied, which is exactly the defect
`MODIFICATION_FIELD_IDS_HISTORY.md` is the record of.

## Promotion: one plain group node becomes the root

**A selection of exactly one plain `RectObject` makes THAT object the template's root, implicitly,
with no second command.** One sentence states it — *"select one group node and it becomes the
prefab's root; select anything else and a new root is made"* — and that sentence matches what the
author then sees, because the template owns the root's name and its positional tracks: the object
appears as the root row in Prefab Mode, still called what it was called, still holding its keys.

The two refusals are the count and the type. Two roots cannot both be the root; a Shape, Text or
Effect carries fields `Prefab.Root` has nowhere to put. For a leaf the extra node is not redundant at
all, which is why this is an optimization of a degenerate case rather than a mode.

Three details that are decisions rather than mechanics:

- **The node's `Layer` and `Span` go to the PLACEMENT**, which is why `PrefabPackUtils.Pack` now
  reports a layer alongside the start frame. An effective layer is the sum of the whole chain, so
  dropping the node's would shift everything it owns in draw order.
- **The span becomes the template's whole timeline**, not a length recomputed from the children. That
  is what makes the promotion reversible: a group outliving what it holds keeps outliving it.
- **Anchors survive a promotion and not an ordinary pack.** An anchor means "this edge follows the
  parent's". An ordinary pack gives a root a parent the author never chose — the placement, in place
  of whatever it hung off — so the flag would state an intent about something else. A promotion
  changes nothing about which object a child hangs off: the node it was parented to IS the root now.

**The same behaviour was built once against the CURRENT model and removed**, and the difference is
worth keeping straight so it is not read as a reversal. There, the Rect's name and transform had to
move onto an anonymous `PrefabObject` and the node stopped existing anywhere — "the root just
disappears". Here nothing is anonymous and nothing disappears.

## The editor

The root row **already existed** as a virtual one — `PrefabTimelineView.PlacementRowId`, labelled
`[root]`, already sized from the template's own length. It is drawn at `Root.Span` directly now
rather than synthesized, which is also what fixed both its edges: it was built from frame `0`, so its
left edge hung one frame outside the ruler and its right edge stopped one frame short. What changed:

- It is **selectable**: clicking it highlights the root, where it used to clear the highlight and
  jump to the template's resource tab. It is mapped in `_objectIdToTimelineId` and **deliberately not
  in `_bindings`** — that absence is what makes drag, edge-resize, slip and blade skip it by
  construction rather than by four separate guards, and it is kept.
- The row shows the root's own `Name`, falling back to `[root]`, since that name is editable in the
  inspector now and a row that ignored it would be the one edit there with no visible effect.
- **The inspector swaps the span block for a Frame Length row.** The start is not the author's and
  an anchor means "this edge follows the parent's", which the root has none of — but "how long is
  this" is exactly what the root answers, so the block is replaced rather than hidden, and the row
  writes the same `OpLevelUpdatePrefabResource` the Prefab tab's own length field does. `Active` and
  `Layer` are read-only at their fixed values; Delete and Parent are off, and the operations refuse
  the root as well, because a disabled button says nothing to a shortcut or the command palette.
- **No brief-line status is computed for the root.** It is not an entry in `Objects`, so
  `FrameSpanFitMath.TryResolve` answers "no such object" — which is not the statement "plays on no
  frame", and `BriefInfoFormatter` reported "does not play: outside the parent's span" on every root
  the author selected.
- **`LocalTimelineView.IsBound` has to admit `ObjectId.PrefabRoot` explicitly.** `IsValid()` means
  "an id the level can mint" and the root's is a reserved address, so the plain test left the whole
  Local timeline swapped out for its placeholder while the root was perfectly well bound.
- **The Local timeline takes the root's length from the scope**, through
  `FrameSpanContextService.GetShownSpan` — which is also where the anchored-far-edge resolution moved
  from `LocalTimelineView`, so one place answers "what span is this drawn at" for every surface.
- `HierarchyDropRules` **inverted** for `PrefabRoot`: it is a legal drop target inside a template and
  refused at level scope, the exact mirror of `Camera`/`LocalPlayer`. It used to be refused
  everywhere on the grounds that an empty-space drop produced the same reference — true while the root
  was a sentinel, and not the point once the root has a row of its own.
- "Select Parent" on a top-level template object now goes somewhere instead of clearing, through a
  new `PrefabModeService.RequestHighlight` beside the existing `RequestClearHighlight` (the same
  DI-cycle bridge).

## What a file written before this reads back as

Rule 11 applied: the format changed **in place** — no snapshot, no migrator, no `[ModelGeneration]`
bump. An existing template loads with an identity root, which is what it behaved as before. Two
things are lost silently and both want a re-save of local content, `TestLevels/BotCorpus` included:
the template's `Name` (the key moved onto the root) and any override, since `Prefab`'s blob member
order changed.

**A placement whose stored template-owned half disagrees with its template's root is normalized onto
the root on load**, which is what a resync would have done anyway. The round trip is therefore
byte-stable for any file this game saved, and `PrefabVirtualizationTests` pins both halves of that.

## Verification

- `BH.SDK.Tests` — `RulePrefabRootFixedTests`, `RuleObjectIdValidTests` (the scope exception),
  `RuleModificationKeyValidTests` (the field whitelist), `PrefabVirtualizationTests` (the root
  written before the id table, a root-keyed override applied, the round trip).
- `Core.Tests` — `PrefabRootMaterializeTests` (the ownership table through the edit-time half),
  `PrefabExpandParityTests` (the two halves compared by the whole `Level`'s generated `Equals`),
  `PrefabPackUtilsTests` (promotion, and the ordinary path exercised through a Shape root so it
  cannot silently become a promotion test).
- `GameEditor.Tests` — `PrefabRootOverrideTests` (both recorder cases and their order),
  `OpLevelObjectPrefabPackTests`.

## The corpus, and the two things measuring it found

`TestLevels/BotCorpus` was **re-imported from its five workshop `.vgd` sources** rather than
re-saved, and `Docs/validation-baselines/*` regenerated from that. The re-import reproduces every
level's object count, prefab count and `FrameDuration` exactly (the audio length has to be passed as
`ABOptions.AudioLengthSeconds` or the length is re-derived from content instead); what a `.vgd` does
not carry - the song file, the cover and the level id - was carried across from the corpus's own
packaging rather than re-minted.

Two things only measurement would have found, and both are recorded because each was a real defect
rather than moved test data:

- **`ValidationParityTests` dropped exactly 1350 findings on maze**, which is 450 placements times
  the three tracks an Afterbeat import writes. `ApplyRoot` was clearing every placement's transform
  on load, because the importer wrote those tracks onto the placement alone and an Afterbeat
  template's root is identity. All five corpus levels were affected (2085 placements, 6255 tracks,
  zero overrides between them) and only maze showed, the fixture aborting on its first mismatch.
  `ABPrefabImporter.RecordRootOverrides` is the fix: a placement's own transform is recorded as
  root-keyed `Modifications` as well as written, so it survives the expansion. **A level imported by
  an older build has no such overrides and loses its placements' transforms on load** - which is why
  the corpus was re-imported rather than re-saved.
- **A whole-track override did not survive its own round trip.** `Modification.Value` is untyped and
  a non-scalar deliberately comes back as a `JToken` (the class's own Blob header argues why: text
  written by the same serializer lands where a `.json` read lands). What nobody had noticed is that
  `JContainer` does not override `Equals`, so two structurally identical `JArray`s compared by
  REFERENCE - and a level stopped equalling a second reading of itself the moment the corpus first
  carried a track override, both between the two JSON readers and between JSON and blob
  (`CorpusLoadCostTests`, both cases). `Modification.Equals` uses `JToken.DeepEquals` now. It still
  does not make an in-memory `List<TKeyframe>` equal the `JArray` a reading of it produces, and that
  is the documented boundary rather than an omission: the `Value` setter's "equals itself after a
  round trip" promise is about the scalars it widens.
- **`PrefabVirtualizationUtils.Thin` threw on a level straight out of an importer.** Its kept-objects
  dictionary was sized `objects.Count - copies.Count`, and a copy id may name an object the scope
  does not hold yet: an imported level has every placement's `ObjectIds` filled and none of the
  copies written, so the difference goes negative and `Dictionary`'s constructor refuses it. Latent
  before this - `Thin` is only reached from the save path, which runs on an expanded level - and hit
  the moment anything wrote an imported level straight out.

**Not yet done**: `BotCorpusTests` (PlayMode, `5_extreme`, a ParrelSync clone) has not been run
against the re-imported corpus.
