# Official mod support - feasibility analysis

> **Status:** feasibility; NOT built and no decision taken. No code exists.

Question asked: how far can Bullet Hero go towards *official* mod support, given IL2CPP is
non-negotiable and cross-platform parity is not required for this feature.

Answer in one line: **content and authoring-time logic are cheap and mostly already built;
runtime and engine logic are structurally out of reach, and buying them costs the properties the
project is built on.** The rest of this file is why, and what the middle tier should look like.

---

## 1. "Mods" is five different questions

They get conflated constantly, and each has a different answer here.

| Tier | What a modder wants | Answer |
|---|---|---|
| 0 | Levels, prefabs, shapes, themes, textures, fonts, audio | **Already shipped.** It is the product. |
| 1 | Skins, localization, keybinding presets, UI palette | Cheap. Data, no VM. |
| 2 | New generators / modifiers (authoring-time logic) | **The viable frontier.** Needs a script VM. |
| 3 | New object behaviours, new bots, new rules (per-frame logic) | Possible on paper, ruinous in practice. |
| 4 | New shaders, post effects, render paths, UI screens | Effectively impossible without shipping the Unity Editor to modders. |

Most "add modding" requests aimed at a game with a level editor are tier 0 plus a slice of tier 2.

---

## 2. What IL2CPP actually forbids

The hard wall, stated precisely so nothing is argued from folklore:

- **No JIT.** `Assembly.Load(byte[])` over a managed DLL cannot execute - there is no engine to
  compile its IL. This is the whole constraint; everything else is a consequence.
- **`System.Reflection.Emit` is absent**, and the project's .NET Standard 2.1 profile
  (`apiCompatibilityLevel: 6`) removes it anyway.
- **Reflection over types that ARE in the build works** - `Activator.CreateInstance`,
  `Assembly.GetTypes()`, attribute scans. The project already depends on this in
  `GeneratorRegistry` and `VersionedTypeRegistry`, and both survive stripping today.
- **AOT generic sharing** breaks on value-type generic instantiations the compiler never saw. Any
  dynamic-dispatch mod scheme has to stay off that path.
- **Stripping** (`managedStrippingLevel` unset = Low) plus reflection scans means every dynamically
  reached type needs a `link.xml` entry. **No `link.xml` exists in the project yet** - the two
  registries above survive because Low stripping keeps their assemblies whole. A reflection-bound
  script VM is what would create the first one, and its entries become part of the façade contract.

Consequence: **executable mods require a second execution engine inside the process.** There is no
version of this where a modder's C# DLL is loaded by the CLR.

Current build settings, for the record: `scriptingBackend: Standalone/Android = 1` (IL2CPP),
Unity `6000.6.0f1`, `apiCompatibilityLevel: 6`, `allowUnsafeCode: 0`,
`useDeterministicCompilation: 1`. iOS has no Mono backend at all.

---

## 3. The candidate execution engines

| Option | Mechanism | Under IL2CPP | Verdict |
|---|---|---|---|
| **HybridCLR** | patches Unity's own il2cpp sources to add an IL interpreter; loads real C# DLLs | designed for exactly this | **Rejected - see below** |
| **Managed script VM** (MoonSharp / Wren / Jint) | interpreter written in C#, ships as ordinary managed code | fine, no native deps | **Recommended for tier 2** |
| **Native script VM** (KeraLua, Lua-CSharp, PuerTS) | native runtime + binding layer | fine | faster, re-imports the per-platform native-plugin problem |
| **WebAssembly** (wasmtime, or a managed interpreter) | separate memory-isolated VM, language-agnostic | fine | best sandbox, best server story, heaviest to build |
| **AssetBundles** | modder builds bundles in the Unity Editor | fine | the only route for shaders/VFX; brittle |
| **BepInEx / MelonLoader + Il2CppInterop** | external process patching | works | not *official*; can be tolerated, never supported |

### Why HybridCLR is rejected, specifically for this project

It is the technically strongest answer to "run C# mods under IL2CPP", and it is still wrong here for
three project-specific reasons:

1. **It is coupled to the exact Unity version**, because it rewrites il2cpp's own source. The stated
   technical philosophy is *latest stable Unity, not LTS* - the Editor is on `6000.6.0f1`. Adopting
   HybridCLR means either waiting on its support for every Unity bump, or freezing the Editor. It is
   a direct contradiction of the project's engine policy, not a scheduling inconvenience.
2. **It grants full C# and full engine access.** That deletes "a bot cannot cheat, by construction
   rather than by promise", deletes the determinism guarantees `HashRandom`/`RandomKey` and the bot
   corpus rest on, and makes a mod able to touch anything a `File.Delete` can reach - on content
   arriving from Steam Workshop.
