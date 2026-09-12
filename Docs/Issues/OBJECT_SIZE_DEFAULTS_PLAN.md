# Object size defaults — zero fallback, per-type seeds, effect picking

Designed, not built. The decision is made; what follows is the order it has to happen in and the
things that bite.

## The decision

**One fallback for an empty `Sizes` track, and it becomes `0, 0`.** A type that genuinely wants a
unit square — `ShapeObject`, `TextObject` — gets an explicit size keyframe written at CREATION
instead. `RectObject`, `EffectObject` and `PrefabObject` get nothing and therefore read zero.

Why not a per-type fallback: the fallback is stated once, in one sentence, in the root `CLAUDE.md`
("empty per-object keyframe collections are valid… uses `defaults.xxx`"), and `FrameMath
.GetGlobalFloat2` takes it as an ARGUMENT while being generic over `TInstance`. Making it depend on
the object's type turns one constant into a table that `BuildInstancesJob` must switch on before
each of seven reads, and that every other slice reader has to learn too. A seed written at creation
is per-type by construction, costs nothing at read time, and can be DELETED by the author — which a
fallback can never offer.

## Step 0 — split the constant, before touching any value

`defaults.size` is two different constants that happen to share a number today, and changing it
without splitting them first zeroes the editor rather than the content:

| consumer | what it actually means | what `0` would do |
|---|---|---|
| `BuildInstancesJob` (`sizeSlice`) | fallback for an empty track — **the thing being changed** | intended |
| `GizmosShapeFactory`, 8 call sites | the base size of every gizmo handle piece | every handle collapses |
| `ColliderOverlayMath` | the collider overlay's own transform | collapses |
| `RectTransform2D.Default` / `Zero` / parameterless ctor (SDK) | the zero state of a transform | zero wherever a default transform is built |
| `OpKeySize` | the value the FIRST size keyframe is seeded with | "add a size key" inserts `0, 0` |

So:

- `BH.SDK.TransformDefaults.Size` stays `(1, 1)`. It is the zero state of a TRANSFORM — what the
  gizmos, the overlays and `RectTransform2D` are asking for — and nothing about this change concerns
  it.
- `BH.Shared.defaults.size` stops delegating to it and becomes its own value, `(0, 0)`. It is the
  fallback for an EMPTY TRACK and nothing else.

The two comments must say which is which, because the whole defect class here is that they read as
the same question.

## Step 1 — the fallback becomes zero

One value change, once the split above exists. Everything that reads `defaults.size` as a fallback
follows automatically.

## Step 2 — per-type creation seeds

`CreateObjectOperation.UpdateCreatedObject(TObject)` already exists as the per-type hook and all four
implementations are currently empty. It is the only place this table lives:

| creation | seeds |
|---|---|
| `OpLevelCreateShapeObject` | one `ScaKey` on `Sizes`, `(1, 1)`, at `FrameRules.MinFrame` |
| `OpLevelCreateTextObject` | the same |
| `OpLevelCreateRectObject` | nothing |
| `OpLevelCreateEffectObject` | nothing |
| `OpLevelCreatePrefabObject` | nothing |

There is precedent in the same file: the viewport's "create it here" gesture already seeds one
`PosKey` for exactly this reason, and its comment is the one to copy — a created object and where it
sits are one decision, not two undo steps.

Consequence to accept: a new Shape or Text carries one keyframe it did not before — one point on the
Size track in the Local timeline, one entry in the file.

This reaches the editor's creation gesture ONLY. Generators and the Afterbeat import build objects
themselves and set their own fields, which is correct rather than a gap.

## Step 3 — `OpKeySize` seeds from the same table

`OpKeySize` currently seeds a first size keyframe from `defaults.size`. After step 1 that is `0, 0`,
so pressing "add a size keyframe" on a shape would insert a zero. It has to read the CREATION table
instead — i.e. the per-type value, not the render fallback. Worth extracting the table into one
small static so the two callers cannot drift.

