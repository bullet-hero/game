# Prefab placements: the Edges and Scissors tools

**Goal.** The level timeline's two span tools work on a prefab placement: Edges trims one through a
per-placement override, Scissors cuts one into two placements that tile the original span, and the
level plays and looks identical across the cut. The tools are renamed `Trim` → `Edges` and
`Blade` → `Scissors` down to the enum, the element names, the shortcut ids, the icon and the strings.

## Context

Both tools refuse a placement today, and both refusals are correct against the model as it stands:

- `OpLevelObjectSpan.SetValue` refuses a duration change on a `PrefabObject`, because
  `PrefabRootUtils.ApplyRoot` copies the template root's duration onto every placement on every
  materialize, resync and load — a written duration is undone before the frame ends.
- `OpLevelObjectSplit.CanCut` refuses a placement and every object a placement materialized, because
  a cut's right half would be a placement starting at the cut frame, and a placement's content is
  offset by its start — the template would restart from its beginning.

`Docs/Issues/PREFAB_ROOT_HISTORY.md` ("A placement has no length of its own") records that trade-off
and rejected a per-placement length override as "a divergence nobody asked for". Three gestures ask
for it now, so this plan reverses that decision and writes the reversal into the record.

Two new things make it possible, and the second is what the whole design turns on:

1. `ModificationFields.PlacementDuration` — a root-keyed override of the placement's own length. The
   template still owns the DEFAULT; `ApplyModifications` runs after `ApplyRoot` in both consumers, so
   the override wins and survives.
2. `PrefabObject.PlacementOffset` — how many frames into the template this placement starts playing.
   **The offset moves everything the template contributes**: the materialized children's authored
   spans AND the placement's own instance origin, so its root-copied tracks read from the same point
   the children do. That is what makes a cut need zero per-child overrides and zero track surgery.

Nothing here retimes an animation. Clipping never does (`RectInstance` carries the authored span and
`FrameMath` rebases keyframes against the authored start alone), and an anchored child's edge follows
its parent's without its keyframes moving — so anchored children come out right by construction.

## The formulas

`S` = placement span start, `D` = its duration, `O` = `PlacementOffset`, `k` = a template-local frame.

| | Result |
|---|---|
| A materialized child's authored start | `placement.Span.ToGlobalFrame(local) - O` |
| The placement's own instance origin | `RectInstance.startFrame = S - O` (and the end with it) |
| Where template-local `k` plays | `S + (k - 1) - O` |
| End-edge drag by `d` | `D' = max(MinFrameDuration, D + d)`; `S`, `O` unchanged |
| Start-edge drag by `d` | `d = clamp(d, -O_room, D - MinFrameDuration)`; `S' = S + d`, `D' = D - d`, `O' = O + d` |
| Slip by `d` | `O' = O - d` (the content follows the gesture) |
| Cut at `c` | left `(S, c - S, O)`, right `(c, S + D - c, O + (c - S))` |

Both the start-trim and the cut preserve `S - O`, which is why the content does not move: it is the
one number every frame the placement contributes is measured from.

**The one invariant: `O <= S - FrameRules.MinFrame`.** An inner span starts at `MinFrame` or later, so
this is exactly what keeps every materialized child's authored start — and the placement's own
instance origin — at frame 1 or later. Below that `FrameSpan`'s constructor clamps silently and the
phase is corrupted, and `FrameUtils.AssertFrame` fires. A start-trim and a cut both preserve it
algebraically (`S` and `O` move by the same delta), so only the slip and the inspector field have to
clamp. A NEGATIVE offset is unrestricted down to `-FrameRules.MaxFrameDuration`: it pushes the
template's content later than the placement itself, which is a legal empty head.

## Files

Created:
`Assets/Plugins/BulletHeroSDK/Models/Objects/PrefabObject.cs` (modified — the two new members),
`Assets/Code/GameEditor/Operations/Objects/OpLevelObjectPlacementOffset.cs`,
`Assets/Code/Core/Utils/PlacementTrimMath.cs`,
`Assets/Art/Sprites/Vector/Edges.svg`,
plus the new fixtures named under each step.

