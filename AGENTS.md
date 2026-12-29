# AGENTS.md

Universal guidance for coding agents working in this repository.

**This file is a navigator, not an encyclopedia.** It carries what must never be got wrong, the rules
that no file-touch can predict, and a map. Everything else lives one hop away and is read when it is
needed - see the map at the bottom.

Before editing a file, read the applicable rules below, the nearest maintained folder
`AGENTS.md`, and its parent pointers up to this root. A Codex session launched at the root does
not automatically load every nested instruction file. The operating workflow and skill map are
`Docs/AGENT-WORKFLOW.md`; this hierarchy remains the authoritative project context.
Maintain folder context through `.agents/skills/folder-instructions/SKILL.md`.

## Project overview

Bullet Hero is a rhythm / bullet-hell hybrid, built less as "just a game" than as a **universal
engine for the genre** - more functionality than the established games of the genre put together,
though still short of *Geometry Dash 2.2*. Keep that framing: prefer generic, data-driven
solutions over hardcoded one-level tricks.

- **Status**: **released** - `gv 1.0.0` / `sv 1.0.0` on 2026-09-27. Players have the game and their
  files on disk, which is what Rule 11 protects.
- **Platforms**: PC (Windows, Linux, Mac) and mobile (Android, iOS), **all first-class** - this is
  the project's main differentiator. Consoles and VR are possible future targets.
- **Distribution**: every storefront reachable - Steam, Google Play, App Store, RuStore, VK Play, and
  eventually the Chinese stores.
- **Open SDK**: the level/save data model is deliberately open-sourced at
  [bullet-hero-sdk](https://github.com/bullet-hero/sdk) (vendored as
  `Assets/Plugins/BH.SDK`) - for player-data longevity, integrations with other rhythm games,
  faster security/bug turnaround, and third-party modding tools.
