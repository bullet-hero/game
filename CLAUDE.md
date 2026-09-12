# CLAUDE.md

Guidance for Claude Code working in this repository.

**This file is a navigator, not an encyclopedia.** It carries what must never be got wrong, the rules
that no file-touch can predict, and a map. Everything else lives one hop away and loads when it is
needed — see the map at the bottom.

## Project overview

Bullet Hero is a rhythm / bullet-hell hybrid, built less as "just a game" than as a **universal
engine for the genre** — more functionality than *Project Arrhythmia* and *Just Shapes & Beats* put
together, though still short of *Geometry Dash 2.2*. Keep that framing: prefer generic, data-driven
solutions over hardcoded one-level tricks.

- **Platforms**: PC (Windows, Linux, Mac) and mobile (Android, iOS), **all first-class** — this is
  the project's main differentiator. Consoles and VR are possible future targets.
- **Distribution**: every storefront reachable — Steam, Google Play, App Store, RuStore, VK Play, and
  eventually the Chinese stores.
- **Open SDK**: the level/save data model is deliberately open-sourced at
  [bullet-hero-sdk](https://github.com/vertoker/bullet-hero-sdk) (vendored as
  `Assets/Plugins/BulletHeroSDK`) — for player-data longevity, integrations with other rhythm games,
  faster security/bug turnaround, and third-party modding tools.
- **Competitor interop**: *Afterbeat* (formerly *Project Arrhythmia*) is implemented **both
  directions** — `.vgd`/`.vgm`/`.vgt`/`.vgp` in and out, covering levels, metadata, themes and
  prefabs. It lives in `Assets/Plugins/BulletHeroSDK/Interop/AfterBeat`; import is the
  `gen_level_afterbeat` generator, export is a folder write from the editor. *Just Shapes & Beats* is
  a goal, not code. *Geometry Dash* import needs a more flexible engine first.
- **In-game level editor**: built on UI Toolkit like a flexible web page, purpose-built to fix what
  the author considers *Project Arrhythmia*'s editor's biggest weakness — functional but rigid.
- **Level portability**: a level is just a folder of files the game interprets. Zip it, send it,
  unzip, play.
- **Future**: a companion website in the style of *osu!* / *Geometry Dash*, and a community — the
  game needs one to survive.

## Technical overview

Main philosophy: **no legacy** — only Unity-native APIs that are new *and* proven stable (vetted for
roughly a year or more). Prefer the newest applicable API over an older one even if the older one is
more familiar.

| Area | Choice | Where the reasoning lives |
|---|---|---|
| Engine | Unity 6, latest stable (not LTS) | — |
| Architecture | Unity ECS + Jobs + Burst | `Assets/Code/GamePlayer/CLAUDE.md` |
| Rendering | Unity Entities Graphics; level content draws through exactly **two** materials, opaque and transparent, with per-shape baked geometry | `Assets/Code/Core/CLAUDE.md` |
| Pipeline | URP — a custom SRP was considered and is not justified; URP's post-processing templates would have to be reimplemented | — |
| Effects | Unity VFX Graph, treated as optional | `Assets/Code/GamePlayer/CLAUDE.md` |
| Text | UniText (`media.lightside.unitext`). **TextMeshPro is gone** — no component, no asset, `Assets/TextMesh Pro` deleted; `com.unity.ugui` survives only as a transitive dependency, so the `TMPro` namespace still compiles and that is not a usage | `Assets/Code/GamePlayer/CLAUDE.md` |
| Anti-aliasing | **MSAA**, with FXAA offered; **TAA/STP deliberately not offered at all** (ghosting behind fast bullets is a readability problem, and the jitter fights the Glitch effects). HDR ships **off** everywhere | `Assets/Code/Services/Root/CLAUDE.md` |
| Colour space | **Gamma, deliberately** — the whole colour path is pass-through (zero sRGB/linear conversions project-wide), nothing here is lit, and an authored colour is the colour on screen. Reversing it repaints every existing level | `Docs/Issues/COLOR_SPACE_HISTORY.md` |
| Collision | custom (`vertoker.CollisionDetection2D`) | package repo |
| UI | UI Toolkit, rendered **into its own render texture** and composited by a renderer feature — an overlay panel does not survive URP post-processing either way | `Assets/Code/Services/Root/CLAUDE.md` |
| Camera effects | standard URP post-processing templates | — |

