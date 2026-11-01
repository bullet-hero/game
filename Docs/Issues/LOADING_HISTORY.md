# LOADING_HISTORY

> **Status:** built and shipped, 2026-08-24, with two deviations and one thing deliberately left -
> all three named in section 0.

Design record for the level loading screen and the save-busy indicator, written 2026-08-24 so the
work can be picked up in a fresh session without redoing the exploration or re-asking the author.

## 0. Status - implemented 2026-08-24, with two deviations and one thing left

Everything below shipped. Two things differ from what was designed, and both are deliberate:

1. **The busy spinner is created in code, not authored into each button's `.uxml`.** The design said
   every wrapped button would grow a `spinner` element of its own; nine buttons across four screens,
   several of them out of shared templates, meant nine files carrying the same element under the same
   name. `BusyButtonView` builds it instead and `Style.uss`' `.busy-spinner` owns the look.
2. **`EditorCreateLevelView`'s Create button is NOT wrapped.** Creating raises the full loading
   screen, which is drawn above every modal, so a spinner on the button would be behind it. The busy
   gate inside `EditorService` still refuses the second press.
3. **Saving no longer disables the editor at all** - see section 6. The first version did, and the
   `BusyBlockMode` switch this record described has been deleted along with it.

**The seven `root_loading_*` entries are in the string table**, in both locales, written into
`Strings.csv` and imported from there (`Csv.ImportInto`, `removeMissingEntries: false`), with the
minted ids backfilled into the CSV so the sheet's id notes survive the next push. The **sheet is
deliberately NOT pushed**: the CSV also carried 27 unrelated keys and two changed guide bodies that
were work in progress at the time, and a push would have published those too.

There is no `root_loading_title` - nothing shows one. And there is no key for `LoadingStage.None`:
that state blanks the label rather than naming itself.

**These keys are composed at runtime** from the stage's own name, so no literal declares them and
neither `Audit Keys` nor `LocalizationTableTests` can see them. The lock those would have given is
the one thing this shape gives up; the alternative - seven literals in a switch - buys it back, and
is worth doing if a stage ever goes missing unnoticed.

## 1. The problem

Loading and saving a level both take seconds, and neither gives the player anything to look at.

- **Menu to Game.** `Services.Menu`'s `LevelView.Play` calls `ScopeManager.Load("Game")`. The menu
  screen is destroyed at once, the Game panel is built one or more frames later
  (`RootChildLifetimeScope.BuildWhenPanelReady`), and only then does `GameEntryPoint.StartAsync` read
  the file, deserialize it, validate it, load every resource, build the `LevelState` and finally show
  `GameView`. Nothing at all is drawn for that whole interval.
- **Editor, opening a level.** `EditorLevelsView` runs `EditorService.LoadLevelAsync` inside a live
  screen: the list stays clickable, nothing indicates the work, and a second click restarts the
  `AsyncRunner` on top of a half-applied `DisposeLevel`/`SetLevel`.
- **Editor, creating or importing.** `EditorCreateLevelView` runs `CreateLevelAsync`, which is
  `InitLevel` plus a full `Save`; an import pulls in a whole level.
- **Saving.** Six entry points, every one an `async void`, none of them re-entrant-safe: two Ctrl+S in
  a row start two concurrent `File.WriteAllBytesAsync` calls against the same path.

## 2. What made this more than a spinner

**The heavy work runs on the MAIN THREAD**, so a spinner alone would freeze rather than spin:

- `FileLoaderService.LoadEnvelope` yields on `File.ReadAllBytesAsync`, but `DeserializeEnvelope` is
  synchronous;
- `SaveEnvelope` serializes synchronously before it writes;
- `LevelLoaderService` runs `ValidationFacade.Validate`, a whole-level sweep;
- `EditorService.Save` runs `LevelCapacityUtils.GetPeakUsage` and `FontCharacterService.Apply`, two
  more whole-level sweeps.

What can move off the main thread is exactly the pure-managed half - serialization, validation, and
the two hint sweeps. What cannot is `LevelStateBuilder.AddLevel` and `PlayerService`'s capacity pass:
they touch NativeCollections and the mesh/texture registries. So the `Building` stage stays the one
that genuinely stutters, and that is stated rather than hidden.