- **Public docs**: `DocsPublic/` (submodule,
  [bullet-hero-docs](https://github.com/bullet-hero/docs), MIT) is the **single public source
  of truth for the whole Bullet Hero complex** - game, editor, SDK, server - published on
  https://bullethero.vertoker.net/. Plain Obsidian-flavoured markdown in `en/` and `ru/`, governed by its own
  `DocsPublic/AGENTS.md`. What a player, a level author or an SDK user needs to KNOW goes there;
  `Docs/` and the SDK's own docs keep only what a contributor needs to CHANGE the code (why, history,
  internals, procedures) and link out instead of restating it. A change to anything user-visible -
  a number, a field, a shortcut, a policy - is not finished until the matching DocsPublic page says
  it, in every language.
- **In-game level editor**: built on UI Toolkit like a flexible web page, purpose-built to fix what
  the author considers the biggest weakness of the genre's existing editors - functional but rigid.
- **Level portability**: a level is just a folder of files the game interprets. Zip it, send it,
  unzip, play.
- **Future**: a companion website in the style of *osu!* / *Geometry Dash*, and a community - the
  game needs one to survive.

## Technical overview

Main philosophy: **no legacy** - only Unity-native APIs that are new *and* proven stable (vetted for
roughly a year or more). Prefer the newest applicable API over an older one even if the older one is
more familiar.

| Area | Choice | Where the reasoning lives |
|---|---|---|
| Engine | Unity 6, latest stable (not LTS) | - |
| Architecture | Unity ECS + Jobs + Burst | `Docs/Architecture/FRAME_SIMULATION.md` |
| Rendering | Unity Entities Graphics; level content draws through exactly **two** materials, opaque and transparent, with per-shape baked geometry | `Docs/Architecture/SHAPE_GEOMETRY.md`, `Docs/Architecture/SHAPE_RENDERING.md` |
| Pipeline | URP - a custom SRP was considered and is not justified; URP's post-processing templates would have to be reimplemented | - |
| Effects | Unity VFX Graph, treated as optional | `Docs/Architecture/EFFECTS_PLAYBACK.md` |
| Text | UniText (`media.lightside.unitext`). **TextMeshPro is gone** - no component, no asset, `Assets/TextMesh Pro` deleted; `com.unity.ugui` survives only as a transitive dependency, so the `TMPro` namespace still compiles and that is not a usage | `Docs/Architecture/TEXT_RENDERING.md` |
| Anti-aliasing | **MSAA**, with FXAA offered; **TAA/STP deliberately not offered at all** (ghosting behind fast bullets is a readability problem, and the jitter fights the Glitch effects). HDR ships **off** everywhere | `Docs/Architecture/ENGINE_SETTINGS.md` |
| Colour space | **Gamma, deliberately** - the whole colour path is pass-through (zero sRGB/linear conversions project-wide), nothing here is lit, and an authored colour is the colour on screen. Reversing it repaints every existing level | `Docs/Issues/COLOR_SPACE_HISTORY.md` |
| Collision | custom (`vertoker.CollisionDetection2D`) | package repo |
| UI | UI Toolkit, rendered **into its own render texture** and composited by a renderer feature - an overlay panel does not survive URP post-processing either way | `Docs/Architecture/COMPOSITION.md`, `Docs/Issues/UI_OVERLAY_HISTORY.md` |
| Camera effects | standard URP post-processing templates | - |

## Rules

**The eleven rules keep their original numbers** - they are cited by number across the design
records in `Docs/`, so the numbering is a fixed vocabulary. Seven are stated here in full; four moved
into `Docs/AgentRules/` and must be read before editing the files they govern, leaving a one-line stub here.

### 1. Code and text first

`.cs` code and text content (mostly `.md`) stay the primary medium - write changes there whenever the
change can live there. Unity serialized assets are governed by `Docs/AgentRules/unity-assets.md`, which
must be read before editing one; `.uxml`/`.uss` by `Docs/AgentRules/ui-toolkit.md`.

### 2. No commit, always master

**Never commit. Only the author commits.**

**Always work on `master`, everywhere and at every stage**, including planning, execution, fixes,
tests and review, in this repository and its submodules. Never create another branch, switch away
from `master`, or create an additional worktree. This overrides skill workflows that require
isolation or forbid work on `master`, including Superpowers. If a checkout is not on `master`,
report it before editing; do not move existing changes or switch branches automatically.

If the author ever asks for a commit explicitly, its message carries **no trailers at all** - no
`Co-Authored-By:`, no `Claude-Session:`, no "Generated with Claude Code". The author is the sole
author of every commit in this repo, and the history was rewritten once already to make that true.

### 3. Only English in the repo, only Russian in conversation

Write comments and in-repo text only in English. When talking to the author - chat replies,
explanations, questions - **always respond in Russian**. This is mandatory, not a preference.

**No em dash and no en dash, anywhere** - not in markdown, not in comments, not in UI strings, not in
chat replies. Write a spaced hyphen ` - ` instead, and a plain `-` in a range (`1-5`). The only
dashes that stay are the ones the game DISPLAYS as a value (`MixedValueUI.Dash`, the two
`DashIsAMarker` entries of `LocalizationStyleTests`) and a rule quoting the forbidden character.

**Comments are short, current, never a second copy of the docs, and never split a declaration
from its XML doc** - read the limits and the placement rules before editing any `.cs`:
`Docs/AgentRules/code-comments.md`.

### 4. BH.SDK is a full part of the project

A separate library designed for open source, but treat it as a full part of this project that happens
to live elsewhere (`Assets/Plugins/BH.SDK`, its own submodule). Working inside it is governed
by `Docs/AgentRules/sdk-format.md`.

### 5. Only the author creates assembly files

Only the author creates or adds `.asmdef` files, including new `*.Tests` assemblies. If a task
genuinely needs a new assembly, don't create the `.asmdef` yourself - ask, and proceed with the rest
of the work regardless. The `add-test-assembly` skill carries the full checklist and why that ask
blocks the file rather than merely delaying it.

### 6. UI Toolkit: `.uxml` and `.uss` are both editable, but placement is fixed

Both are plain text and freely editable; what is fixed is **where** a declaration lands. The full
rule must be read before editing the files it governs - `Docs/AgentRules/ui-toolkit.md`.

### 7. Unity MCP: read and test freely, mutate only with permission

Read-only inspection and running tests need no permission; anything that changes content or editor
state needs the author's. Always read `Docs/AgentRules/mcp-usage.md` as part of project context.

### 8. Every test carries its three attributes

`[Author]` plus the two `[Category]`s, and no `Tests/` folder exists without its own `Metadata.cs`.
A generation-time requirement, not a cleanup pass. Read before editing any test file -
`Docs/AgentRules/tests.md`.

### 9. Response style: compressed shorthand

Replies and reasoning to the author use dense telegraphic style, not full prose:

- Drop pronouns, articles, connective filler; use maximally dense phrasing - explain further only if
  asked.
- No politeness, apologies, or filler ("вот ответ", "я думаю", "попробую", "конечно", "подожди").
- Use abbreviations ("т.е.", "т.к.", "и т.д.", "и т.п.") instead of spelling things out.

### 10. Naming the format: read `Docs/NAMING.md` before adding or renaming a JSON key

A key's length is a function of how many of them a level can contain; keys are 52% of a level file's
bytes. Read before editing the SDK - `Docs/AgentRules/sdk-format.md`.

### 11. Since 1.0.0 every model change is a bump with a migrator - a newer file is refused

**The format was free until 1.0.0; it is not any more.** Players have files on disk that every later
build must open. So every change to the on-disk format - a shape change, an added member, a new enum
variant - takes the next generation from the ONE global counter (`ModelGenerations.Current + 1`),
freezes the old shape as a snapshot, and adds a migrator. Nothing is changed in place. A file carrying
a generation newer than the build knows is refused (`NewerGenerationException`), never degraded.

**A wholly new model that intersects no existing one is NOT a bump** - avatar skins in a file of their
own, say. It is a new domain with no shape on anyone's disk to migrate from, so it takes no
generation, no snapshot and no migrator; do not flag it. What bumps is the existing model that starts
referring to it (a member, a key, an enum variant).

The procedure is `Docs/VERSION-BUMP.md` ("After release: the full procedure"); the rule in full is
`Docs/AgentRules/sdk-format.md`.

### Rules to read before editing the files they govern

| File | Read before editing | Carries |
|---|---|---|
| `Docs/AgentRules/unity-assets.md` | `.asset` `.prefab` `.unity` `.meta` `.mat` | what may change without asking, and what may not |
| `Docs/AgentRules/ui-toolkit.md` | `.uxml` `.uss` | where a declaration lands; the radius scale; four traps |
| `Docs/AgentRules/code-comments.md` | `**/*.cs` | the comment limits, no history in code, where an explanation goes instead |
| `Docs/AgentRules/tests.md` | `**/Tests/**/*.cs` | the three mandatory attributes, `Metadata.cs`, the difficulty scale, where a test goes |
| `Docs/AgentRules/sdk-format.md` | `Assets/Plugins/BH.SDK/**` | JSON key naming, bump-and-migrate since 1.0.0, the generated model contract |
| `Docs/AgentRules/mcp-usage.md` | *always* | read/test freely, mutate only with permission |
| `Docs/AgentRules/dependencies.md` | `Packages/manifest.json` `packages.config` `.gitmodules` `.asmdef` | the four arrangements, which one a new dependency takes, and the traps |

## Architecture

### `Assets/Code` - the layer map

Each top-level folder is its own asmdef, layered bottom-up (rootNamespace `BH` everywhere). **Each
has its own `AGENTS.md`, which must be read before editing it.**

- **Shared** - engine-light cross-cutting utilities: `Async`, `Collections`, `Extensions`, `Logging`
  (`BHLogger`), `Primitives` (bitsets, 64-bit vector types, `SerializableGuid`), `Spatial`, `States`,
  `Utils`, plus an `AsmRefs/` folder that compiles one file into Unity's own
  `Unity.Collections` assembly. No dependents below it.
- **Core** (→ Shared) - engine-agnostic domain models and services: `Models`, `Services`
  (`ResourceManager`, Addressable/File/Web loaders, registries for colliders/textures/shape
  meshes/fonts), `Extensions`, `Utils`. Also owns the one Editor-only assembly inside a runtime
  layer, `Core/Editor` - the shape-mesh baker.
- **GamePlayer** (→ Core, Shared) - the runtime level-playback/simulation engine. Jobs + Burst +
  DOTS: `Jobs/`, `Providers/` (`RenderInstancesSystem : ISystem`), `Models/`, `PostProcessing`.
- **GameEditor** (→ Core, Shared - **NOT** GamePlayer) - engine/UI-agnostic level-*editing* domain
  logic: the operation/command pattern and undo/redo, `Composites`/`Values`.
- **Services.\*** (→ Core, GamePlayer, GameEditor, Shared as needed) - the composition/UI layer, one
  assembly per screen. `Services.Shared` holds what all of them share.
- **Specifics.\*** (`Assets/Code/Specifics/`, → `Services`, never the reverse) - everything a build
  has because of WHERE it ships or WHAT it runs on, one assembly per integration. Answers downwards
  only through a static delegate the lower layer owns.

`Assets/Code/Architecture/` is **not source code** - ScriptableObject assets consumed by the
`com.vertoker.assemblybuilder` package to manage asmdef references visually. Don't confuse it with
dependency injection.

### The in-game level editor is not Unity Editor tooling

`Assets/Code/GameEditor/` is the editing domain logic; `Assets/Code/Services/GameEditor/` is the
VContainer scope and UI Toolkit screens wrapping it. Its **viewport gizmos** are ordinary inframe
render objects, unrelated to `MonoBehaviour.OnDrawGizmos`. `Assets/Code/Services/Editor/` is the
genuine Unity Editor tooling.

## Invariants

Four things are expensive to get wrong and belong to no single folder. The core of each is here; the
full statement - every type, trap and consequence - is the linked doc. **Read it before changing
code in that area.**

### Frames, spans and the timeline - `Docs/Architecture/FRAMES_AND_SPANS.md`

- **The timeline counts from one.** Frames are `1 … FrameDuration`; frame `f` covers
  `[(f-1)/fps, f/fps)`. The playhead, the model and the file hold the same number - no display offset
  anywhere.
- **A frame is a cell, time is a boundary.** `FrameDuration + 1` is the end boundary, not a frame.
  Never derive it by hand: `FrameRules.LastFrameOf` / `CountOf` / `EndBoundaryOf`.
- **A FRAME (position, starts at one) is not a COUNT (length) and not a DELTA.** `FrameUtils` has
  `ToFrame`/`ToTime` for a position and `ToFrameCount`/`ToSecondsCount` for a length.
- **`FrameRules.NoFrame` is zero and means "no frame"** - never an index sentinel; `-1` stays `-1`.
- **`FrameSpan` is the only lifetime type**: half-open `[Start, Start + Duration)`, no illegal value
  representable. A keyframe's `Frame` is local to its object's span (`FrameSpan.ToLocalFrame` /
  `ToGlobalFrame`); only `Core`'s `IdsGroup` converts to inclusive (`LastFrame`).
- **A child's span lies inside its parent object's, resolved on read, never stored**:
  `RectObject.Span` stays authored, `FrameSpanFitMath.TryResolve` says what plays. A violated child is
  not drawn and validation does not report it. Inside a prefab template the parent of everything is
  `Prefab.Root`.
- **An anchor decides what plays and never retimes the animation**; an editor shows an anchored edge
  as the parent's (`FrameSpanFitMath.ResolveAnchors`).

### Randomness is addressed, not drawn - `Docs/Architecture/RANDOMNESS.md`

A random value resolves to `Hash(seed, keyframe frame, effective layer, span start frame, track,
channel)` - no generator state, so the same level plays the same on any device, in any job order. The
key holds only numbers the author edits, never an `ObjectId`. **The existing channels (`ChannelX..W`,
`ChannelRadius`, `ChannelAngle`, `CornerStride`) never change**, or every authored level rerolls. The
seed is `LevelPlayerInfo.Seed`, then `Level.Settings.Seed`, then a fresh one;
`LevelRules.NullSeed` (0) is "not set".

### Empty keyframe collections are valid - `Docs/Architecture/KEYFRAME_FALLBACKS.md`

A per-object keyframe slice (`Positions`, `Sizes`, …) may hold zero keyframes - the field then uses its
`BH.SDK.defaults` fallback. `FrameMath.GetGlobal*` applies it; **any code reading a slice directly
(`TryGetSlice` + `slice[0]`) must apply it too**. `defaults.size` is ZERO (a group node has no extent;
a drawing type gets a `SizeSeed` keyframe at creation) and is a different question from
`TransformDefaults.Size`, which is `(1, 1)`.

### `Layer` is parent-relative everywhere, never absolute

An object's effective draw order is its own `Layer` plus every ancestor's, both at runtime
(`RectTransform2D.Apply` does `layer += parent.layer`) and at edit time (`Core`'s
`LayerMath.GetGlobalLayer` walks the `IObjectScope` parent chain - **use it, don't read `obj.Layer`
and call it the answer**).

Authored layers are clamped to `ValueRules.[Min|Max]Layer`; the bands above that
(`MinLayerSelection`, `MinLayerGizmos`) are reserved for the editor's own overlays so they always draw
on top of level content.

## Conventions

Preserve a touched file's BOM and newline convention; verify exact match counts before scripted
edits. Before each authorized PlayMode run that can write persistent data, make a fresh backup of
that run's inputs and outputs as described in `Docs/TESTING.md` and `Docs/Architecture/FILE_IO.md`.

- Log via `BH.Shared.Logging.BHLogger`, not `Debug.Log` directly (it handles Editor vs.
  Android/runtime formatting).
- Events go through UniRx (`private readonly Subject<T> _x = new(); public IObservable<T> X => _x;`),
  not plain C# `event Action<T>` - the pattern used everywhere across `Services.*`/`GameEditor`.
  Dispose the `Subject`s alongside the rest of the type's own disposables.
- New gameplay/editor features that need DI register in the relevant `*Scope.cs`, not resolved
  manually. New asmdef reference changes go through the AssemblyBuilder assets in
  `Assets/Code/Architecture/`, not by hand-editing GUID lists.
- Prefer generic/data-driven implementations over per-level or per-pattern special cases, in line
  with the "engine, not just a game" goal.
- **One number, one owner - docs name it, they do not copy it.** In `Docs/`, every `AGENTS.md`,
  rules and skills, a value that a code constant owns is written as the constant's NAME
  (`AvatarRules.DashDistance`), not its value; keep a value only where the argument needs it, and
  name the constant beside it. Counts that move with ordinary work (tests, fixtures, files, keys,
  call sites, token sizes) are not written at all - the command that answers them is. A version is
  written as an event ("since gv 1.0.0"), never as the current state. Dated measurements in
  `Docs/Issues/` and closed plans are records and keep their numbers. The public side of the same
  rule is `DocsPublic/values.yaml`, rendered into the pages by the site (`DocsPublic/AGENTS.md`, rule 5).
- **Anything that WRITES takes the single busy slot** (`Services.Shared`'s
  `BusyGateService.TryEnter`, `using` the handle), whether it goes through `EditorService` or does its
  own file IO in a view. A greyed button (`BusyButtonView`) and `AsyncRunner` are **not** guards -
  why: `Assets/Code/Services/Shared/Progress/AGENTS.md`.

## How work gets done

**A feature is planned by a capable model and executed by a cheaper one.** The plan lands in
`Docs/Plans/` and is the handoff between the two - written for an executor who was not in the
conversation that produced it. That is the default route for anything spanning several files,
changing an interface, or adding a system.

**An ordinary bug needs no plan.** A mid-tier model reads the code, finds the cause, fixes it;
writing a plan for a one-file fix costs more than the fix.

**A plan that turns out to be wrong stops.** Say so instead of improvising around it - the executor
guessing at intent is the exact failure this split exists to prevent. A plan's status lives in its
filename, and the conventions, including the border with `Docs/Issues/`, are
`Docs/Plans/README.md`. Executing one is the `execute-plan` skill.

## Running tests

**Four modes** - Pinpoint (only what this session wrote), Pinpoint assemblies (their assemblies,
minus `5_extreme`), Broad (every project assembly, minus `5_extreme`) and Everything (the author's to
ask for). The mode is decided by **what the session is DOING**, never by how risky a change feels.

Which one, how it is spelled as a `run_tests` call, what stays out of every routine run, and how to
test with no Editor connected: `Docs/TESTING.md`.

## Verification

Automated tests are the agent's to run via `unity-mcp` - run them after a change that touches tested code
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
| How does a feature get built here, and where does its plan live? | `Docs/Plans/README.md` |
| What does a player, author or SDK user read? Where does a user-facing fact belong? | `DocsPublic/AGENTS.md` - the public docs submodule |
| Which tests do I run for what I just did? | `Docs/TESTING.md` |
| Unity, MCP or a scripted edit is behaving strangely | `Docs/TROUBLESHOOTING.md` |
| How does a file get in or out on Android? Why is there no storage permission? | `Docs/Architecture/ANDROID_STORAGE.md` |
| Why does every screen have a margin? What are `safe-area-bleed` and the radius rungs? | `Docs/Architecture/UI_LAYOUT.md` |
| Why does Android ship Vulkan plus a GLES3 fallback? Where did the black screen come from? | `Docs/Issues/ANDROID_GRAPHICS_API_HISTORY.md` |
| Why does the game take seconds to open on a phone? What loads before the first frame? | `Docs/Issues/BOOT_TIME_HISTORY.md` |
| Can the player turn the phone over? Who decides the axis? | `Docs/Architecture/SCREEN_ORIENTATION.md` |
| How is a keyboard shortcut resolved and rebound? | `Docs/Architecture/KEYBINDINGS.md` |
| How is the avatar steered? What are the four devices and three modes? | `Docs/Architecture/CONTROLS.md` |
| What sound does a control make, and who decides? | `Docs/Architecture/INTERFACE_SOUND.md` |
| **What is every avatar parameter, and what does the dash do?** | the `avatar.*` keys of `DocsPublic/values.yaml` - **the source of truth**, everything else is built to match it; `DocsPublic/en/docs/1_game/6_avatar.md` (+ `7_damage.md`) renders them and says what they mean |
| How does the avatar move? Why can't those constants be retuned? | `Docs/Architecture/AVATAR_MOVEMENT.md` |
| How does a skin work, and where does a player's skin file go? | `Docs/Architecture/AVATAR_RENDERING.md`, "Skins" |
| What is the ring around the player? Where is the hitbox really? | `Docs/Issues/AVATAR_HUD_HISTORY.md` |
| What does a build differ by? What are the three scripting symbols? | `Docs/Architecture/BUILD_SPECIFICATIONS.md` |
| What can the client be told before it opens anything? | `DocsPublic/en/docs/1_game/12_launch-arguments.md` (every argument); `Docs/LAUNCH-ARGUMENTS.md` (why, and the code) |
| Which of the three version numbers do I raise, and how? | the `version-bump` skill → `Docs/VERSION-BUMP.md` |
| How is the game assembled? Why is there one `PanelRenderer`? | `Docs/Architecture/COMPOSITION.md` |
| How does undo/redo branch? What is the History tab? | `Docs/Architecture/OPERATION_GRAPH.md` |
| How does an AI co-author drive the editor? | `Docs/Architecture/LEVEL_MCP.md` |
| Which submodule, vendored plugin, UPM or NuGet package, and which trap? | `Docs/AgentRules/dependencies.md` - read before editing the manifest |
| How is a level image decoded? Who decides the format? | `Docs/Architecture/TEXTURE_LOADING.md` |
| What is a bot allowed to do, and how is it measured? | `Docs/Bots/README.md` |
| How does a level become a portable archive? Which container, and what is encrypted? | `Docs/Issues/ARCHIVE_HISTORY.md` |
| What is a frame, a count, a span? How does a child's lifetime fit its parent's? | `Docs/Architecture/FRAMES_AND_SPANS.md`; why the origin moved to one: `Docs/Issues/FRAME_ORIGIN_HISTORY.md` |
| How is a random value resolved, and what may never change in it? | `Docs/Architecture/RANDOMNESS.md` |
| What does an object with no keyframes for a field use? Why is the default size zero? | `Docs/Architecture/KEYFRAME_FALLBACKS.md` |
| What was changed in the level format before 1.0.0, and what did release close? (a closed record) | `Docs/Issues/LEVEL_MODEL_ANALYSIS.md` |
| Could this ship in a browser, and what would it cost? | `Docs/Issues/WEBGL_ANALYSIS.md` |
| Where does the beat grid come from, and what reads it? | `Docs/Editor/TIMELINES.md`, "The Beat window" |
| Where does a lost run come back to? | `Docs/Architecture/CHECKPOINTS.md` |
| What does the menu draw behind its buttons? | `Docs/Issues/MENU_BACKGROUND_HISTORY.md` (section 10 is what shipped) |
| How does a profile follow a Steam account? What syncs, and who wins a conflict? | `Docs/Architecture/CLOUD_SAVES.md` |
| What has a player done, and where is it kept? | `Assets/Code/Services/Shared/Statistics/AGENTS.md` |
| How heavy is a level to run on this device? What does the stress test measure? | `Docs/Architecture/PERFORMANCE_RATING.md` (SDK half: `Assets/Plugins/BH.SDK/Docs/PERFORMANCE_RATING.md`) |
| What unlocks an achievement, what counts as fair, and who wins against Steam? | `Docs/Architecture/ACHIEVEMENTS.md` |
| How are the achievements created in Steamworks and Play Console, and how do Play's ids get back in? | `Docs/ACHIEVEMENTS-STORE-SETUP.md` |
| How does a prefab placement diverge from its template? | `Assets/Plugins/BH.SDK/Docs/PREFAB_PLACEMENT.md` |
| What happens in one simulated frame, and why can't a buffer be resized freely? | `Docs/Architecture/FRAME_SIMULATION.md` |
| What is in `LevelState`, which group owns what, and why is it not unmanaged? | `Docs/Architecture/RUNTIME_MODEL.md` |
| How does a timeline tool, fold, ruler format or drawer work? | `Docs/Editor/TIMELINES.md` |
| How do UI strings work end to end - the copies, the tools, the test locks? | `Docs/Architecture/LOCALIZATION.md` (the traps: `Assets/Addressables/AGENTS.md`) |
| Which model code is generated, and how do `Update` and `Pull` differ? | `Assets/Plugins/BH.SDK/Docs/MODEL_CONTRACT.md` |

### Layers

| Working in | Read |
|---|---|
| bitsets, native-collection helpers, the FSM, pooling, `BHLogger` | `Assets/Code/Shared/AGENTS.md` - **per-subfolder**, that file is the index |
| shapes (there), `LevelState` and determinism (`Models/`), registries and loading (`Services/`) | `Assets/Code/Core/AGENTS.md` - **per-subfolder**, that file is the index |
| the per-frame job pipeline, Burst, the opaque/transparent split | `Assets/Code/GamePlayer/AGENTS.md` - **per-subfolder**, that file is the index |
| operations, undo/redo, Prefab Mode / `TargetScope` | `Assets/Code/GameEditor/AGENTS.md` - **per-subfolder**, that file is the index |
| the editor's screens, timelines, inspector, gizmos, generators | `Assets/Code/Services/GameEditor/AGENTS.md` - **per-subfolder**, that file is the index |
| app-wide services, the panel, hints, settings | `Assets/Code/Services/Root/AGENTS.md` - **per-subfolder**, that file is the index |
| controls, statistics, search, levels, the busy gate | `Assets/Code/Services/Shared/AGENTS.md` - **per-subfolder**, that file is the index |
| checkpoints, the HUD, the bot corpus | `Assets/Code/Services/Game/AGENTS.md` |
| the menu and its background arena | `Assets/Code/Services/Menu/AGENTS.md` |
| the sandbox screen and the tutorial | `Assets/Code/Services/Sandbox/AGENTS.md` |
| the Avatar Hub: choosing and editing the skin | `Assets/Code/Services/AvatarHub/AGENTS.md` |
| Steam, Android SAF, per-channel integrations | `Assets/Code/Specifics/AGENTS.md` |
| the level format, models, serialization, validation, generators | `Assets/Plugins/BH.SDK/AGENTS.md` - **per-subfolder**, that file is the index |
| **any UI string, key, the string table or `DocsPublic/game/*.yaml`** | `Assets/Addressables/AGENTS.md` - **read it first, every time** |

### Design records and everything else

`Docs/Issues/` is the record of what was **tried**, in two shapes: **`*_HISTORY.md`** (tried,
measured and mostly refuted for one subsystem - read the relevant one before diagnosing a problem in
that area; a "ruled out" line is scoped to the failure it was tested on) and **`*_ANALYSIS.md`**
(feasibility, no code written), plus a few one-off references. Its own
conventions - the status line every file opens with, and the scope line every refutation carries -
are `Docs/Issues/README.md`.

**Work that faces forwards is not here.** Plans and specs live in `Docs/Plans/`, whatever they are
called, and close by taking a status suffix in their filename.

Documents that answer nothing in the map above but exist:

| Subject | File |
|---|---|
| what may be sold, forked or re-used, and the enforcement plan | `Docs/LICENSING-STRATEGY.md`, `Docs/LICENSING-CLIENT.md`, `Docs/Plans/LICENSING_ENFORCEMENT_PLAN.md` |
| how to profile this game, and with what | `Docs/PROFILING.md` |
| the shipped privacy policy (the game's; the site and the server each have their own) | `DocsPublic/en/notes/game-privacy-policy.md` |
| what changed in each release | `CHANGELOG.md` for the client, `Assets/Plugins/BH.SDK/CHANGELOG.md` for the SDK - each covers its own project, both are data only, the format is the `changelog` skill |
| the running TODO triage | `Docs/TODO-TRIAGE.md` |
| prior project lessons, their scope, and current authoritative homes | `Docs/AgentMigration/MEMORY_INDEX.md` |
| level-design guidelines borrowed from Geometry Dash | `Docs/Other/geometrydashleveldesignguidelines.md` |
| why the glyph atlas warm-up stays | `Docs/Other/GLYPH_WARM_JUSTIFICATION.md` |