3. **It turns every internal name into public API.** Official support is a promise not to rename.
   Since 1.0.0 the project keeps that promise for exactly one surface - the on-disk format, where
   Rule 11 makes every change a generation bump with a migrator - and keeps the opposite freedom for
   everything else: C# types, members and assemblies are renamed and split whenever the code asks
   for it. A C# mod binds to that second surface, which has no migration mechanism and is not meant
   to have one. Tiers A and B below bind only to the first, which is why they are affordable.

---

## 4. Why this project is unusually well-positioned for tier 0-2

This is the substance of the analysis: the machinery for the achievable tiers is already here, built
for other reasons.

- **A level is already a portable folder of files.** The distribution unit a mod needs exists, is
  documented, and players already zip and send them.
- **`ILevelSource` already mounts extra read-only content roots**, and `BuildSpec.LevelSources`
  already lets a *build* declare them. Steam Workshop is already an `ILevelSource`
  (`SteamWorkshopLevelSource`). A `mods/` root beside `levels/`, `stats/` and `backups/` is the same
  shape as three things that already ship.
- **`GeneratorContext` is a declared sandbox with a change journal.** Its own header: *"the sandbox
  a Content/Modifier generator runs in: what it may read, what it may write, and the journal of
  everything it wrote"*, plus `GeneratorRequirements` declaring up front what a generator touches.
  A scripted generator inherits a safety and undo model rather than needing a new one.
- **The SDK is BCL-only - no `UnityEngine`.** Generators are pure data → data. A scripted generator
  therefore cannot reach the engine, cannot perturb determinism (its output is authored data, hashed
  the same way any hand-placed object is), is replayable, and can be re-run server-side when OWS
  starts validating uploads.
- **`GeneratorRegistry` already anticipates this.** Its header: *"Only this assembly is scanned. A
  generator living in a host assembly would not be found, and that is intentional for now […] there
  is no consumer asking for it yet."* A mod system is that consumer; the seam is pre-cut.
- **Generator UI is reflected off the parameters class** (`IGenerator.ParametersType`,
  `CreateDefaultParameters`, `GeneratorHints`, `GeneratorFormBuilder`). A scripted generator that
  declares its parameters as data gets an editor form, labels and cost estimation for free. That is
  normally the expensive half of a mod API and it is done.
- **The build-symbol + `defineConstraints` assembly pattern already exists** - the `Specifics`
  layer (`Assets/Code/Specifics/`): `Specifics.Steam` compiles only under `BH_BUILD_STEAM` and
  answers down into `Services` through a static delegate the lower layer owns, never named by it.
  A script VM is one more `Specifics.*` assembly, compiled into the builds that may carry it and out
  of the rest. The stores differ:
  - **Google Play permits it.** Its Device and Network Abuse policy forbids downloading executable
    code (dex, JAR, `.so`) but explicitly exempts code running in a virtual machine or interpreter
    that gives only indirect access to Android APIs. A sandboxed Lua or WASM VM with no bindings to
    the platform is that case.
  - **The App Store is the conservative one.** Guideline 2.5.2 forbids downloaded code that
    introduces or changes features; whether a level's generator script counts is a review judgement,
    not a rule anyone can read off. LICENSING-STRATEGY §9 keeps the App Store as a target, so the iOS
    build compiles the VM out until a review says otherwise. Parity is not required for this feature.
- **Since 1.0.0 the format migrates.** Rule 11 means a content pack authored today still opens on
  every later build - the SDK's migrators carry it forward. The distribution unit a mod needs is
  therefore already durable, which a pre-release format was not.
- **The licensing frame already treats policy as data** (`PublishProfile`,
  `PublishReadinessAnalyzer`), and UGC-LICENSING-POLICY already names *"custom code"* as part of a
  level's own content. The legal shape anticipates scripts.
- **`BytesResource` and `TextResource` already exist in `LevelResources`.** Storing a script inside
  a level needs no format change at all.

---

## 5. What cannot be modded, and why it is structural

Not laziness - each of these is load-bearing.

- **Rendering.** Level content draws through exactly two materials with per-shape baked geometry
  through Entities Graphics, split into opaque/transparent archetypes. IL2CPP cannot compile a
  shader at runtime. A new visual primitive is engine code plus a build, full stop. AssetBundles are
  the only crack, and they require the modder to run the identical Unity + URP version.
- **Per-frame simulation.** `LevelPlayer.Simulate` is Burst jobs over fixed archetypes, and
  CLAUDE.md already refuses to add per-feature lines to it. A script hook there would be
  non-Burstable (measured factor: 40x on the bot rasterizer), would break the determinism the corpus
  and every recorded run depend on, and would make statistics incomparable between clients.
  `Docs/Plans/MULTIPLAYER_PLAN.md` raises the stakes further: clients playing one level together
  must simulate it identically, and a per-frame script is exactly what diverges them.
  **Per-frame logic that stays data is a different question** - see
  `TRIGGER_SYSTEM_ANALYSIS.md`: triggers as format members, resolved by the engine, deterministic,
  no VM. That route answers part of what tier 3 is asked for, at the price of a generation bump
  instead of an execution engine.