## 3. Decisions the author made

1. **Move the CPU work to the thread pool.** A spinner that does not spin is worse than none.
2. **The loading screen is an overlay in every screen's root `.uxml`**, not a scope of its own.
3. **Stages as text, no percentage.** There is no honest progress number inside a single sweep.
4. **While saving, block everything**, with the narrower "only the write buttons" variant kept one
   constant away.

## 4. Findings that constrain the implementation

- **`PanelRenderer` has no `sortingOrder`.** Verified by reflection against the live editor: the type
  exposes `panelSettings`, `parentUI`, `pivot`, `pivotReferenceSize`, `position`, `visualTreeAsset`,
  `worldSpaceSize` and `worldSpaceSizeMode`, and nothing else. A second, root-owned `PanelRenderer`
  sharing the one `PanelSettings` therefore cannot be guaranteed to draw ABOVE the screen - which is
  why the overlay lives in each screen's own root asset, exactly like `error-screen`,
  `stats-overlay` and the two hint surfaces.
- **`SerializationService.GetDataSerializer` caches one `IDataSerializer` per `SerializationType`**,
  and each wraps a single shared `JsonSerializer`, which is not thread-safe. The library services
  (`ThemeLibraryService` and its three siblings) and `RegistryManager` call the loaders in batches, so
  the offload is guarded by one static gate inside `FileLoaderService`: free when uncontended, and
  correct no matter who calls.
  - **It is a plain `lock` INSIDE the pool delegate, and a `SemaphoreSlim` held across the `await`
    is what it replaced** - that version hung `Core.Tests`' `LoadEnvelope_PropagatesCancellation` for
    its full 180 s timeout. An awaited acquire whose continuation never resumes (a cancelled caller,
    a test run killed mid-flight) never reaches its `Release`, and a STATIC semaphore left taken
    deadlocks every serialization in the process until the domain reloads. A `lock` is entered and
    left inside one synchronous delegate, so there is no state to strand. The cost is that a
    contended call parks a pool thread rather than yielding it.
- **`Core` cannot reference `Services.Shared`** - the layers run bottom-up - yet the `Reading` and
  `Validating` stages are born in `Core`'s `LevelLoaderService`. So the CONTRACT (`LoadingStage` +
  `ILoadingProgress`) lives at the bottom, in `Shared`, and the implementation stays up in
  `Services.Shared`.
- **`RegisterViewUnmanaged` does not register a view as `View`**, so `RootChildService` never
  initializes one; the lifecycle comes from VContainer through `IInitializable`/`ITickable`, the way
  `StatsOverlayView` already gets it.
- **`LocalizationCoverageTests.EveryUxmlTextAttribute_IsBoundToTheTable`** means the stage `Label` is
  filled at runtime and therefore carries `runtime-text` rather than a binding, while
  `LocalizationTableTests` requires the new keys to actually exist in the table.

## 5. The design

### 5.1 The contract, in `Shared`

`Assets/Code/Shared/Progress/`:

- `LoadingStage` - `None`, `Reading`, `Validating`, `Resources`, `Building`, `Saving`, `Creating`,
  `Deleting`. One localization key each. Plain C#: no UniRx, no UnityEngine.
- `ILoadingProgress` - `IDisposable Begin(LoadingStage)` and `void Report(LoadingStage)`. That is all
  `Core` needs; `IsActive` and the change event are UI concerns and stay out of it.

### 5.2 The state, in `Services.Shared`

`Assets/Code/Services/Shared/Progress/`:

- `LoadingScreenService : ILoadingProgress` - app-wide singleton, so it survives a screen swap, which
  is the whole point. `IsActive`, `Stage`, `Changed` (a UniRx `Subject`, as everywhere else here).
  `Begin` nests by counting: an inner call only changes the stage, so the screen never blinks.
- `BusyGateService` - app-wide singleton, `ITickable`. `IsBusy`, `Changed`,
  `bool TryEnter(out IDisposable slot)`. This IS the single slot: a second caller gets `false` and
  quietly gives up. Its tick is what drives every registered spinner.