Subsystem records — Android storage, safe area and corners, screen orientation, keybindings, control
devices, interface sound, build specifications, launch arguments, versions — are all in the map below.

## Rules

**The eleven rules keep their original numbers** — they are cited by number across the design
records in `Docs/`, so the numbering is a fixed vocabulary. Seven are stated here in full; four moved
into `.claude/rules/` and load with the files they govern, leaving a one-line stub here.

### 1. Code and text first

`.cs` code and text content (mostly `.md`) stay the primary medium — write changes there whenever the
change can live there. Unity serialized assets are governed by `.claude/rules/unity-assets.md`, which
loads when one is touched; `.uxml`/`.uss` by `.claude/rules/ui-toolkit.md`.

### 2. No commit

**Never commit. Only the author commits.**

If the author ever asks for a commit explicitly, its message carries **no trailers at all** — no
`Co-Authored-By:`, no `Claude-Session:`, no "Generated with Claude Code". The author is the sole
author of every commit in this repo, and the history was rewritten once already to make that true.

### 3. Only English in the repo, only Russian in conversation

Write comments and in-repo text only in English. When talking to the author — chat replies,
explanations, questions — **always respond in Russian**. This is mandatory, not a preference.

**Comment placement is part of this rule, not a style preference:**

- **Never split a declaration from its XML doc.** `/// <summary>` must sit directly on top of the
  member, with only its attributes between them. Wedging a `//` block between the `<summary>` and the
  attributes/signature is forbidden — it buries the declaration and breaks the
  doc-comment-then-declaration shape every file here follows.
- **A long `//` explanation block goes *above* the XML doc**, separated by exactly one blank line
  from everything around it. That separation is what makes it read as a standalone note rather than
  as part of the member below.
- **Reserve those blocks for fundamental things** — a non-obvious invariant, a rejected alternative
  and why, a decision that will look like a mistake to the next reader, a cross-file contract that
  must stay in lockstep. Anything smaller belongs inside the `<summary>` itself, or as a short
  trailing `//`. Don't narrate what the code already says.

### 4. BulletHeroSDK is a full part of the project

A separate library designed for open source, but treat it as a full part of this project that happens
to live elsewhere (`Assets/Plugins/BulletHeroSDK`, its own submodule). Working inside it is governed
by `.claude/rules/sdk-format.md`.

### 5. Only the author creates assembly files

Only the author creates or adds `.asmdef` files, including new `*.Tests` assemblies. If a task
genuinely needs a new assembly, don't create the `.asmdef` yourself — ask, and proceed with the rest
of the work regardless. The `add-test-assembly` skill carries the full checklist and why that ask
blocks the file rather than merely delaying it.

### 6. UI Toolkit: `.uxml` and `.uss` are both editable, but placement is fixed

Both are plain text and freely editable; what is fixed is **where** a declaration lands. The full
rule loads with the files it governs — `.claude/rules/ui-toolkit.md`.

### 7. Unity MCP: read and test freely, mutate only with permission

Read-only inspection and running tests need no permission; anything that changes content or editor
state needs the author's. Always loaded, as `.claude/rules/mcp-usage.md`.

### 8. Every test carries its three attributes

`[Author]` plus the two `[Category]`s, and no `Tests/` folder exists without its own `Metadata.cs`.
A generation-time requirement, not a cleanup pass. Loads with any test file —
`.claude/rules/tests.md`.

### 9. Response style: compressed shorthand

Replies and reasoning to the author use dense telegraphic style, not full prose:

- Drop pronouns, articles, connective filler; use maximally dense phrasing — explain further only if
  asked.
- No politeness, apologies, or filler ("вот ответ", "я думаю", "попробую", "конечно", "подожди").
- Use abbreviations ("т.е.", "т.к.", "и т.д.", "и т.п.") instead of spelling things out.

### 10. Naming the format: read `Docs/NAMING.md` before adding or renaming a JSON key

A key's length is a function of how many of them a level can contain; keys are 52% of a level file's
bytes. Loads with the SDK — `.claude/rules/sdk-format.md`.