- **Bots.** `IBotDriver` is a two-method interface and looks like the perfect extension point, but a
  scripted driver is managed interop on the per-frame gameplay path, and a non-deterministic bot
  makes `BotCorpusTests` meaningless. Low value, high cost - defer.
- **UI screens.** `VisualTreeAsset`/`StyleSheet` are compiled assets; runtime UXML/USS parsing is
  not public API. Theming is reachable only as a **token map** over the `:root --color-*`/`--size-*`
  /`--radius-*` block, never as arbitrary markup - which is a real feature, just a much smaller one
  than "custom UI".

---

## 6. Recommended shape

### Tier A - "content packs" (no VM, mostly assembly of existing parts)

> **Built as resource collections** (2026-09-29, `Docs/Plans/WORKSHOP_COLLECTIONS_PLAN_COMPLETED.md`):
> a manifest (`ResourceCollection`), a root beside the device library (`resources/collections/`), a
> generic library over all four data kinds, a Library tab, and Workshop publishing with content tags.
> What tier A lists below and collections do NOT cover: levels inside a pack, enable/disable, and a
> palette - a collection is imported into a level by copying, never mounted.

A mod is a folder with a manifest, holding levels, prefabs, shapes, themes, fonts and a palette.
Work required:

1. A `ModManifest` model in the SDK (id, name, version, author, license, declared contents).
2. A `mods/` root beside `levels/`, mounted through the existing `ILevelSource` machinery.
3. Device-wide libraries for the content kinds that lack one. `PrefabLibraryService` already exists
   and is the template; shapes and themes need the same.
4. A Mods screen: list, enable/disable, source and license readout, conflict report.
5. Steam Workshop already carries it - the tag is the only new thing.

No new runtime technology, no IL2CPP risk, nothing to sandbox. **This is most of what people
actually ask for**, and it is the tier to ship first regardless of what happens to tier B.

### Tier B - scripted generators

One interface (`IGenerator`) backed by a script instead of a class. Design constraints:

- **The script never sees `GeneratorContext` directly.** It sees a narrow declared façade, versioned
  independently of the model. This is what makes the API promise keepable while Rule 11 still holds
  internally, and it is what makes the VM swappable later.
- **Parameters are declared as data**, so the existing reflected form builder keeps working.
- **A fuel/instruction budget and a wall-clock cap are mandatory, not a later hardening pass** - an
  unbounded loop in a downloaded level's generator hangs the editor.
- **No filesystem, no network, no clock, no ambient randomness.** `GeneratorRandom` already exists
  and is the only entropy a generator may have.
- **Disclosure**: a level or pack carrying a script says so before it runs, and running it is an
  explicit action (a generator is already invoked deliberately - this comes free).

Language pick: **MoonSharp (Lua, pure managed)** first. No native plugin, AOT-clean, and authoring
time has no performance pressure, so the interpreter's speed does not matter. Its cost is
reflection-based interop needing explicit type registration plus `link.xml` entries - a known,
bounded cost this project already pays elsewhere. **WebAssembly is the better long-term answer** -
memory isolation by construction, fuel limits as a first-class feature, modders writing C# or Rust,
and the same module re-runnable on the server for OWS validation - and it is the right time to
switch when OWS needs server-side validation, which is precisely why the façade must not leak the VM.

### Tier C - AssetBundles for shaders/VFX

Requires the exact Unity and URP version. Defer indefinitely; revisit only if a concrete demand
appears that tier A cannot serve.

---

## 7. The costs, stated honestly

- **API stability is the largest hidden cost, bigger than the VM.** Official support is a promise
  not to rename. The narrow façade is what makes that promise affordable; without it the answer to
  "can we do official mods" is no, whatever the runtime says.
- **Security.** Sandboxing is required even for authoring-time scripts, because they run on content
  downloaded from Workshop.
- **Moderation and licensing.** `PublishReadinessAnalyzer` needs a verdict for scripts; a mod needs
  its own license field, and the allow-list reasoning in LICENSING-STRATEGY §1 (nothing GPL-shaped
  that reaches an iOS build) applies to a script VM dependency too.
- **Testing.** Every mod surface is a new corpus. `GeneratorSweepTests` is already the pattern.
- **Store builds.** The VM assembly must compile out of the iOS build (§4). The mechanism exists;
  forgetting it is an App Store rejection, not a bug. Play may carry it only while the VM stays
  unbound from Android APIs - a binding added later is what would turn it into a policy violation.

---

## 8. Verdict

Official mod support is **feasible and comparatively cheap for tiers 0-2, and closed for tiers 3-4**
under IL2CPP without surrendering determinism, Burst, the two-material render path and the
cheat-proof bot promise. HybridCLR is the only route to tier 3-4 and it is rejected on engine
policy, security and API-stability grounds, all three independently sufficient.

Recommended order: **tier A now** (assembly work, no new technology), **tier B when there is a
second person asking for it** (a façade plus a managed Lua VM), **tier C never, until proven
otherwise.**