Both are registered in `RootScope` before `ScopeManager`, which opens the slot from `Load`.

### 5.3 Who owns the loading screen across a screen swap

`ScopeManager.Load` opens `Begin(Reading)` and holds the slot; the incoming screen's entry point
closes it when it has finished starting. That covers every screen swap AND the app's own boot
(`RootEntryPoint` calls `ScopeManager.Boot`), and nobody can forget to do it by hand.

`GameEntryPoint` reports `Resources` before `InitLevel` and closes after `Show<GameView>()`; its
round-trip branch closes immediately, since there is nothing to load. `EditorEntryPoint` and
`MenuEntryPoint` close at the end of their own start.

**Known remainder:** for the one or two frames between the old panel being destroyed and the new one
being ready, no UI is drawn at all. The only fix is a second `PanelRenderer`, which has no
`sortingOrder` to put it on top - so this is accepted rather than worked around.

### 5.4 The UI

`Assets/UI Toolkit/UXML/Root/LoadingScreen.uxml` plus a sibling `LoadingScreenStyle.uss`. It is
full-screen and `safe-area-bleed`, painted with `var(--color-background1)` and deliberately NOT
`.bg1`: that class rounds and clips, which is wrong for something that must reach the physical edge.
It instances the existing `Utils/LoadingImage.uxml` and carries a `runtime-text` stage label.

The instance is added to `MenuRoot.uxml`, `GameRoot.uxml` and `EditorRoot.uxml`, between
`hint-tooltip-container` and `error-screen` - a crash report always outranks a loading screen.

`Services.Root`'s `LoadingScreenView` is registered in `RootChildLifetimeScope` next to
`stats-overlay`, so every root asset MUST carry the element and a missing one fails loudly. On
`Initialize` it reads the service's current state and shows itself immediately, which is what closes
the window where the new screen's panel has only just been built.

### 5.5 Save busy

`Services.Shared`'s `BusySpinner` (rotates a `VisualElement` off `BusyGateService`'s tick) and
`BusyButtonView` (disables its button and reveals the spinner inside it) are the visible half.

The obligatory half is the gate inside `EditorService` itself: `Save`, `SaveLevelAs`, `SaveMetaAs`,
`Delete`, `LoadLevelAsync` and `CreateLevelAsync` all start with `TryEnter`. Buttons alone would not
do - `ShortcutId.EditorSave` (Ctrl+S) and the command palette both reach `Save` without touching one.

`EditorView` carries `BusyBlockMode` as a `const` with both branches written: `Everything` disables
the toolbar CONTAINERS (UI Toolkit propagates enabled state downward, so the forty buttons are never
named one by one), `WriteOnly` disables only the write buttons. Switching variants is one constant.

## 6. Saving does not freeze the editor - and the numbers that decided how

The first version disabled the whole editor screen for the length of a save. On this project's own
larger level that is **ten seconds of dead UI**, which is not a tolerable answer.

**The freeze was never about the double press.** Operations mutate `Level` in place on the main
thread while `SerializeEnvelope` walks it on a pool thread: a concurrent edit is a
`Collection was modified` out of Newtonsoft, or a torn file. The busy slot answers the double press;
only a frozen model answers this.

So `SaveInternal` **snapshots and writes the snapshot**. Measured on the two levels in
`PersistentData/levels`, warm, Editor idle:

|                        | 3.2 MB level | 13.8 MB level |
|------------------------|-------------:|--------------:|
| `Level.Copy()`         |        31 ms |        124 ms |
| `GetPeakUsage`         |            - |         11 ms |
| `FontCharacterService` |            - |         23 ms |
| `SerializeEnvelope`    |      2796 ms |       9627 ms |
| `DeserializeEnvelope`  |      2779 ms |      12530 ms |

The snapshot is **~1.2% of the write**, and both halves scale linearly with the level, so the ratio
does not drift as levels grow. The frozen window is the snapshot plus the two hint sweeps - ~160 ms
on the larger level against ~9.7 s before.