### 11. No migrations before release — the format may simply break

**The game is in development and has no players, so there is no file on anyone's disk worth
preserving.** A change to the on-disk format is made *in place*: change the model, change the key,
done. No snapshot, no migrator, no compatibility shim, and no `[ModelGeneration]` bump to mark it.

The full statement, including what this does NOT mean and what it costs, is in
`.claude/rules/sdk-format.md`.

### Rules that load with the files they govern

| File | Loads when you touch | Carries |
|---|---|---|
| `.claude/rules/unity-assets.md` | `.asset` `.prefab` `.unity` `.meta` `.mat` | what may change without asking, and what may not |
| `.claude/rules/ui-toolkit.md` | `.uxml` `.uss` | where a declaration lands; the radius scale; four traps |
| `.claude/rules/tests.md` | `**/Tests/**/*.cs` | the three mandatory attributes, `Metadata.cs`, the difficulty scale, where a test goes |
| `.claude/rules/sdk-format.md` | `Assets/Plugins/BulletHeroSDK/**` | JSON key naming, no-migrations, the generated model contract |
| `.claude/rules/mcp-usage.md` | *always* | read/test freely, mutate only with permission |

## Architecture

### `Assets/Code` — the layer map

Each top-level folder is its own asmdef, layered bottom-up (rootNamespace `BH` everywhere). **Each
has its own `CLAUDE.md`, which loads when you work in it.**

- **Shared** — engine-light cross-cutting utilities: `Async`, `Collections`, `Extensions`, `Logging`
  (`BHLogger`), `Primitives` (bitsets, 64-bit vector types, `SerializableGuid`), `Spatial`, `States`,
  `Transforms`, `Utils`, plus an `AsmRefs/` folder that compiles one file into Unity's own
  `Unity.Collections` assembly. No dependents below it.
- **Core** (→ Shared) — engine-agnostic domain models and services: `Models`, `Services`
  (`ResourceManager`, Addressable/File/Web loaders, registries for colliders/textures/shape
  meshes/fonts), `Extensions`, `Utils`. Also owns the one Editor-only assembly inside a runtime
  layer, `Core/Editor` — the shape-mesh baker.
- **GamePlayer** (→ Core, Shared) — the runtime level-playback/simulation engine. Jobs + Burst +
  DOTS: `Jobs/`, `Providers/` (`RenderInstancesSystem : ISystem`), `Models/`, `PostProcessing`.
- **GameEditor** (→ Core, Shared — **NOT** GamePlayer) — engine/UI-agnostic level-*editing* domain
  logic: the operation/command pattern and undo/redo, `Composites`/`Values`.
- **Services.\*** (→ Core, GamePlayer, GameEditor, Shared as needed) — the composition/UI layer, one
  assembly per screen. `Services.Shared` holds what all of them share.
- **Specifics.\*** (`Assets/Code/Specifics/`, → `Services`, never the reverse) — everything a build
  has because of WHERE it ships or WHAT it runs on, one assembly per integration. Answers downwards
  only through a static delegate the lower layer owns.

`Assets/Code/Architecture/` is **not source code** — ScriptableObject assets consumed by the
`com.vertoker.assemblybuilder` package to manage asmdef references visually. Don't confuse it with
dependency injection.

### The in-game level editor is not Unity Editor tooling

`Assets/Code/GameEditor/` is the editing domain logic; `Assets/Code/Services/GameEditor/` is the
VContainer scope and UI Toolkit screens wrapping it. Its **viewport gizmos** are ordinary inframe
render objects, unrelated to `MonoBehaviour.OnDrawGizmos`. `Assets/Code/Services/Editor/` is the
genuine Unity Editor tooling.

## Invariants

Four things are expensive to get wrong and belong to no single folder, so they live here in full.

### Frames, spans and the timeline

One convention, expressed by a type rather than by agreement. It replaced a `StartFrame`/`EndFrame`
pair that playback read as inclusive and the editor as half-open, so two objects authored back to
back both rendered on the frame they shared.

- **THE TIMELINE COUNTS FROM ONE.** Frames are `1 … FrameDuration`; frame `f` covers
  `[(f-1)/fps, f/fps)`, so frame 1 begins at t = 0 and audio needs no compensation. The number an
  author reads off the playhead, the number the model holds and the number in the file are the same
  number — there is no display offset anywhere, by design.
