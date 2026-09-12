# A prefab template owns its root

Designed, not built.

## The decision

**`Prefab` gains a `Root`, a `RectObject` that always exists, and the placement IS its
materialization.** Everything inside the template that has no parent hangs off it, exactly as it does
today — the difference is that `ObjectId.PrefabRoot` stops being a sentinel standing in for an object
that does not exist and becomes an ordinary reference to one that does.

It behaves like every other object in the template: edited in Prefab Mode as an ordinary row,
refreshed onto every placement by `Resync`, and diverged per placement through `Modifications`.

It is also the foundation "a single selected Rect becomes the prefab's root" needs. That behaviour
was built once against the current model, found to cost more than it bought there, and removed — see
"Promotion, and why it waits for this".

## Why this is the right shape

- **It removes a special case instead of adding one.** Today a template has no root, so
  `ObjectId.PrefabRoot` (-3) means "attach to this prefab's root" while pointing at nothing, and
  `RemapParents` translates it into the placement at materialization time. With a real root the
  translation is the same, but the thing on the other end exists and can be authored.
- **It is uniform across all five object types.** A pack always wraps, and the wrapper is a real,
  editable, always-present object — so a Shape as the selection's root is not a worse case than a
  Rect, which is what the promotion approach could never fix (`PrefabObject : RectObject` carries the
  rect half and nothing else: `ShapeObject` adds six fields, `TextObject` ten, `EffectObject` one).
- **Nothing disappears from the hierarchy.**
- **It answers "why can I not write values into the root like into a Rect".** Because until now there
  was no root to write into.
- **Nesting does not grow.** Verified: `ObjectDepthUtils.GetTemplateDepth` already stops its walk at
  `ObjectId.PrefabRoot` and does not count it, so as long as the root is NOT an entry in
  `Prefab.Objects` the depth math is unchanged and every existing cap still holds.

## The one condition that makes the depth claim true

**`Root` is a FIELD on `Prefab`, never an entry in `Prefab.Objects`.**

`PrefabMaterializer.MaterializePlacement` iterates `template.Objects.Values` and mints one outer copy
per entry. A root living in that dictionary would be minted as an ordinary object under the
placement — a second transform, a second node in the hierarchy, and one extra level of depth per
placement. As a field it is copied onto the placement itself, once, outside the loop.

## What the template owns and what the placement owns

The table is not a description — it is the RULE applied when an instance is pushed into a template
(the pack), and the rule `Resync` obeys afterwards.

| field of the root | owner | note |
|---|---|---|
| `Positions`, `Rotations`, `Scales` | **template** | |
| `Sizes`, `AnchorsMin`, `AnchorsMax`, `Pivots` | **template** | |
| `Name` | **template** | a placement is named after the thing it places |
| `Span` | neither | the root's own span is NOT READ — see below |
| `Active` | placement | the template's root is always `true` |
| `Layer` | placement | the template's root is always `0` |

**Every positional track goes into the template, and that is a deliberate departure from Unity.**
Unity treats a prefab instance's root transform as per-instance and does not even record it as an
override. Here the opposite is required: a `PrefabObject` frequently has no parent at all, or is
pinned into a place where its TRS keyframes are the content — so a template that dropped them would
lose authored information every time one was made. Nothing is thrown away; divergence between two
placements of the same template is expressed as `Modifications`, which is what they are for.

## Model changes

- `Prefab.Root` — a `RectObject`, never null, defaulted to identity.

- **`Prefab.FrameDuration` STAYS exactly as it is** — stored, authored, and the thing the UI edits.
  Folding it into `Root.Span` was considered and dropped: `Prefab` implements `IFrameScope`, i.e.
  `IObjectScope` + `IFrameDuration`, and `IFrameDuration.FrameDuration` is what every timeline-bound
  consumer already reads through (`SpanFitGenerator` and `ContentRemoverGenerator` branch on
  `context.Scope is IFrameDuration`, `FrameSpanFitMath.GetParentSpan` takes it, `CreateObjectOperation`
  reads it, the Afterbeat prefab importer writes it). A member that every one of those needs is not
  worth turning into a computed pass-through for one fewer number in the file.

- **`Root.Span` is therefore NOT READ BY ANYTHING, and that has to be written on the field.** A
  template has exactly one timeline and `Prefab.FrameDuration` is it; the root's own span would be a
  second way to say the same thing, so it is not one — it is ignored on load, never authored, and
  never offered. The field comment is load-bearing, because a `RectObject` sitting there with a
  `Span` on it is precisely the shape a later reader will assume means something.

  No validation rule: a value nothing reads cannot be wrong, and a rule normalizing it would be a
  third opinion about a number with no first one. (An earlier draft of this plan had the root's span
  BE the timeline and wanted a rule pinning its start to `FrameRules.MinFrame`; that rule goes away
  with the design it belonged to.)

- `Root.Active` is always `true` and `Root.Layer` always `0`; validation rules should say so rather
  than leaving the fields free to hold a value nothing reads.
- Format change in place, no migrator, no `[ModelGeneration]` bump — rule 11. An existing template
  loads with an identity root, which is exactly what it behaves as today.
- `Docs/NAMING.md` governs the new key: it appears once per template, so it can afford to be
  readable rather than short.

## Code changes