**The hint sweeps stay on the LIVE level, inside the freeze**, and that is deliberate: they cost
34 ms together, and running them on the snapshot instead would leave the model in memory disagreeing
with the file it was just written to - the Raw tab reads that model. Awaiting them would be worse
than either: an edit landing between the sweep and the snapshot writes hints describing a level that
was never saved.

`EditorView` therefore no longer disables its own root, and `BusyBlockMode` is gone with it - the
freeze is synchronous, so there is nothing to press during it, and the write itself only needs the
write buttons held.

### Two optimisations that were measured and rejected

**Scope: not recorded.** The only conditions stated anywhere in this file are "small" and "large"
levels - no machine, no build configuration, no corpus revision. Treat both bullets as unscoped:
they are strong enough to stop a repeat attempt on the same code, and not strong enough to settle
the question on different hardware or a changed `GameLevel.Pull`.

- **A retained snapshot refilled with `Update`/`Pull` instead of a fresh `Copy` per save.** It
  should allocate less and does not. Measured twice, five months apart, with the same verdict and
  different reasoning. FIRST: `GameLevel.Pull` re-copied `Objects` wholesale
  (`Objects = src.Objects.CopyDictionary()`) and the objects ARE the level - Copy/Update/Pull
  **34/35/32 ms** small, **131/120/124 ms** large, one number inside noise. SECOND (2026-09-20, .NET
  8 headless over `TestLevels/BotCorpus`): `ModelUtils.PullDictionary` merges in place now, so that
  reasoning is dead - but the collections UNDER each object are still copied wholesale, so `Pull`
  allocates **80-95 %** of what `Copy` allocates (volcano 22.5 MB against 28.1 MB) and is no faster
  (37 ms against 28 ms). A retained buffer would hold a second full level graph for the entire
  session, which is the very cost that ruled out the live-shadow design, and buy nothing.
  **What DID pay was removing a snapshot rather than making one cheaper** - see
  `Docs/Issues/AUTOSAVE_HISTORY.md`, "One snapshot and one serialization per autosave".
- **Bson instead of Json for a big level.** It is **slower AND larger**, in both directions and on
  both levels: write 3422 ms / 4.1 MB vs 2823 ms / 3.2 MB on the small one, and 15575 ms / 17.9 MB vs
  9627 ms / 13.8 MB on the large one; read 3841 ms vs 3337 ms. A level is mostly small floats, which
  Bson stores as eight fixed bytes each while Json writes a short decimal string - and Newtonsoft's
  cost is dominated by contract resolution rather than by formatting, so the binary writer wins
  nothing back. **Bson is not the lever for save time.**

### What is still slow, and is the real target

Serializing the larger level is 9.6 s and reading it is 12.5 s. Nothing above changes that - it only
stops the editor from being held hostage by it. See section 7.

## 7. Where the serialization time actually goes

Measured on the 3.2 MB level (4151 objects), each subtree serialized on its own:

| subtree | time | size |
|---|---:|---:|
| **`Game.Objects`** | **1422 ms** | 2.32 MB |
| **`Resources`** | **672 ms** | 0.89 MB |
| Events / CameraEvents / PostProcessing / PlayerEvents | 2 / 2 / 1 / 0 ms | ~0.01 MB |
| Settings / Audio / Hints | 0 ms | ~0 |
| whole level | 2043 ms | 3.22 MB |

Two subtrees are the entire cost. Then, on that same `Game.Objects`:

| serializer | time | size |
|---|---:|---:|
| ours | 1421 ms | 2.32 MB |
| **ours with the contract resolver but NO converters** | **295 ms** | 2.93 MB |
| stock Newtonsoft, nothing of ours | 279 ms | 2.93 MB |

**The `ContractResolver` is innocent** - 295 against a stock 279 is noise, and it only overrides
`CreateObjectContract` while `DefaultContractResolver` caches contracts per type. **The converter
layer is 1126 ms of 1421, i.e. 79% of the objects tree**, and it produces FEWER bytes while doing it.
Also ruled out by inspection: `TypeNameHandling` is `None`, so no `$type` is written, and
`ConverterRouter` already caches type→converter in a `ConcurrentDictionary`.