Modified, by area:
- SDK: `Models/ModificationFields.cs`, `Models/Names.cs`, `Rules/FrameRules.cs`,
  `Rules/Attributes/Values/RuleModificationKeyValidAttribute.cs`, `Utils/PrefabRootUtils.cs`,
  `Utils/PrefabVirtualizationUtils.cs`, `Utils/PrefabFlattenUtils.cs`,
  `Roslyn/Generators/Modification/ModificationTableGenerator.cs`.
- Core: `Services/PrefabMaterializer.cs`, `LevelStateBuilder.cs`, `Models/Instances/RectInstance.cs`.
- GameEditor: `Base/EditObjectOperation.cs`, `Operations/Objects/OpLevelObjectSpan.cs`,
  `Operations/Objects/OpLevelObjectSlip.cs`, `Operations/Objects/OpLevelObjectSplit.cs`,
  `Operations/Objects/OpLevelObjectPrefabPack.cs`.
- Services.GameEditor: `Models/TimelineToolMode.cs`, `Services/TimelineToolModeService.cs`,
  `Services/TimelineToolShortcutService.cs`, `Utils/TimelineToolShortcuts.cs`,
  `Timelines/BaseTimelineView.cs`, `Timelines/Drawers/TimelineItemsDrawer.cs`,
  `Timelines/LevelTimelineView.cs`, `Timelines/PrefabTimelineView.cs`,
  `Inspector/InspectorRectView.cs`, `Inspector/InspectorPrefabView.cs`,
  `Views/Values/FrameSpanView.cs`, `Views/EditorTooltipShortcuts.cs`.
- Services.Shared: `Keybindings/ShortcutId.cs`, `Keybindings/ShortcutCatalog.cs`.
- Markup and strings: `Assets/UI Toolkit/UXML/Editor/EditorScreen.uxml`,
  `Assets/Addressables/Strings/Strings.csv` (through the `localization-sync` skill).

## Steps

### 1. The rename

First, so every later step writes the new names once. `Trim` → `Edges` (RU «Края»), `Blade` →
`Scissors` (RU «Ножницы»). Numeric enum values stay — the mode is session state and is never persisted.

1. `Models/TimelineToolMode.cs` — enum members and the `TimelineToolModeMask` flags.
2. Consumers: `TimelineToolModeService`, `TimelineToolShortcutService`, `TimelineToolShortcuts`,
   `BaseTimelineView`, `TimelineItemsDrawer`, `PrefabTimelineView`. The drawer's event `ItemBladed`
   becomes `ItemCut` and the three handlers `OnItemBladed` become `OnItemCut`; `ItemEdgeDragged` and
   `ItemsSlipped` keep their names — they describe the gesture, not the tool.
3. `ShortcutId.cs` — `"editor.tool_trim"` → `"editor.tool_edges"`, `"editor.tool_blade"` →
   `"editor.tool_scissors"`. **This drops any rebind of those two sitting in a player's
   `settings.json`**; acceptable pre-release per Rule 11, and it is recorded in the design record
   rather than diagnosed later as a bug. Keys stay `n` and `c`. `ShortcutCatalog` labels become
   "Tool: Edges" / "Tool: Scissors". `EditorTooltipShortcuts` maps the new element names.
4. `EditorScreen.uxml` — `timeline-tool-trim` → `timeline-tool-edges`, `timeline-tool-blade` →
   `timeline-tool-scissors` on **five** toolbars, and the fallback `tooltip=` literal on each.
   The `LocalizedString` bindings inside those buttons bind by numeric entry id, not by key name, so
   renaming a string key does not touch the markup.
5. Icons: Scissors keeps `Content Cut.svg` — that glyph already is a pair of scissors. Edges gets a
   new `Assets/Art/Sprites/Vector/Edges.svg`, authored in the same Material-Symbols grid every icon
   here uses (`fill="#FFFFFF"`, `width`/`height` 24, `viewBox="0 -960 960 960"`, a transparent
   backing `<rect>`): two vertical end bars with the span between them. `Replace.svg` — a
   swap-arrows glyph that read as neither trim nor edges — stops being a tool icon. A fresh icon
   reads back null until the `.svg` itself is force-reimported.
