# Object size defaults — zero fallback, per-type seeds, effect picking

> **Status:** built and shipped; recorded 2026-09-12.

Built. `defaults.size` is `(0, 0)`, the types that draw something are given a size at creation, and
an effect is picked by the box its particles occupy.

## The decision

**One fallback for an empty `Sizes` track, and it is `0, 0`.** A type that genuinely measures
something — `ShapeObject`, `TextObject` — gets an explicit size keyframe written at CREATION instead.
`RectObject`, `EffectObject` and `PrefabObject` get nothing and therefore read zero.

Why not a per-type fallback: the fallback is stated once, in one sentence, in the root `CLAUDE.md`,
and `FrameMath.GetGlobalFloat2` takes it as an ARGUMENT while being generic over `TInstance`. Making
it depend on the object's type turns one constant into a table that `BuildInstancesJob` must switch
on before each of seven reads, and that every other slice reader has to learn too. A seed written at
creation is per-type by construction, costs nothing at read time, and can be DELETED by the author —
which a fallback can never offer.

## The constant was two constants sharing a number

Changing the value without splitting them first zeroes the editor rather than the content:

| consumer | what it actually means | what `0` would have done |
|---|---|---|
| `BuildInstancesJob` (`sizeSlice`) | fallback for an empty track — **the thing being changed** | intended |
| `GizmosShapeFactory`, 8 call sites | the base size of every gizmo handle piece | every handle collapses |
| `ColliderOverlayMath` | the collider overlay's own transform | collapses |
| `RectTransform2D.Default` and three ctors (SDK) | the zero state of a transform | zero wherever a default transform is built |
| `OpKeySize` | the value the FIRST size keyframe is seeded with | "add a size key" inserts `0, 0` |
| `TestRenderSystem` | a `RectTransform2D` literal in a scratch harness | zero-size quads |

So `BH.SDK.TransformDefaults.Size` stays `(1, 1)` — the zero state of a TRANSFORM — and
`BH.Shared.defaults.size` stopped delegating to it and became its own `(0, 0)`, the fallback for an
EMPTY TRACK and nothing else. Everything in the table above but the first two rows now reads
`TransformDefaults.Size` directly. Both comments say which is which, because the whole defect class
here is that they read as the same question.

## Per-type creation seeds

`CreateObjectOperation.UpdateCreatedObject(TObject)` was already the per-type hook and four of its
five implementations were empty. It is where the table lives:

| creation | seeds |
|---|---|
| `OpLevelCreateShapeObject` | one `ScaKey` on `Sizes` at `FrameRules.MinFrame`, `Creation.ShapeSize*` — `(1, 1)` |
| `OpLevelCreateTextObject` | the same keyframe, `Creation.TextSize*` — `(4, 2)` |
| `OpLevelCreateRectObject` | nothing |
| `OpLevelCreateEffectObject` | nothing |
| `OpLevelCreatePrefabObject` | nothing |

**The four numbers are the AUTHOR's, not constants and not the tool's.** What a new object measures is
a starting point somebody may want different, and two people can disagree about it without either
editing levels wrongly; what an empty track MEANS is not a preference at all. So they are
`UserSettings.GameEditor.Creation` (`EditorCreationSettings`, four floats — the flat-scalar shape every
other group here takes, see `EditorCameraSettings.MoveSensitivityX/Y`), remembered per device beside
the grid size and the pan sensitivity, with their own section in the Game Editor settings tab.

They were briefly on `LevelEditorSettings`, the ScriptableObject, which was wrong for the same reason:
that asset holds RESERVES — how much the operation pool allocates up front — not preferences. An
operation reaches the user's settings through `Settings`, injected by `OperationPool` alongside
`StateBuilder`, and holds it BY REFERENCE: `UserSettings.Pull` takes a reloaded file's contents into
the live instances (`IMoveable`), so the pointer survives a settings change and the next creation
reads the new number.

**A text is not a square.** Its `Size` is the BLOCK its glyphs lay out in rather than the glyphs
themselves, and a 1×1 block holds a single character — the same shape the Afterbeat import had to
grow its own estimate out of (`ApplyTextSize` measures one cell per character and per line). `4×2` is
what a new text starts at.