Inside that layer, `JsonConverterCustomType.WriteJson` makes **two** full serializer entries per
value - one for the type tag, one for the members - and seventeen converters are built on it,
including `FloatConverter`, `Vector2Converter` and `ColorConverter`, which are the most common
values in a level.

### The tag write is fixed; it was not the expensive half

`serializer.Serialize(writer, tag)` is now `writer.WriteValue(GetCustomTypeIndex(value))`, and the
read side reads the number instead of deserializing it. Output is **byte-identical** to the file it
came from (verified on the 3.2 MB level, 3 377 613 bytes both ways), so no version bump and no
migration.

**What it bought, measured over three passes:**

| | before | after |
|---|---:|---:|
| `Game.Objects` | 1422 ms | **1421 ms** |
| `Resources` | 672 ms | **470 ms** |
| whole level | 2043 ms | **1838 ms** |

About 10% overall, all of it in `Resources`, and **nothing at all on `Objects`** - against a
prediction of 425 ms. The prediction came from a micro-benchmark that timed the call through
`MethodInfo.Invoke` and outside any surrounding serialization, and it was wrong: an enum takes a fast
path on the way in, so the tag entry was never the expensive one. **Recorded because the number is
easy to over-read** - it is the micro-benchmark's, not a claim about whole-tree time.

### The second entry was tried too, and it is not the cost either

The remaining suspect was `SerializerDefault.Serialize(writer, value)` - one full top-level
serialization entry per value, ~75 605 of them in this tree. It was tested rather than argued about:
a `TryWriteValue` hook on the base converter, overridden to hand-write the members of
`Vector2Value`, `FloatValue` and `Color4Value` - the three commonest values in a level - straight
onto the writer, skipping that call entirely. Output stayed byte-identical.

**Eight passes on that build: min 1398, max 1437, mean 1419 ms - against 1421 ms without it.** The
change is inside the measurement's own noise. An earlier three-pass reading of 1352 was a low
outlier, and taking it at face value is exactly the mistake the tag prediction already made once.

**Reverted, hook and all.** Each override is a hand-kept duplicate of what the contract writes, so a
field added to one of those three models and not to its writer changes the wire format silently -
a real hazard to carry for a measured zero.

### So what IS the 1120 ms

Not the tag, and not the nested entry: by elimination it is the per-value **dispatch** -
`ConverterRouter`'s resolve plus Newtonsoft's own converter-invocation path around every value, which
the no-converter serializer does not pay at all. That is where anything aimed at this number has to
start, and it should start by measuring, not by reading the shape of the code: two hypotheses that
looked obvious from the source have now been falsified by measurement in a row.

The ceiling is still worth knowing: if the converter layer cost what the no-converter path costs,
`Objects` would go 1421 → ~300 ms and the large level's write 9.6 s → ~3.5 s.

## 8. Deliberately not done

- A second `PanelRenderer` to cover the panel-swap gap - see 5.3.
- A percentage or a progress bar - see decision 3.
- **Autosave.** Done separately, the same day - `AUTOSAVE_HISTORY.md`. It reuses this record's
  snapshot (section 6) and, unlike everything here, deliberately does NOT take the busy slot.

---

## 9. Cancelling a load, and a bar that means something, 2026-09-02

Before this, exactly one thing in the whole app could be abandoned - the warm bot's bake - and it
worked only because the bake yields the frame back every 8 ms. A level load offered nothing: the
player pressed Play on a 16 MB level and waited 19 s with a spinner, or killed the app.

### The shape

**Cancelling is a token; where to go afterwards belongs to whoever was working.** `ScopeManager` owns
a `CancellationTokenSource` per load (`LoadToken`/`CancelLoad`), and `BeginScreenLoad` now takes the
offer alongside the stage - the swap's session is the one that spans the whole load, and a nested
session that brings no cancel of its own leaves the outer offer standing, so one button covers every
stage without any of them opting in. What each stage does about it differs: `Resources` and
`Building` honour the token promptly, `Reading` does not honour it at all (see below), so a Cancel
pressed during a long parse takes effect when that parse finishes.