- **A frame is a cell, time is a boundary.** A timeline of `FrameDuration` frames holds
  `1 … FrameDuration`; `FrameDuration + 1` is the end boundary, not a frame. The playhead sits on a
  cell, the loop end and the ruler's right edge on the boundary. Never write that relationship by
  hand: `FrameRules.LastFrameOf` / `CountOf` / `EndBoundaryOf` are the three derivations, and they
  exist because "the last frame of a timeline N frames long" used to be spelled `N - 1` in about
  twenty places, each of which had to be found and inverted when the origin moved.
- **Three kinds of number, and only one of them shifts.** A **FRAME** is a position and starts at
  one. A **COUNT** is how many frames something lasts. A **DELTA** is a difference between two
  frames. Confusing the first two is the failure mode of this whole area, which is why
  `FrameUtils` carries `ToFrame`/`ToTime` for a position and `ToFrameCount`/`ToSecondsCount` for a
  length rather than one pair for both — and `ABTimeMap` mirrors the split for the interop crossing.
- **`FrameRules.NoFrame` is zero and is never a frame.** It is the answer when there is no frame at
  all: a lookup that found nothing, a field not yet set, a level holding no content. It is NOT an
  index sentinel — `List.IndexOf`, enumerator cursors and the blob's null-length prefix keep their
  own `-1`, and the two often sit in neighbouring methods.
- **`FrameSpan`** (`BH.SDK.Models.Primitives`) is the only lifetime type: half-open
  `[Start, Start + Duration)`, always `Start >= FrameRules.MinFrame` and `Duration >= 1` — no illegal
  value is representable, since the constructor clamps and BOTH fields are stored biased by their own
  floor. That bias is what makes the all-zero bit pattern the smallest LEGAL span rather than an
  illegal one, which matters because `default(T)`, `Reset()`, an unassigned struct field and a
  converter degrading a corrupt file all produce it. Two packed ints, with the two anchor flags in
  their sign bits (`FrameRules.MaxFrameDuration` is ~2^20, so bit 31 is provably free). The wire form
  is always exactly two numbers, each negated when its own edge is anchored (`FrameSpanConverter`) —
  the in-memory packing never reaches the file, and since no legal number is zero the negation needs
  no offset at all. `FromBounds` clamps the START before taking the length, so an out-of-range start
  loses the illegal end instead of silently lengthening the span.
- **A local frame is a frame, not an offset.** A keyframe's `Frame` is local to its owning object's
  span, and the span's own first frame is local `FrameRules.MinFrame` — `FrameSpan.ToLocalFrame` /
  `ToGlobalFrame` are the only conversion. This is what the keyframe inspector shows, and it is why
  the origin moved in the first place.
- **`LastFrame` converts a half-open span to an inclusive one**, and the only consumer is `Core`'s
  `IdsGroup`, which feeds the vendored interval tree — that tree matches on `[From, To]` with both
  ends included and has no half-open query. Nothing else may convert.