## Step 4 — repair the repo's own levels

Measured over the five bot-corpus levels, **20 941 objects**:

| type | objects | empty `sz` | share |
|---|---|---|---|
| Shape | 13 685 | **977** | 7.1 % |
| Text | 997 | 0 | 0.0 % |
| Effect | 609 | 609 | 100 % |
| Rect | 3 565 | 3 258 | 91.4 % |
| Prefab | 2 085 | 2 085 | 100 % |
| total | 20 941 | 6 929 | 33.1 % |

Read it as: **977 shapes would silently become invisible**, and nothing else is a surprise — Text
never relies on the fallback at all, and the three group-ish types are exactly the ones meant to go
to zero.

There is no migrator and no `[ModelGeneration]` bump (rule 11 — the game has no players). What DOES
have to happen is a one-off fixup of the repository's own data: write an explicit `(1, 1)` size key
onto every Shape with an empty `Sizes` track under `TestLevels/` and
`Assets/StreamingAssets/levels/`. Those levels are a MEASUREMENT baseline — the bot corpus plays
them end to end — so leaving 977 shapes to vanish does not "break content", it silently invalidates
the corpus. Patch the JSON as bytes, the way `Strings.csv` is patched, and re-run the corpus
afterwards.

## Step 5 — pick an effect by its bounds, not by its rect

With `defaults.size` at zero an `EffectObject` has a zero-area rect, and `PickObjectsJob`'s rule for
anything that is not a `ShapeObject` is "the rect IS the object" — so an effect becomes unclickable
in the viewport. That is not an acceptable side effect for effects specifically: the rect was never
what an author aims at there anyway, which is the long-standing complaint this change is the
occasion to fix.

**Pick an effect by the bounds its particles actually occupy.**

Where the bounds come from — verified against the live API rather than assumed:

- `VisualEffect` has **no** `GetComputedBounds`. It has `GetParticleSystemInfo(name|nameID)` →
  `VFXParticleSystemInfo { bounds, aliveCount, capacity, sleeping }`, per system, plus
  `GetSystemNames()` / `GetParticleSystemNames()` to enumerate them.
- The cheaper union is the component's own `Renderer` (`VFXRenderer`): `Renderer.bounds` is the
  world-space AABB of everything the effect draws, one call, no enumeration.

Start with `Renderer.bounds`; fall back to the per-system union only if the single box proves too
coarse in practice.

How it reaches the job:

- `EffectsProvider` already owns the `VisualEffect[]` pool and the slot → object mapping, on the main
  thread.
- `PickAll` is called from a CLICK (`SelectionService.Process` → `OverlapDetectionProvider.PickAll`),
  on the main thread, not per frame. So the bounds map is **filled on demand, immediately before the
  pick**, never per frame — one managed call per live effect per click, and zero cost while nobody
  is clicking.
- `PickObjectsJob` takes a `NativeHashMap<ObjectId, <aabb>>`; an entry's PRESENCE is what says "test
  this one by bounds instead of by its rect". No new type discriminator is needed in the job.

### The risks, in the order they can kill the step

Written out rather than summarized, because whoever builds this will not have the conversation that
produced it.

**1. The bounds mode of the shipped VFX assets — CHECK THIS FIRST, BEFORE WRITING ANY CODE.**
VFX Graph computes a system's bounds in one of three modes, set per system in the graph:

- *Manual* — the author types an AABox. The renderer then reports THAT box wherever the particles
  actually are, so bounds picking is no better than the rect and this whole step buys nothing.
- *Recorded* — a box captured once in the editor from a recorded run. Same problem at runtime: it is
  a constant, not a measurement.
- *Automatic* — computed per frame from the live particles. This is the only mode the step works
  against, and it is not free: it costs a per-frame reduction over the particle buffer.