Two answers to "and then what", because they genuinely differ:

- **Cancelled before the teardown** (during the two frames the swap waits for the indicator to be
  painted) - `ScopeManager` answers itself: the live screen is still there, so it stays on it.
- **Cancelled inside the load** - `GameEntryPoint` answers: it goes back to the boot key. It is the
  only thing that knows a level was being opened at all.

### Reading was made interruptible, and it was WITHDRAWN the same day

This is the part to read before trying it again, because the attempt looked correct, passed every
test that was run, and shipped a broken game.

**What was built.** A `ReadObserver` was handed to the SDK's `DeserializeEnvelope`, and a
`JsonTextReader` subclass called it once per token so a 15-second parse could be cancelled and could
report an honest percentage. `FileLoaderService` polled the observer from the main thread while the
pool thread read - correct in itself, since `ILoadingProgress` ends at a `VisualElement`. Reads under
1 MB kept the old path.

**What it did.** Every level of a megabyte or more deserialized to an EMPTY level: the whole
structure present, every collection default-constructed. volcano opened as nothing.

**Why nothing caught it.** The SDK's serialization tests call the serializer directly and never pass
an observer, so they exercised the untouched path. `CorpusLoadCostTests` reads the corpus files
without going through `FileLoaderService` at all. The whole EditMode suite passed - 4494 tests -
while the game could not open a real level.

**Why it was worse than a normal bug.** The empty level was handed straight to the level pool (§10),
which wrote it to disk. A broken parse then survived restarts and presented as the cache returning
the wrong level, which is where the investigation started rather than where the fault was.

**The rules it bought, and they are the point of this section:**

- **Anything that changes how a level is READ is locked by a test comparing it against the same read
  WITHOUT the change.** Not a round trip, not a self-consistency check - the two paths, same bytes,
  `Level.Equals`. Every test that passed here was self-consistent.
- **A test that does not go through the production call graph does not cover it.** `Core.Tests` reads
  the corpus, but not the way the game does.
- **Never subclass a third-party reader to observe it.** Whatever the mechanism turned out to be, the
  parser is the one thing in this pipeline with no observable contract to hook, and the cost of being
  wrong about it is a game that opens empty levels.

`FileLoaderService.DeserializePayload` is byte-identical to what it was before; only a comment
remains, pointing here. Reading is therefore still not cancellable and still shows no percentage -
`Resources` and `Building` do, and those are real.

`Resources` reports a fraction too, and that one is exact: a level names every image, font and track
it needs, so the denominator is known before the stage starts. Counted per resource rather than per
byte - a 9 MB song and a 4 KB icon are one step each.

### Where cancel is deliberately NOT offered

- **`Building`** (`LevelStateBuilder.AddLevel`) is still one synchronous main-thread call. Making it
  steppable is worth doing - it also removes the freeze - but it is 0.60 s of volcano's 19 s, it
  touches the most performance-sensitive file in `Core`, and the equivalence test that would make it
  verifiable without playing a level does not exist yet. Left as the next step rather than done
  blind; see §8's rule about this path.
- **Creating a level and deleting one** (`EditorService`) write files. Stopping either half way
  leaves a folder that is neither the old thing nor the new one, which is worse than the wait.
- **`Save`** raises no loading screen at all (§6), so there is no surface to put a button on.

The editor's two READING paths do get one (`EditorService.BeginCancellable`): an abandoned open or
restore leaves no level open, which is a state the editor already has and starts in.

### One round trip removed

`WebResourceLoader.GetAudioType` asked the server for a `Content-Type` with a HEAD request *before*
the request that actually fetches the audio, and only then looked at the extension. The order is
flipped: the extension answers nearly every time (a level names its own song), and the HEAD stays as
the fallback for a URI that names nothing. On mobile data that was one full latency per track.

---

## 10. The level pool, 2026-09-02 - BUILT, THEN DISCONNECTED THE SAME DAY