- **`PrefabMaterializer.MaterializePlacement` / `ResyncPlacement`** — copy the template-owned half of
  `Root` onto the placement before the loop over `Objects`, then let `ApplyModifications` run last as
  it already does. The placement-owned three (`Span`, `Active`, `Layer`) are never written by a
  resync.
- **`PrefabVirtualizationUtils`** — the load-time expander is the second implementation of the same
  contract and has to learn the same rule. The two only stay correct together; that is already
  written down in `PrefabMaterializer`'s header.
- **`RemapParents`** — unchanged in effect, but its comment stops describing `PrefabRoot` as a
  fallback and starts describing it as a reference.
- **`PrefabPackUtils`** — one path again. The selection goes into `Objects`; the object that used to
  become an identity placement becomes `Root`, with the ownership table deciding which half of it
  goes where. `PackPromoting` / `IsPromotable` / the operation's `ResolvePromotedRoot` /
  `PromotePlacement` are deleted.
- **`RuleModificationKeyValid`** — currently REJECTS `ObjectId.PrefabRoot` as a modification key
  (`RuleModificationKeyValidTests.TestReservedObjectId` pins it). The root is now a legal target, so
  the rule allows it and that test inverts.
- **`PrefabPackService.WouldExceedDepth`** — back to the unconditional `+1`, since the promotion
  exemption goes away with promotion.

## Editor

- Prefab Mode's hierarchy and timeline gain a root row: selectable, inspectable, **not deletable and
  not reparentable**. That is the surface this whole change exists to provide.
- **The root gets no span block at all.** Its lifetime is the template's, which is edited where it
  is edited today — `Prefab.FrameDuration`, in the Prefabs tab. `FrameSpanView` and the inspector's
  span row must OMIT the block for the root rather than show it disabled or clamped: a field that
  accepts a number and then ignores it is worse than one that is not there. Anchors go with it — an
  anchor means "this edge follows the parent's", and the root has no parent inside the template.
- **The inspector needs a real pass for the root**, not just "it happens to bind". Which blocks apply
  (transform yes, span no, layer/active read-only at their fixed values) is the thing to decide there,
  and it is the surface this whole change exists to provide — a root nobody can edit properly buys
  nothing.
- **The Local timeline must take the root's length from `Prefab.FrameDuration` directly.** Every other
  object's track length comes from its own span fitted against its parent's; the root has neither, so
  it needs its own branch rather than a span that lies. `FrameSpanContextService` is where "what is
  this span inside of" is answered for every other surface, so the root's answer belongs there too —
  one place, not one per view.
- The inspector needs no new view — the root is a `RectObject` and `InspectorRectView` already binds
  every selected object's rect block regardless of type.
- Editing the root in Prefab Mode reaches every placement through the existing resync hook; editing a
  placement in the level records a `Modification` on the root, through the path
  `EditObjectOperation.RecordModification` already implements for materialized children.

## Promotion, and why it waits for this

**Decided: once the root exists, a selection of exactly one plain `RectObject` makes THAT object the
template's root, implicitly, with no second command.** One sentence states it — *"select one group
node and it becomes the prefab's root; select anything else and a new root is made"* — and that
sentence matches what the author then sees, because the template owns the root's name and its
positional tracks: the object appears as the root row in Prefab Mode, still called what it was
called, still holding its keys.

The redundancy it removes is real and has no other cure: packing a group node otherwise yields
placement → root → the group, two grouping nodes in a row, and there is no "merge a node into its
parent" operation to undo that by hand. For a leaf — a shape, a text — the root is not redundant at
all, which is why this is an optimization of a degenerate case rather than a mode.

**The same behaviour was built against the CURRENT model and removed**, and the difference is worth
keeping straight so it is not read as a reversal. There, the Rect's name and transform had to move
onto an anonymous `PrefabObject` and the node stopped existing anywhere — "the root just disappears".
Here nothing is anonymous and nothing disappears: the root is a real object with the author's own
name on it. The type restriction stays either way (`Prefab.Root` is a `RectObject`; a Shape, Text or
Effect carries fields it has nowhere to put), and that is the one thing the sentence above has to
carry.

It is a UI-layer decision and it costs no rework: `Prefab.Root` exists regardless, and promotion only
decides WHOSE values go into it at pack time. Ship the root first and add it after, or with it.

## Order of work

1. ~~Remove the promotion built against the old model~~ — done, the tree is back to a single pack path.
2. `Prefab.Root` in the model, defaulted to identity, with the rules for `Active` and `Layer`.
3. Materializer + expander, together.
4. Pack.
5. `RuleModificationKeyValid` and its test.
6. Prefab Mode's root row, the inspector and the Local timeline.
7. Promotion, per the section above.

Steps 2-4 are one change in practice: a template with a root that nothing materializes is a format
change with no behaviour, and the expander is what every existing level goes through on load.

## Verification

- `Core.Tests` / `BH.SDK.Tests`: a template round-trips its root; the expander and the materializer
  produce the same placement from the same template (there is already a parity fixture for this
  pair, `PrefabExpandParityTests`).
- `GameEditor.Tests`: a pack puts the selection's root TRS/size/anchors/pivot/name into the template
  and leaves span/active/layer on the placement; a resync after editing the root moves every
  placement; a `Modification` on the root survives a resync.
- By hand: pack a Shape; pack a Rect group; place the same template twice, move one, edit the root in
  Prefab Mode, confirm the other moved and the moved one kept its override.