How to check: open each asset under the effect library, read the bounds mode of every system. If
they are not Automatic, the decision is between switching them (a per-asset edit with a per-frame
cost that has to be measured on an Adreno-class device, not on this desktop) and abandoning the step
for the fallback below. **Do not start the plumbing before this is answered.**

**2. `VisualEffect` has no `GetComputedBounds`.** Verified by reflection against the live API in this
project, not assumed from documentation. What exists:

- `GetParticleSystemInfo(string name)` / `(int nameID)` → `VFXParticleSystemInfo` with the fields
  `bounds`, `aliveCount`, `capacity`, `sleeping`; enumerate systems with `GetSystemNames()` /
  `GetParticleSystemNames()`.
- the component's `Renderer` (`VFXRenderer`) — `Renderer.bounds` is the world-space AABB of
  everything the effect draws, one call, no enumeration.

Start with `Renderer.bounds`. Go per-system only if the union proves too coarse, and remember that
the per-system call allocates a string lookup unless the `nameID` form is cached.

**3. An empty or sleeping effect has no useful bounds.** `aliveCount == 0` (or `sleeping`) means
there is nothing on screen to aim at, and the reported box is whatever was last computed. Treat
"no live particles" as "no entry in the map", so such an effect falls through to whatever the
no-entry path does rather than offering a stale box somewhere the author cannot see anything.

**4. Culling.** A culled `VisualEffect` may report stale bounds; `VisualEffect.culled` says so. An
effect outside the camera cannot be clicked anyway, so this is a guard rather than a problem — but
it must be a deliberate guard, since a stale box is worse than no box.

**5. Bounds are not a pure function of the model.** They depend on the simulation's current state, so
the same frame reached two different ways can pick differently. That is already true of how effects
LOOK in this editor (see `MaxScrubTime` and the effect provider's scrub handling), so it is
consistent rather than new — but it changes picking from "a function of the level" into "a function
of what is on screen", and that belongs in `PickObjectsJob`'s own header where the rest of the
picking rules are written down.

**6. It is an AABB, not a silhouette.** A long trail gives a large clickable box that overlaps
everything near it, and the picker orders a stack by LAYER, so an effect with wide bounds will sit in
front of things the author is trying to click. Worth measuring on a real level before calling the
step done; if it bites, the per-system union (risk 2) narrows it, and nothing narrows it further
short of testing particles, which is not on the table.

**7. The editor/player split.** `EffectsProvider` is shared with the game, where nothing picks
anything. Filling the map must be on demand from the click path and must not appear in a player
build's per-frame work.

### If the step cannot be made to work

The fallback position is a **minimum pick box**: `PickObjectsJob` treats a zero-area rect as a small
fixed on-screen square (scaled by zoom like every other on-screen size in this editor). That restores
clickability for every zero-size type — effect, rect and placement alike — at the cost of being a
made-up number. It is strictly less good than bounds for effects and strictly better than nothing for
the other two, so it may be worth having regardless.

## What stays unpickable, deliberately

`RectObject` and `PrefabObject` placements go to a zero rect and are selected from the hierarchy and
the timelines. They are group nodes; there is nothing drawn to aim at. `PickInvisibleAABB`
(`GameEditorSettings`, off by default) does NOT rescue them — it is still the rect, which is now
zero — and that is worth stating in its own doc comment so the setting is not read as an escape
hatch it is not.

## Verification

- `Core.Tests` / `GamePlayer.Tests`: an object with an empty `Sizes` track reads `(0, 0)`;
  `FrameBuildIntegrationTests` already asserts against `defaults.size` and follows the value.
- `GameEditor.Tests`: each creation operation seeds (or does not seed) the size key its type is
  supposed to; `OpKeySize` seeds the per-type value rather than the fallback.
- By hand: create one of each of the five types and confirm what the Size field and the Local
  timeline show; check that a gizmo still has handles (step 0's whole point); click an effect in the
  viewport.
- The bot corpus after step 4, against the run taken before it.