6. Strings, through the **`localization-sync`** skill (never Strings.csv alone):
   `editor_timeline-tool-trim_tooltip[-2..-4]` → `..._edges_tooltip`,
   `...-blade_tooltip[-2..-4]` → `..._scissors_tooltip`, plus the prose bodies that name the tools —
   `hint_editor_timeline-level_body`, `hint_editor_timeline-events_body` and three
   `hint_editor_inspector-audio_*_body` that use "blade" as a verb. Those bodies are player-facing,
   so their Russian goes through the `kostya-churakov-style` skill, not a literal translation.
   **Five button strips, four tooltip keys** — the Beat window's strip was never harvested; harvest
   it as its own `-5` or leave it on its literal, but say which.
7. Fixtures renaming with the enum: `TimelineToolModeServiceTests`, `TimelineToolShortcutsTests`,
   `EditorTooltipShortcutsTests`.

The operation names do **not** rename: `OpLevelObjectSplit` / `op_level_object_split` describe the
edit, not the tool, and `OpLevelAudioTrackSplit` / `OpLevelBeatSplit` are the same family.

### 2. `PlacementOffset`, the field

- `PrefabObject.cs` — declared **last**, after `Modifications` (blob member order is append-only):
  `[RuleInRange(FrameRules.MinPlacementOffset, FrameRules.MaxPlacementOffset)]`,
  `[ModificationField(ModificationFields.PlacementOffset)]`, `[JsonProperty(Names.Offset)]`.
  Default `0` in the parameterless constructor, a trailing parameter on the all-members constructor.
- `Names.Offset` (`"off"`) is reused — `BeatSegment.Offset` and `UVKey.Offset` cannot co-occur with a
  `PrefabObject` on one model, which is the reuse rule. Extend that constant's `///` list.
- `FrameRules` — `MinPlacementOffset = -MaxFrameDuration`, `MaxPlacementOffset = MaxFrameDuration`.
  The tighter `O <= S - MinFrame` invariant is per-placement and is enforced where an edit is made,
  not by a property rule that cannot see the span.
- `ModificationFields.PlacementOffset = 0x0501` — the first entry in the reserved-and-empty `0x05`
  band. **Not** in `IsPrefabRootField`: the offset is the placement's own authored field, like the
  span's start, so the only override that may name it is the child-keyed one a NESTED placement gets,
  which does not consult that list.
- Both offset appliers subtract it and must stay byte-identical:
  `PrefabMaterializer.ApplyPlacementFrameOffset` and its twin in `PrefabVirtualizationUtils`. Change
  both signatures to take the placement rather than its span.
- `OpLevelObjectPrefabPack.Build` seeds `0` explicitly with a one-line reason (a pack rebases every
  span onto `MinFrame`, so zero is the only correct seed). `ObjectSubtreeUtils`' paste path keeps the
  offset; add it to that comment's list of what a copied placement carries.

### 3. The instance origin

`LevelStateBuilder`'s `RectInstance` construction subtracts the offset for a `PrefabObject`:
`startFrame = Span.StartFrame - PlacementOffset`, and the end frame with it so the instance stays a
coherent span of the same length. Check every reader of `GetEndFrame()` before moving it; if one
depends on the authored end, leave the end alone and say so in the comment.

This is what makes the placement's own root-copied tracks read from the same origin its children do.
It also keeps `RandomSource.ForObject(Seed, layer, instance.startFrame)` stable across a trim and a
cut, since `S - O` is invariant under both — a placement's random content does not reroll when it is
trimmed.

`PlacementTrimMath` (`Assets/Code/Core/Utils/`) holds the four formulas above as pure functions, the
way `ObjectSplitMath` holds the blade's.

### 4. `PlacementDuration`, the override