- **A child's span must lie inside its parent OBJECT's**; a root object is *not* bounded by the
  level's own length — running past the end of the level is legal, it simply never plays. **Inside a
  PREFAB TEMPLATE there is exactly one root object and it is `Prefab.Root`**: everything else hangs
  off it, whether it says so or leaves the reference unset, so it has a parent object like any other
  and is clipped and anchor-resolved against `Root.Span` (which is the template's whole timeline).
  `FrameSpanFitMath` resolves that parent through `ObjectScopeExtensions.TryGetObject`, never
  through `Objects` — the root is a FIELD. The
  runtime's failure mode for a violated child is that it is NOT DRAWN: `BuildInstancesJob` now tells
  an orphan (a child whose parent is absent from this frame) from a real root and clears its Active
  for that frame - it used to compose it against the scope root instead, which drew it at its own
  local transform, i.e. at the origin. Silent either way, so containment is still enforced by
  **resolving on read, never by
  storing the clipped value**: `RectObject.Span` is the AUTHORED span and only an explicit edit of
  that object writes to it, while `Core`'s `FrameSpanFitMath.TryResolve` computes what it actually
  plays as (`false` = nothing of it plays), exactly like `LayerMath.GetGlobalLayer` computes an
  effective layer without collapsing `obj.Layer`. That is what makes shrinking a parent reversible.
  The split runs through `LevelState` too, and swapping the halves is silent: `Ids.Frame2Id` takes
  the resolved span, `RectInstance.startFrame` stays authored, because keyframes are stored local to
  it. `GameEditor`'s `SpanStateResync` re-mirrors a subtree after an edit. **Validation says nothing
  about an overhang**: it is legal authored data behaving exactly as designed, and reporting it
  (`GraphRule.ChildSpanOutsideParent`, removed) meant an issue logged on every load of a level that
  was fine. Fitting the lifetimes is an edit the author asks for — the SDK generator `mod_span_fit`
  (`SpanFitGenerator`). **No graph finding carries a repair**: every one of them is a content
  decision the author has to make, which is why `GraphIssue` has no fix machinery at all.
- **Anchors** (`FrameAnchor.Start`/`End`) mean "this edge follows the parent's". Moving a start onto
  the parent's own start anchors it — on the move, not on the state: an edge already sitting there
  whose anchor the author explicitly unticks stays unticked (`FrameSpanView.Emit`). Forcing on the
  state instead makes the Start toggle impossible to untick, since it re-ticks itself inside the very
  emit that cleared it. Anchors are editor intent stored in the model; they change nothing at
  playback time. **What an EDITOR shows for an anchored edge is the PARENT's edge**, since nothing
  re-snaps the stored one when the parent is later edited — `FrameSpanFitMath.ResolveAnchors`,
  resolved on read like everything else here and shared by the two surfaces that answer it (the
  inspector's span block and the Local timeline's own length, which drew 120 frames of ruler for an
  object stopping at 90 while it had a copy of its own). An UNANCHORED edge outside its parent keeps
  showing what the author typed.
- **Blending never involves a span.** `FrameMath.GetLerpT` interpolates by time between two
  neighbouring keyframes; the span only clips which frames exist.

### Randomness is addressed, not drawn

A `RandomMinMax[Step]`/`RandomRect[Step]`/`RandomCircle` value resolves to
`Hash(seed, keyframe frame, effective layer, span start frame, track, channel)` — no generator state,
so the same level plays the same on any device, in any job order (`Shared`'s `HashRandom`, `Core`'s
`RandomSource`/`RandomKey`/`RandomTracks`).

The key is built from numbers the **author edits in the editor**, never from an `ObjectId`, so a run
is reproduced by reproducing the layout. The layer is the effective one
(`LayerMath.GetGlobalLayer`, parent chain summed — so reparenting rerolls a subtree, same as it moves
it in draw order); two objects sharing an effective layer *and* a start frame therefore draw the same
numbers, which is a documented trade-off, not a bug.

The seed resolves in three tiers — launch override (`LevelPlayerInfo.Seed`), then
`Level.Settings.Seed`, then a freshly generated one; `LevelRules.NullSeed` (0) is "not set" and is the
default everywhere, so an ordinary level still rerolls on every load. VFX Graph effects are seeded the
same way through `VisualEffect.startSeed`.

### Empty per-object keyframe collections are valid, not missing data

An object's `Positions`/`Rotations`/`Scales`/`Sizes`/`AnchorsMin`/`AnchorsMax`/`Pivots` (each a
`NativeListedHashMap<int, ...KeyState>` slice, one per field, on `RectInstancesGroup` etc.) can
legitimately have zero keyframes — that just means the object uses the fallback in
`BH.Shared.defaults` (`defaults.position`, `defaults.size`, …) for that field.

`FrameMath.GetGlobalFloat2`/`GetGlobalFloat`/etc. already implement this
(`if (slice.Length == 0) return fallbackValue;`). **Any other code that reads one of these slices
directly (`TryGetSlice` + `slice[0]`) must apply the same `defaults.xxx` fallback explicitly** instead
of assuming at least one keyframe exists, skipping the object, or throwing on an empty slice.