**And the block is only half of a text's answer**, which is why `OpLevelCreateTextObject` seeds a
second track nothing else seeds: an empty `FontSizes` track falls back to `TextRules.FontSize_Fallback`
whatever the rect measures, so a text drawn into a 4×2 block still rendered at size 1. It gets an
`AutoFontSizeKey` over the band `AutoFontSize_Min/Max_Default` — `0` to `1`, i.e. no floor at all
(shrink as far as the text needs rather than overflow) and a ceiling equal to `FontSize_Fallback` (a
text that already fits is drawn exactly as a plain key would draw it). Auto rather than plain because
the seed has to survive the author resizing the rect afterwards, which is the ordinary next thing they
do. The key takes `AutoFontSizeKey`'s own constructor defaults rather than restating the numbers, so
moving the band in `TextRules` moves the seed with it.

`OpKeyTextFontSize` still writes a PLAIN key on an empty track and that stays a deliberate difference:
an author reaching for a keyframe on a track they emptied is asking for a size, not for a rule.

The precedent is in the same file: the viewport's "create it here" gesture already seeded one
`PosKey` for exactly this reason — a created object and where it sits are one decision, not two undo
steps. The seed rides the same `OperationValueCached` the object does, so a redo after an undo
re-adds the same instance rather than seeding twice.

`GameEditor`'s `SizeSeed` answers WHICH of those two sizes applies, for the editor's two gestures
(creation, and `OpKeySize` answering "add a size keyframe" on an empty track), so they cannot drift —
a text asking for a size keyframe gets its block, not a square. `OpKeySize` is now the only
member of its 15-strong family that does not seed from `defaults.xxx`, and the base's own contract
comment says so.

Consequence accepted: a new Shape or Text carries one keyframe it did not before — one point on the
Size track in the Local timeline, one entry in the file.

## The Afterbeat converter lived on the fallback

Not a gap, a load-bearing dependency, and the plan had it wrong: it said generators and the import
"build objects themselves and set their own fields". Generators do (`BaseSpawnGenerator` writes its
own `(1, 1)`). **The import did not.** `ABObjectImporter.ImportScales` left `Sizes` empty on purpose
in two ordinary cases and said so in a comment — *"which is empty here and would otherwise fall back
to one"*:

- an object whose children inherit its scale puts that scale in `Scales` (`ResolveScaleTargets`), and
  has nothing left for its own extent. **39% of parents in the measured corpus**
  (`AFTERBEAT_ISSUE.md` §10.10: 348 of 888);
- an object whose scale track carries no keyframe at all — the track itself is always present, empty
  or not, so this is not the null branch it looks like.

Both are ordinary drawn shapes over there and would have arrived invisible. Worse, silently: a child
anchor-stretched across such a parent (`ABOpacityHitGate`'s collider child, sized `Zero` with anchors
0→1) takes its rect from `parent.size * (anchorMax - anchorMin)` and would have come out with no rect
either — and **no interop test would have caught any of it**, since every one of them asserts which
TRACK a value landed in, never what size the object ends up with.

`ABObjectImporter.SeedSize` now writes the square out, carrying the custom-polygon shrink where there
is one. It names `ValueRules.DefaultScaX/Y` rather than `TransformDefaults.Size`: `BH.SDK` has no
references and no engine ones either, so it can see neither `GameEditor` nor `float2`. Two names, one
number, each layer keeping the one it can read.

The export direction needed the opposite: an empty `Sizes` track wrote an empty scale track, which
over there reads as the far side's own unit square. `ABObjectExporter.ExportSizes` now writes an
explicit `(0, 0)` keyframe, so a group node stays a group node across the crossing. Text and prefab
placements export from `Scales`, whose empty-track value is still one, and are left alone.

## Effects: the rect was never what they were

Two separate problems, one cause.

**Visibility.** `RectTransform2D.ApplyTo` writes `localScale = FullSize = size * scale`, and
`RenderEffectTransformsJob` drove every VFX GameObject through it. A zero rect made a local-space
graph (`UniversalVFX_Local`, `m_Space: 0`) collapse to a point — not unclickable, **invisible**, and
609 of 609 effects in the corpus carry an empty `sz`. `RectTransform2D.ApplyToNoSize` (three
overloads, one per `ApplyTo` that writes a transform) takes `scale` alone; the position math is
untouched, since the pivot offset vanishes on its own at zero and an effect that DOES carry a size
must not move. No content regression: no authored effect size exists to regress.