**Status: dead code awaiting deletion.** Nothing constructs, registers or calls it. `RootScope` does
not register `LevelCacheService`, `LevelLoaderService` hooks nothing, and no `cache/` directory is
created at runtime. The files are left in the tree on purpose, marked as deletion candidates, for
the session that builds the `.blob` format to read before removing them -
`Docs/Issues/MODEL_CODEGEN_HISTORY.md` is what replaced it, and records the 49x it bought.

**Why it was disconnected rather than kept:** everything it does is what a fast FORMAT does, plus
the cost of deciding when it is stale, an invalidation hook on every write path, and a second
hand-written serializer for the object tree to keep in step with the real one. A format has none of
those problems, because it cannot disagree with the file - it IS the file. The decision is the
author's and the direction is §9's lesson applied one level up: fix the reader, not the symptom.

The rest of this section describes what was built, and is worth reading because the `.blob` work
faces the same questions.

A parsed level is kept, so the second time it is opened costs a DECODE rather than a PARSE. It lives
in the SDK (`Services/Cache/`) because a cache of a level is a fact about the format, and because
the future server needs the same thing over the same abstraction.

### Why a decode is a different order of work from a parse

§7 puts 79% of the objects subtree in the converter layer, and the SDK's own `AGENTS.md` names the
real cost as Newtonsoft **binding members by reflection** - which both formats pay identically,
which is why BSON measured only 5% faster. Nothing configured on a general serializer skips that.

The number that says how much is available was already in this repository, in
`AUTOSAVE_HISTORY.md` §4: **`Level.Copy()` - a hand-written deep clone of the same graph, no
reflection anywhere - runs in 131 ms on a 13.8 MB level**, against 11-15 s to deserialize one. A
codec is that shape of work. So the cache does not make parsing faster; it stops paying for it.

### The shape

- **`LevelCacheKey`** is what makes a payload answer for a source: its identity, its length, its
  stamp, and the codec generation. Four parts because each catches a different way of being wrong -
  and **nothing here is a hash of the content**, since hashing 16 MB to decide whether to skip
  reading 16 MB gives most of the cost back.
- **`LevelObjectCodec`** is the object tree, written out by hand: five object types, the keyframe
  families, the polymorphic value variants and the id primitives. It is the same boilerplate the
  model already accepts for `Copy`/`Update`/`Pull`/`Equals`, and the same code a source generator
  would emit - so it composes with that work rather than competing with it.
- **`LevelCacheCodec`** is the payload, and it is TWO HALVES on purpose. `Game.Objects` is 18.1 MB
  of volcano's 18.5 MB and goes through the hand-written codec; everything else - settings,
  resources, the four event aggregates, audio, hints - is a few hundred kilobytes and goes through
  the REAL serializer as an ordinary BSON envelope. That is what keeps this maintainable: the small
  half stays correct on its own whenever the model changes, with no per-type code to update. Prefab
  templates carry objects too and take the fast half, or a prefab-heavy level would fall back onto
  the slow one.
- **`LevelCachePool`** is the service, and it is a POOL rather than a file cache: two tiers, memory
  for this session and an `IContentStore` for the next. **Both hold BYTES, never a `Level`** - every
  consumer of a level mutates it, so handing out one graph twice is the bug that surfaces a week
  later as a level carrying somebody else's edits, and handing out `Copy()` instead would cost the
  131 ms the decode itself costs.

### It WAS wired at the service, never at the buttons

`LevelLoaderService` owns every way a level is read, written or deleted, so the cache was hooked
there - the same reasoning `BusyGateService` records for the busy slot. A save started by Ctrl+S, by
the command palette, by Quit, by a format change, by a password change or by a generator all end in
the same four methods, and so does every delete. `LevelBackupService.RestoreBackup` was the fifth
write path and the only one that does not route through them, so it invalidated too.

That wiring is REMOVED - both files are back to what they were, bar one comment in
`LevelLoaderService` pointing here. The shape is recorded because it is the right shape for any
gate of this kind, not because anything uses it now.

### Two rules that are not negotiable