- On `PrefabObject`, after `PlacementOffset`: a derived `int` property whose getter reads
  `Span.FrameDuration` and whose setter does `Span = Span.WithDuration(value)`, carrying
  `[JsonIgnore]`, `[GenerateModelIgnore]` and `[ModificationField(ModificationFields.PlacementDuration)]`
  (`0x0502`). **`[JsonProperty]` must not be used**: the SDK has two JSON writers that must agree
  byte for byte, and a member the generated writer skips while the reflective one emits it breaks
  that parity. The duration stays stored exactly once, in `Span`.
- `PlacementDuration` **is** added to `IsPrefabRootField` — it is template-owned, so a root-keyed
  override is the only way to diverge. `RuleModificationKeyValid` enforces the same list and moves
  with it. `ModificationFields.Span` stays out, for the reason already recorded: a whole-span
  override would restate the start and win over an ordinary move.
- `ModificationTableGenerator.Unaddressable` refuses a member with no `[JsonProperty]` ("an override
  of it could never be saved"). That reason holds for a stored member and not for a derived one —
  what is saved is the `Modification`, and the value it writes lands in `Span`. Relax the gate to
  admit a property carrying `[GenerateModelIgnore]`; keep the setter check unconditional. Add golden
  cases for both sides of the gate. **This is a generator source change, so the `roslyn-rebuild`
  skill runs immediately afterwards** — Unity keeps running the previous `.dll` while every source
  file says otherwise.

### 5. The operations

- `EditObjectOperation<,>` gains `protected virtual object ModificationValue => Value;` beside
  `ModificationField`, and `RecordModification` passes it. Without it an operation cannot record a
  field whose type differs from its own value, and `ModificationValues.TryConvert` fails silently.
- `OpLevelObjectSpan` — delete the `PlacementLengthRefusal` and its check; rewrite the header block,
  which states the opposite of the new contract. When the target is a `PrefabObject` and the written
  duration differs from the one it had, record `PlacementDuration` with the int value; otherwise
  record `Span` as before. The flag is set in `SetValue`, read by `ModificationField` on the same
  `Redo`, and cleared in `Reset`. One operation then serves the inspector's Duration and End fields,
  the timeline's end-edge drag, the command palette and any shortcut.
- New `OpLevelObjectPlacementOffset : EditObjectOperation<int, PrefabObject>` — writes
  `PlacementOffset`, clamped to the invariant inside `SetValue` so Undo replays the clamped value;
  `ModificationField => ModificationFields.PlacementOffset`; `ActiveState => false`, since what the
  offset changes is the children's spans, which the resync rewrites anyway
  (`LevelEditor.ResyncTargetedPlacements` fires for any `IObjectTargetedOperation` resolving to a
  placement). Name key `op_level_object_placement-offset`, added to `Strings.csv` with the others.
- `OpLevelObjectSlip` refuses a placement outright — the offset operation is a placement's slip. This
  also closes a live bug: it runs today, shifts the seven root-copied tracks and is silently clobbered
  by the resync, leaving an empty undo step.

### 6. The gestures and the inspector

- `LevelTimelineView.OnItemEdgeDragged` — delete the blanket placement refusal (which today blocks the
  start edge too, though a move is legal). End edge: one `OpLevelObjectSpan`. Start edge: a
  `GroupBuilder` over `OpLevelObjectSpan` + `OpLevelObjectPlacementOffset` — one undo step and, because
  `ResyncIfPrefabScoped` de-dups by `PrefabId` across a composite, **one resync**, so the intermediate
  state where the span moved and the offset did not is never materialized.
- `LevelTimelineView.OnItemsSlipped` — route a placement to `OpLevelObjectPlacementOffset`; pre-check a
  materialized child so the gesture costs no empty undo step.
- `PrefabTimelineView` — the same three branches for a nested placement, plus the `CanCut` pre-check
  its level twin has and which it lacks, plus the `GroupBuilder` for slip (it executes one operation
  per item today, i.e. N undo steps for one gesture).
- `InspectorRectView` — `SetLengthEditable(!anyPrefabObject)` becomes unconditionally editable; the
  method stays, `Prefab.Root`'s own row still uses it. Add an `OverrideToggle` in `FrameSpanView`'s
  `OverrideSlot` bound to `PlacementDuration`, so the divergence is visible and revertable.
- `InspectorPrefabView` — an `Offset` `IntegerField` above the `ObjectIds` list, `isDelayed` +
  `AsyncRunner` + `ValueFieldClamp` + `MixedValueUI` like every other numeric field, its own
  `OverrideToggle` for `PlacementOffset`, and its row in `EditorScreen.uxml` beside `inspector-prefab-id`.
- `TimelineItemsDrawer.SpanToolsAllowed` is **not** how a placement is gated — it is the veto for items
  with no span, and a placement has one. Say so in `Timelines/CLAUDE.md`; it is the obvious wrong place
  to put this.

### 7. The cut

In `OpLevelObjectSplit`:

- `CanCut` — drop the `obj is PrefabObject` refusal; keep the materialized-child one, whose reason
  still holds (a brand-new second half can never own a template-inner id). Rewrite the header, which
  argues both. The new sentence is why one of them fell: two halves of a placement are expressible as
  two in-points into one template, which they were not before `PlacementOffset` existed.
- `ClassifySubtree` — collect the scope's materialized-copy ids once
  (`PrefabVirtualizationUtils.CollectMaterializedChildIds`, the predicate the whole prefab feature
  turns on) and skip them, so they never enter `sides` at all. This is the part that breaks if the
  refusal is merely deleted: `MakeLeftHalves` otherwise shrinks a materialized child in place or
  removes it from the scope while its owning placement's `ObjectIds` still names it. Being absent from
  `sides` makes `DropUncutSides` and `MakeLeftHalves` skip them through paths that already exist. A
  scope-wide sweep is safe because `CanCut` refuses a cut rooted at a copy.
- `MakeRightHalf` — for a placement, add `PlacementOffset += CutFrame - authored.StartFrame` and write
  the right half's `PlacementDuration` override; the existing keyframe remap handles the root's own
  tracks, which under this design are read from `S - O` and therefore need no override.
- `MakeLeftHalves` — write the left half's `PlacementDuration` override in the `Both` branch. The
  `_leftSnapshots[key] = obj.Copy()` taken there already carries `Modifications` and the offset, so
  Undo restores both by instance.
- The right half's children need no new code: `Collect` uses `includeMaterialized:false`, so the copy
  arrives childless with `ObjectIds` cleared, and `Redo` already re-materializes every copied
  placement after the copies are in scope, with `DestroyPlacement` in `Undo`.
- A NESTED placement inside the cut one needs no special case: it is stored in the template already
  materialized, so each half materializes it at the same global frames, each clipped by its own span.
  Pin it with a test rather than a branch.

### 8. Docs

- `Docs/Issues/PREFAB_ROOT_HISTORY.md` — append a dated section under "A placement has no length of
  its own": shape 1 stands (the template still owns the default and still moves every placement that
  has not diverged), shape 2 was built after all, and what asked for it was the two timeline tools.
  Add a `PlacementOffset` row to the ownership table, note on the `Span` row that an override may
  diverge the duration, and extend the Verification list with the new fixtures. Record the dropped
  shortcut rebinds there too.