**`defaults.size` is ZERO, and it is the one fallback that is not a value an author would recognise.**
An object with no size keyframes has no extent of its own — that is what a `RectObject`, an
`EffectObject` and a `PrefabObject` placement ARE, group nodes with nothing drawn. A type that wants
the size it draws at is given an explicit keyframe at CREATION instead (`GameEditor`'s `SizeSeed` over
`UserSettings.GameEditor.Creation`, and the Afterbeat importer's own `SeedSize`), because a seed can be
deleted by the author and a fallback never can. `BH.SDK.TransformDefaults.Size` stays `(1, 1)` and is a different question — the zero state of a
TRANSFORM, which is what the gizmo handles, the collider overlays and `RectTransform2D.Default` ask
for; reading the two as one question is the defect class that split them.

Three consequences, all of them by design: a group node **cannot be clicked** in the viewport (its rect
is what a click tests, and `PickInvisibleAABB` does not rescue it — an effect answers with its
particles' bounds instead, see `PickObjectsJob`); a child anchor-stretched across such a parent gets
**no rect either**, since `RectTransform2D.Apply` adds `parent.size * (anchorMax - anchorMin)`; and an
effect's particles are **not** scaled by its rect at all (`RectTransform2D.ApplyToNoSize`), which is
what keeps a zero-sized effect visible.

### `Layer` is parent-relative everywhere, never absolute

An object's effective draw order is its own `Layer` plus every ancestor's, both at runtime
(`RectTransform2D.Apply` does `layer += parent.layer`) and at edit time (`Core`'s
`LayerMath.GetGlobalLayer` walks the `IObjectScope` parent chain — **use it, don't read `obj.Layer`
and call it the answer**).

Authored layers are clamped to `ValueRules.[Min|Max]Layer`; the bands above that
(`MinLayerSelection`, `MinLayerGizmos`) are reserved for the editor's own overlays so they always draw
on top of level content.

## Conventions

- Log via `BH.Shared.Logging.BHLogger`, not `Debug.Log` directly (it handles Editor vs.
  Android/runtime formatting).
- Events go through UniRx (`private readonly Subject<T> _x = new(); public IObservable<T> X => _x;`),
  not plain C# `event Action<T>` — the pattern used everywhere across `Services.*`/`GameEditor`.
  Dispose the `Subject`s alongside the rest of the type's own disposables.
- New gameplay/editor features that need DI register in the relevant `*Scope.cs`, not resolved
  manually. New asmdef reference changes go through the AssemblyBuilder assets in
  `Assets/Code/Architecture/`, not by hand-editing GUID lists.
- Prefer generic/data-driven implementations over per-level or per-pattern special cases, in line
  with the "engine, not just a game" goal.
- **Anything that WRITES takes the single busy slot** (`Services.Shared`'s
  `BusyGateService.TryEnter`, `using` the handle), whether it goes through `EditorService` or does its
  own file IO in a view — a second press is then dropped silently instead of starting a concurrent
  write against the same path. Greying the button (`BusyButtonView`) is an affordance on top of that
  and never a substitute: a shortcut and the command palette reach the service without one.
  `BH.Shared.Async`'s `AsyncRunner` is **not** a guard either — `CallAsync` cancels the run in flight
  and starts another.

## Running tests

Writing one is `.claude/rules/tests.md`, which loads when you touch a test file. **Which tests to run
is decided by what the session is DOING**, which no file-touch predicts, so it is here.

**There are FOUR modes** — not picked per task by judgment, and not by how risky the change feels.
Picking by feel is how a session ends up either running the whole suite after every edit (and then,
when that costs minutes, running nothing at all) or shipping a task having exercised one assembly.

| Mode | Scope | Taken when |
|---|---|---|
| **Pinpoint** | only the tests this session itself wrote or edited | while writing code — every iteration |
| **Pinpoint assemblies** | every test in the assemblies those tests live in, minus `5_extreme` | the final run of a task |
| **Broad** | every project assembly, minus `5_extreme` | by necessity, on Claude's own call |
| **Everything** | every assembly, every difficulty | ONLY with the author's explicit permission |

**Pinpoint** is `test_names` and nothing else — a fixture name is usually the right granularity:

```
run_tests(mode: "EditMode", test_names: ["BH.SDK.Tests.FrameSpanTests"])
```

**Pinpoint assemblies** is those tests' own assemblies at every difficulty but the last:

```
run_tests(mode: "EditMode",
  assembly_names: ["Core.Tests", "..."],
  category_names: ["1_very_easy", "2_easy", "3_normal", "4_hard"])
```

`run_tests` has no exclude parameter, so "everything but extreme" is spelled by listing the other four
categories. **`5_extreme` stays out even here — unless the session WROTE one**, in which case that
test is pinpoint work and runs by `test_names` whatever its category says.

**Broad** is the same category list over all eleven EditMode project assemblies — the ones whose
`Self` category is `BH.`-prefixed, which is the same set expressed as a layer filter instead of an
assembly one. Take it when a change plausibly reaches past the assemblies it was made in: a model, a
rule, a shared service, an SDK contract. That call is Claude's and needs no permission, only a reason
to state.

**Everything** — every assembly at every difficulty, `Services.Game.Tests` included — is the author's
to ask for. **That assembly is on no other mode's list on purpose**: it is PlayMode, every case is
`5_extreme`, one run plays whole levels end to end, and it belongs in a ParrelSync clone with
`Assets/Code/Services/Game/Tests/README.md` read first.

**`5_extreme` on its own is Claude's to run without asking** — by necessity, never by routine. A
change to SDK serialization, crypto, packaging or AfterBeat interop, or to `Core`'s
file/envelope/backup services, is a change to exactly what those fixtures cover.

The two filter kinds **AND** across each other and **OR** within one, and both are needed:
`assembly_names` alone drags the heavy tests back in, `category_names` alone pulls the vendored
packages in. Fixed overhead per run is a couple of seconds, so narrowing is nearly free.

Everything under `vertoker.*` stays out of every routine run: vendored packages with their own repos
and release cycles, stable, and they don't change when project code changes. Run that package's
assembly on its own when its own code was touched.

**Goal**: most of the codebase should end up covered. Whenever a change can reasonably be tested,
write the tests in the corresponding assembly.

## Verification

Automated tests are Claude's to run via `unity-mcp` — run them after a change that touches tested code
and report the actual numbers. Everything the suite can't answer (does it *look* right, does it *feel*
right, does it hold up in Play mode) stays with the author, so **end each task with explicit, concrete
steps to check it by hand**: which scene/screen to open, what to click, what output confirms success.

There is no separate lint/format command; code style is enforced via ReSharper/Rider `.DotSettings`
files checked in alongside each `.csproj`.

## The map

Read the row that matches the question you arrived with.

### Subsystems

| The question | The file |
|---|---|
| How does a file get in or out on Android? Why is there no storage permission? | `Docs/Architecture/ANDROID_STORAGE.md` |
| Why does every screen have a margin? What are `safe-area-bleed` and the radius rungs? | `Docs/Architecture/UI_LAYOUT.md` |
| Can the player turn the phone over? Who decides the axis? | `Docs/Architecture/SCREEN_ORIENTATION.md` |
| How is a keyboard shortcut resolved and rebound? | `Docs/Architecture/KEYBINDINGS.md` |
| How is the avatar steered? What are the four devices and three modes? | `Assets/Code/Services/Shared/Controls/CLAUDE.md` |
| What sound does a control make, and who decides? | `Docs/Architecture/INTERFACE_SOUND.md` |
| How does the avatar move? Why can't those constants be retuned? | `Docs/Architecture/AVATAR_MOVEMENT.md` |
| What is the ring around the player? Where is the hitbox really? | `Docs/Issues/AVATAR_HUD_HISTORY.md` |
| What does a build differ by? What are the three scripting symbols? | `Docs/Architecture/BUILD_SPECIFICATIONS.md` |
| What can the client be told before it opens anything? | `Docs/LAUNCH-ARGUMENTS.md` |
| Which of the three version numbers do I raise, and how? | the `version-bump` skill → `Docs/VERSION-BUMP.md` |
| How is the game assembled? Why is there one `PanelRenderer`? | `Docs/Architecture/COMPOSITION.md` |
| How does undo/redo branch? What is the History tab? | `Docs/Architecture/OPERATION_GRAPH.md` |
| Which submodule, vendored plugin, UPM or NuGet package, and which trap? | `Docs/DEPENDENCIES.md` |
| How is a level image decoded? Who decides the format? | `Docs/Architecture/TEXTURE_LOADING.md` |
| What is a bot allowed to do, and how is it measured? | `Docs/Bots/README.md` |
| How does a level become a portable package? What is encrypted? | `Docs/Issues/PACKAGE_HISTORY.md` |
| Why does the timeline count from one, and what may I NOT shift? | `Docs/Issues/FRAME_ORIGIN_HISTORY.md` |
| Where does the beat grid come from, and what reads it? | `Assets/Code/Services/GameEditor/Timelines/CLAUDE.md` |
| Where does a lost run come back to? | `Assets/Code/Services/Game/CLAUDE.md` |
| What does the menu draw behind its buttons? | `Assets/Code/Services/Menu/CLAUDE.md` |
| What has a player done, and where is it kept? | `Assets/Code/Services/Shared/Statistics/CLAUDE.md` |
| How does a prefab placement diverge from its template? | `Assets/Plugins/BulletHeroSDK/Models/Resources/CLAUDE.md` |

### Layers

| Working in | Read |
|---|---|
| bitsets, native-collection helpers, the FSM, pooling, `BHLogger` | `Assets/Code/Shared/CLAUDE.md` — **per-subfolder**, that file is the index |
| shapes (there), `LevelState` and determinism (`Models/`), registries and loading (`Services/`) | `Assets/Code/Core/CLAUDE.md` — **per-subfolder**, that file is the index |
| the per-frame job pipeline, Burst, the opaque/transparent split | `Assets/Code/GamePlayer/CLAUDE.md` — **per-subfolder**, that file is the index |
| operations, undo/redo, Prefab Mode / `TargetScope` | `Assets/Code/GameEditor/CLAUDE.md` — **per-subfolder**, that file is the index |
| the editor's screens, timelines, inspector, gizmos, generators | `Assets/Code/Services/GameEditor/CLAUDE.md` — **per-subfolder**, that file is the index |
| app-wide services, the panel, hints, settings | `Assets/Code/Services/Root/CLAUDE.md` — **per-subfolder**, that file is the index |
| controls, statistics, search, levels, the busy gate | `Assets/Code/Services/Shared/CLAUDE.md` — **per-subfolder**, that file is the index |
| checkpoints, the HUD, the bot corpus | `Assets/Code/Services/Game/CLAUDE.md` |
| the menu and its background arena | `Assets/Code/Services/Menu/CLAUDE.md` |
| Steam, Android SAF, per-channel integrations | `Assets/Code/Specifics/CLAUDE.md` |
| the level format, models, serialization, validation, generators | `Assets/Plugins/BulletHeroSDK/CLAUDE.md` — **per-subfolder**, that file is the index |
| **any UI string, key, the string table, the CSV or the sheet** | `Assets/Addressables/CLAUDE.md` — **read it first, every time** |

### Design records and everything else

`Docs/Issues/` is the record of decisions, in four shapes: **`*_HISTORY.md`** (what was tried,
measured and refuted for one subsystem — read the relevant one before diagnosing a problem in that
area; a "ruled out" line is scoped to the failure it was tested on), **`*_ANALYSIS.md`**
(feasibility, no code written), **`*_SPEC.md` / `*_PLAN.md`** (designed, not yet built) and
**`AFTERBEAT_ISSUE.md`**, the Afterbeat interop reference. `Docs/*_PLAN.md` at the top level is
likewise work not yet done.

Documents that answer nothing in the map above but exist:

| Subject | File |
|---|---|
| what may be sold, forked or re-used, and the enforcement plan | `Docs/LICENSING-STRATEGY.md`, `Docs/LICENSING-CLIENT.md`, `Docs/LICENSING-ENFORCEMENT-PLAN.md` |
| how to profile this game, and with what | `Docs/PROFILING.md` |
| the shipped privacy policy | `Docs/PRIVACY-POLICY.md` |
| the running TODO triage | `Docs/TODO-TRIAGE.md` |
| level-design guidelines borrowed from Geometry Dash | `Docs/Other/geometrydashleveldesignguidelines.md` |
| why the glyph atlas warm-up stays | `Docs/Other/GLYPH_WARM_JUSTIFICATION.md` |