- **A protected level is NEVER cached.** Its whole point is that its content is unreadable on disk
  without the passphrase, and a payload holding the decrypted objects beside it would give that away
  completely. `LevelCacheService.KeyOf` refuses a folder holding an encrypted twin, so there is no
  setting and no code path.
- **Every failure is a MISS.** A truncated payload, one from another codec generation, one naming a
  prefab the level no longer has, a store that will not open - all of them mean the level is parsed
  the ordinary way. `LevelCacheTests` asserts this on garbage, on random bytes and on every prefix
  of a real payload, because a cache that can fail a load is worse than no cache.
- **A payload is READ BACK AND COMPARED before it is kept.** `PutAsync` decodes what it just encoded
  and asks `Level.Equals`; anything else is dropped from both tiers. This is what separates a cache
  that can be ABSENT from one that can be WRONG, and the second kind outlives the session that
  caused it. It costs one decode and one deep compare on the write path, which is the path that has
  just spent seconds parsing the file - the cheapest moment in the feature to buy the guarantee.
  It does NOT make the cache a check on the parse: §9's empty level was empty before it got here,
  and a faithful cache of an empty level is exactly what this stored.

### What is deliberately not done

- **Nothing is written in the background.** The payload is encoded on the way out of the read that
  produced it, while the loading screen is still up. A background write would need the level to stop
  being mutated for as long as it ran, which is exactly what the editor does not promise.
- **The store is never swept.** A stale payload is addressed by a length and a stamp nothing will
  ask for again, so it is dead bytes rather than a wrong answer; `cache/levels/` is safe to delete
  whole at any moment, which is the property that makes a sweep unnecessary rather than missing.
- **`LevelState` is not cached, and cannot be.** It is a shared arena created once per session, with
  game-defined content and the editor's own inframe objects living in it beside the level's - so
  there is no slice of it that is "this level", and `AddLevel`/`RemoveLevel` are what put a level in
  and take it out. Caching the MODEL is what leaves that machinery untouched.

## Editor level-memory measurement, 2026-09-22

**Scope:** recorded comparison of two Unity Editor Memory Profiler snapshots, before and after
opening one prefab-heavy level. The level had 781 authored objects and 721 placements expanding to
54 754 runtime objects, 205 927 keyframes and 11 234 frames. This is a dated measurement, not a
current size guarantee or a shipped-player memory capture. The original snapshot identifiers stay
in private provenance.

Opening the level added about **195 MB TotalUsed**. Its native `LevelState` data accounted for
about **17.6 MB** of `UnsafeUtility Malloc(Persistent)`, approximately 330 bytes per expanded object
including maps and keyframes. The larger deltas included Mono VM/JIT (+60 MB), GPU (+41 MB), UI
Toolkit (about +25 MB) and glyph atlases (+7.5 MB). These are Editor-process costs, not a complete
attribution of the player. Struct-size arithmetic had predicted 31 MB for the native data, about
1.8 times the observed value.

### Hypotheses ruled out by this comparison

**Scope:** the ordinary level-open operation and the one dataset above; no mass delete was exercised.

- **Ordinary operation history held a full clone per expanded object.** `LevelEditorOperation`
  instances increased from 101 to 152 and accounted for less than 0.1 MB. This does not bound a mass
  delete's retained objects. The later `HistoryBudgetPlanner` and retained-object accounting are
  described in `Docs/Architecture/OPERATION_GRAPH.md`; the old concern about an absent object budget
  must not be restated as the current implementation.
- **The managed SDK graph cost tens of megabytes.** Its measured increase was 1.48 MB with 3 393
  live `RectObject` instances, rather than one managed instance per runtime expanded object.
- **This open had added a large decoded PCM allocation.** Native `AudioClip` counts and headers were
  unchanged (121 objects, 143 KB), and FMOD grew about 0.25 MB. That contradicts a blanket estimate
  of about 90 MB for this capture; it does not prove that every future audio load mode or player
  behaves the same. Inspect the effective loader and a fresh capture before generalizing.

Use snapshots to price a memory optimization and retain the measured process and operation.
`Docs/PROFILING.md` explains why an Editor snapshot cannot answer a player's total-memory question.