**Picking.** `PickObjectsJob`'s rule for anything that is not a `ShapeObject` was "the rect IS the
object", so a zero rect could not be clicked. Effects now answer with the box their particles occupy,
which is what an author aims at anyway — the long-standing complaint this change was the occasion to
settle.

- **The bounds mode was already right**, checked before any code was written rather than assumed:
  both shipped assets carry `needsComputeBounds: 1`, `boundsMode: 2` — `Automatic`, verified against
  `VFXDataParticle.BoundsSettingMode` in the package source. No asset edit, and the per-frame bounds
  pass was already being paid for (and already culled by `m_CullingFlags: 3`).
- **`VisualEffect` has no `GetComputedBounds`** — verified by reflection against the live API. What
  exists is `GetParticleSystemInfo`/`GetSystemNames` per system, and the component's own
  `Renderer.bounds`, the world-space AABB of everything it draws in one call. The single box is what
  shipped; the per-system union is the narrower fallback if it proves too coarse.
- **The map is filled per CLICK, never per frame.** `SelectionService.Process` asks
  `EffectsProvider.CollectBounds` immediately before `PickAll` and throws the map away after — bounds
  are a property of the simulation, so one kept between clicks would answer for where the particles
  WERE. A player build never calls it.
- **Three skips keep a stale box out**, because a box in the wrong place is worse than no box: a
  hidden slot's graph is frozen where it was left, a culled one stopped recomputing bounds when it
  left the screen, and one with `aliveParticleCount == 0` has nothing on screen to aim at. Anything
  skipped falls back to its rect.
- **Presence in the map is the discriminator**, exactly as `ShapeIds`' entry already means "this one
  is a shape". No new type tag reaches the job.
- The id comes from the frame (`EffectIndex2Index` → `Ids`), never from `EffectsProvider._effectIds`
  — that array is cleared on acquire and release and only rewritten by `UpdateProperties`, which
  skips hidden slots.

**The property this gives up:** picking stops being a pure function of the level. Bounds come from
the simulation's current state, so the same frame reached two different ways can pick differently.
That is already true of how an effect LOOKS in this editor (`MaxScrubTime`, the provider's scrub
handling), so it is consistent rather than new — and it is written into `PickObjectsJob`'s header,
where the rest of the picking rules live.

The selection border follows the same answer (`InframeSelectionService.BoxOf`), so what an author
clicks and what they then see outlined are one box. **Both halves of that box are taken, not just its
size**: particles are in world space and go wherever they were emitted, so the box is not centred on
the emitter, and taking the size alone drew a correctly-sized rectangle around an object whose
particles were somewhere else. The offset is unrotated and divided by the object's scale for the same
reason the dash thickness is — the strips are the object's children, so `Apply` rotates and scales
whatever they carry. A rotated effect's world AABB is therefore drawn rotated, which is accepted: not
detaching the strips from the object is what makes them follow it for free.

**A scrub reinitializes the graph**, so for the frame after one there are no live particles and no
bounds — which blinked the border to nothing and back. The service remembers the last box each
selected effect was seen at and answers with that instead; the cache lives exactly as long as the
selection. The click in that frame still finds nothing to measure, which is invisible at one frame.

## What stays unpickable, deliberately

`RectObject` and `PrefabObject` placements go to a zero rect and are selected from the hierarchy and
the timelines. They are group nodes; there is nothing drawn to aim at. `PickInvisibleAABB` does NOT
rescue them — it is still the rect, which is now zero — and its doc comment says so, so the setting
is not read as an escape hatch it is not. Giving one a size keyframe (which `OpKeySize` seeds as the
unit square) brings the click back with it.

## What the levels in the repo do

Measured over the five bot-corpus levels, **20 941 objects** — both `game.objs` and the prefab
templates under `resources.prefabs[].objs`:

| type | objects | empty `sz` | share |
|---|---|---|---|
| Shape | 13 685 | **977** | 7.1 % |
| Text | 997 | 0 | 0.0 % |
| Effect | 609 | 609 | 100 % |
| Rect | 3 565 | 3 258 | 91.4 % |
| Prefab | 2 085 | 2 085 | 100 % |
| total | 20 941 | 6 929 | 33.1 % |

Read it as: **977 shapes go invisible until their levels are re-made**, and nothing else is a
surprise — Text never relies on the fallback, and the three group-ish types are exactly the ones
meant to go to zero. There is no migrator and no `[ModelGeneration]` bump (rule 11). The levels are
git-ignored local data and are being regenerated; re-importing them from their `.vgd` sources after
this change produces the sizes directly, since the importer now writes them.

Two further measurements, so the shape of the fallout is on record rather than guessed at:

- **44 objects** are anchor-stretched across a parent whose own `sz` is empty, and every one of those
  parents is a **Shape** — i.e. inside the 977. They are the case that makes the repair a matter of
  correctness rather than of visibility.
- **104 of 10 718** children of empty-`sz` Rect/Effect/Prefab parents shift POSITION, none resize
  (volcano 103, weathergirl 1; rigs whose parent carries a non-centred pivot and whose children
  anchor to it). All under Rect parents, none under an Effect or a Prefab. Bounded by half the
  parent's scale, and accepted: a group node with no size gives an anchor nothing to sit in, which is
  what the decision means.

## Verification

`GamePlayer.Tests` pins the fallback as a LITERAL zero rather than against the constant it comes from
(that assert passed whatever the constant said, so it pinned the plumbing and not the rule), plus the
same object with one keyframe. `PickObjectsTests` covers the three bounds cases — no entry falls back
to the rect, an entry replaces it, and an entry beats a silhouette. `GameEditor.Tests`'
`CreationSeedTests` covers which of the five creations seeds and which does not, the text's own auto
font size, that an undo/redo does not seed either of them twice, and that `OpKeySize` reads the seed
rather than the fallback. `BH.SDK.Tests`' `ABSizeSeedTests` covers both interop directions.
`BH.SDK.UnityExtensions.Tests` covers `ApplyToNoSize` against `ApplyTo`.
`Services.GameEditor.Tests`' `SelectionBorderMathTests` covers the border's offset, its one-strip-per-
corner rule and the direction every edge runs in.

Runs after the change: 6 556 EditMode tests over the eleven project assemblies at
`1_very_easy`…`4_hard`, plus `BH.SDK.Tests` at `5_extreme` — all green.

What no test can answer stays with the author: create one of each of the five types and confirm the
Size field and the Local timeline; check the gizmo handles still have a size (step zero's whole
point); click an effect in the viewport on volcano and weathergirl, where the effects are many and
long, and watch whether a wide AABB starts stealing clicks from what sits under it — it is a box, not
a silhouette, and the stack is ordered by layer.

## What the border itself was doing wrong

Two defects the effect work exposed rather than caused, both in `SelectionBorderMath.CollectStrips`
and both invisible until a border was small enough to hold one or two dashes per edge.

**Every corner was covered TWICE.** All four strips ran the full `outer` span of their own axis, so a
horizontal and a vertical dashed pattern were stacked in each corner square, each cutting into the
other wherever their dashes disagreed — the corners came out visibly unequal, and which of them looked
eaten changed as the pattern crawled. The horizontals keep the overrun (they are what closes a corner)
and the verticals now stop at the object's own half height, which is exactly where the horizontals'
inner faces are: no gap, no overlap.

**The outline was walked in a circle, which made it a swastika.** Dashes are cut from a strip's own
`PointA` (`DashLayout`), so bottom L→R, right B→T, top R→L, left T→B gave each edge the previous one
turned 90° — four-fold rotational symmetry with no mirror in it, which at one or two dashes an edge is
that shape and nothing else. Rotating the object rotated the whole thing with it, which is where it
was noticed. All four strips now run left-to-right and bottom-to-top, so opposite edges carry
IDENTICAL patterns rather than rotated ones; the figure gains a mirror symmetry, and no mirror-
symmetric figure can be a swastika at any dash count. Nothing about the dash length or the zoom was
touched — a tuned number would have moved the shape's threshold rather than removed it.