- Prose contracts that become false and must move with the code: `PrefabRootUtils.cs`
  ("THE DURATION IS OWNED WHOLE, WITH NO OVERRIDE"), `ModificationFields.cs` (band `0x05` is no longer
  empty; the `IsPrefabRootField` rationale), `RuleModificationKeyValidAttribute.cs` (the
  root-addressable list), `PrefabVirtualizationUtils.cs` ("pfid + ids + mod is all that is needed"),
  `PrefabFlattenUtils.cs` (what a flatten can and cannot carry — under this design the offset is baked
  into the copies' spans before a flatten ever runs, and that proof belongs in the header),
  `Models/Resources/CLAUDE.md` ("A placement therefore has no length of its own" is the sentence this
  work inverts).
- `Assets/Code/Services/GameEditor/Timelines/CLAUDE.md` — the rename throughout; the placement
  exception to "trimming the start edge retimes the content"; the placement rows in "what each gesture
  commits"; the `SpanToolsAllowed` sentence.
- `Assets/Code/GameEditor/Base/CLAUDE.md` — `ModificationValue` beside `ModificationField`.
- Root `CLAUDE.md` — the anchor sentence is wrong as written and this work relies on the truth:
  `FrameSpanFitMath.Fit` applies anchors and the resolved span is what `Frame2Id` indexes, so an
  anchor DOES decide which frames an object plays on, and an anchored edge keeps an object playing
  even when its authored span has drifted off its parent. What is true is the narrower claim: an
  anchor never touches `RectInstance`, so it never retimes an animation.
- `Docs/Architecture/KEYBINDINGS.md`, `Docs/Editor/PREFAB_MODE.md` — the tool names.

## Verification

Tests, EditMode, per `Docs/TESTING.md` — run after each step that touches tested code and report the
real numbers:

| Assembly | Added or extended |
|---|---|
| `BH.SDK.Tests` | `off` round-trips through JSON and blob; the two new field ids are each claimed once; `RuleModificationKeyValid` accepts `(PrefabRoot, PlacementDuration)` and still rejects `(PrefabRoot, Span)` and `(PrefabRoot, PlacementOffset)`; a duration override survives `Thin` → `Expand` and wins over `ApplyRoot` |
| `Core.Tests` | `PlacementTrimMath` (all four formulas, both signs, the invariant); `PrefabExpandParityTests` with a NON-ZERO offset — it compares whole levels, so it catches a one-sided change to either applier; a child's global start is `S + k - 1 - O`, and `O = 0` is byte-identical to today |
| `GameEditor.Tests` | `OpLevelObjectSpan` on a placement records `PlacementDuration` and not `Span`, and a pure move records nothing; the offset operation writes, clamps and undoes; slip refuses a placement and writes the offset through the view's route; `OpLevelObjectSplitTests` extended with a placement cut; new fidelity fixture asserting that for every frame of the original span the set of (child, resolved span, authored start) triples is equal before and after, covering an anchored child and an inner-object override; a nested-placement cut; `PrefabRootOverrideTests` currently expects the refusal log and must change |
| `Services.GameEditor.Tests` | the renamed tool masks |

Every test carries `[Author(Metadata.Author.Vertoker)]`, `[Category(Metadata.Category.Self)]` and
exactly one difficulty. All four assemblies exist; no `.asmdef` is created.

By hand, in the editor — this is the half the suite cannot answer:

1. Place a prefab whose template has animated children and a root that itself animates. Drag its END
   edge: children clip, nothing moves. Drag its START edge: the in-point moves and **nothing inside
   shifts**, the root's own animation included. Slip it: the content slides inside a fixed clip.
2. Cut it mid-animation. Two clips; the level plays identically across the cut. Check a child that
   straddles the cut and one anchored to the root's start.
3. Undo each gesture — one press each.
4. Save, reopen: both halves come back identical. This is what exercises the expander's copy of the
   offset formula, where a mismatch with the materializer would otherwise stay invisible.
5. Enter Prefab Mode on a template holding a nested placement and repeat the three gestures there.
6. Flatten a placement with a non-zero offset and confirm the content does not jump.

## Out of scope

- **Scissors on a materialized child's clip stays refused** — the right half would need a
  template-inner id it cannot have. Only the message changes, to name the placement row as the route.
  Edge-dragging a child is unaffected and already records a child-keyed `Span` override.
- A template's own length is still edited in Prefab Mode; nothing here changes `PrefabRootUtils
  .SetTemplateLength`.
- `OpLevelObjectSplit.MaterializePlacement` runs on every `Redo`, so a redo-after-undo mints fresh
  outer ids for the right half's children. Pre-existing, noted, not fixed here.
- No migrator, no `[ModelGeneration]` bump: an absent `off` reads back as `0`, which is exactly
  today's behaviour (Rule 11).
