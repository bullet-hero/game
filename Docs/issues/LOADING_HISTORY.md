# LOADING_HISTORY

Design record for the level loading screen and the save-busy indicator, written 2026-08-24 so the
work can be picked up in a fresh session without redoing the exploration or re-asking the author.

## 0. Status — implemented 2026-08-24, with two deviations and one thing left

Everything below shipped. Two things differ from what was designed, and both are deliberate:

1. **The busy spinner is created in code, not authored into each button's `.uxml`.** The design said
   every wrapped button would grow a `spinner` element of its own; nine buttons across four screens,
   several of them out of shared templates, meant nine files carrying the same element under the same
   name. `BusyButtonView` builds it instead and `Style.uss`' `.busy-spinner` owns the look.
2. **`EditorCreateLevelView`'s Create button is NOT wrapped.** Creating raises the full loading
   screen, which is drawn above every modal, so a spinner on the button would be behind it. The busy
   gate inside `EditorService` still refuses the second press.
3. **Saving no longer disables the editor at all** — see section 6. The first version did, and the
   `BusyBlockMode` switch this record described has been deleted along with it.

**The seven `root_loading_*` entries are in the string table**, in both locales, written into
`Strings.csv` and imported from there (`Csv.ImportInto`, `removeMissingEntries: false`), with the
minted ids backfilled into the CSV so the sheet's id notes survive the next push. The **sheet is
deliberately NOT pushed**: the CSV also carried 27 unrelated keys and two changed guide bodies that
were work in progress at the time, and a push would have published those too.

There is no `root_loading_title` — nothing shows one. And there is no key for `LoadingStage.None`:
that state blanks the label rather than naming itself.

**These keys are composed at runtime** from the stage's own name, so no literal declares them and
neither `Audit Keys` nor `LocalizationTableTests` can see them. The lock those would have given is
the one thing this shape gives up; the alternative — seven literals in a switch — buys it back, and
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
  `InitLevel` plus a full `Save`; the `gen_level_afterbeat` import pulls in a whole foreign level.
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

What can move off the main thread is exactly the pure-managed half — serialization, validation, and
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
  sharing the one `PanelSettings` therefore cannot be guaranteed to draw ABOVE the screen — which is
  why the overlay lives in each screen's own root asset, exactly like `error-screen`,
  `stats-overlay` and the two hint surfaces.
- **`SerializationService.GetDataSerializer` caches one `IDataSerializer` per `SerializationType`**,
  and each wraps a single shared `JsonSerializer`, which is not thread-safe. The library services
  (`ThemeLibraryService` and its three siblings) and `RegistryManager` call the loaders in batches, so
  the offload is guarded by one static gate inside `FileLoaderService`: free when uncontended, and
  correct no matter who calls.
  - **It is a plain `lock` INSIDE the pool delegate, and a `SemaphoreSlim` held across the `await`
    is what it replaced** — that version hung `Core.Tests`' `LoadEnvelope_PropagatesCancellation` for
    its full 180 s timeout. An awaited acquire whose continuation never resumes (a cancelled caller,
    a test run killed mid-flight) never reaches its `Release`, and a STATIC semaphore left taken
    deadlocks every serialization in the process until the domain reloads. A `lock` is entered and
    left inside one synchronous delegate, so there is no state to strand. The cost is that a
    contended call parks a pool thread rather than yielding it.
- **`Core` cannot reference `Services.Shared`** — the layers run bottom-up — yet the `Reading` and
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

- `LoadingStage` — `None`, `Reading`, `Validating`, `Resources`, `Building`, `Saving`, `Creating`,
  `Deleting`. One localization key each. Plain C#: no UniRx, no UnityEngine.
- `ILoadingProgress` — `IDisposable Begin(LoadingStage)` and `void Report(LoadingStage)`. That is all
  `Core` needs; `IsActive` and the change event are UI concerns and stay out of it.

### 5.2 The state, in `Services.Shared`

`Assets/Code/Services/Shared/Progress/`:

- `LoadingScreenService : ILoadingProgress` — app-wide singleton, so it survives a screen swap, which
  is the whole point. `IsActive`, `Stage`, `Changed` (a UniRx `Subject`, as everywhere else here).
  `Begin` nests by counting: an inner call only changes the stage, so the screen never blinks.
- `BusyGateService` — app-wide singleton, `ITickable`. `IsBusy`, `Changed`,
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
`sortingOrder` to put it on top — so this is accepted rather than worked around.

### 5.4 The UI

`Assets/UI Toolkit/UXML/Root/LoadingScreen.uxml` plus a sibling `LoadingScreenStyle.uss`. It is
full-screen and `safe-area-bleed`, painted with `var(--color-background1)` and deliberately NOT
`.bg1`: that class rounds and clips, which is wrong for something that must reach the physical edge.
It instances the existing `Utils/LoadingImage.uxml` and carries a `runtime-text` stage label.

The instance is added to `MenuRoot.uxml`, `GameRoot.uxml` and `EditorRoot.uxml`, between
`hint-tooltip-container` and `error-screen` — a crash report always outranks a loading screen.

`Services.Root`'s `LoadingScreenView` is registered in `RootChildLifetimeScope` next to
`stats-overlay`, so every root asset MUST carry the element and a missing one fails loudly. On
`Initialize` it reads the service's current state and shows itself immediately, which is what closes
the window where the new screen's panel has only just been built.

### 5.5 Save busy

`Services.Shared`'s `BusySpinner` (rotates a `VisualElement` off `BusyGateService`'s tick) and
`BusyButtonView` (disables its button and reveals the spinner inside it) are the visible half.

The obligatory half is the gate inside `EditorService` itself: `Save`, `SaveLevelAs`, `SaveMetaAs`,
`Delete`, `LoadLevelAsync` and `CreateLevelAsync` all start with `TryEnter`. Buttons alone would not
do — `ShortcutId.EditorSave` (Ctrl+S) and the command palette both reach `Save` without touching one.

`EditorView` carries `BusyBlockMode` as a `const` with both branches written: `Everything` disables
the toolbar CONTAINERS (UI Toolkit propagates enabled state downward, so the forty buttons are never
named one by one), `WriteOnly` disables only the write buttons. Switching variants is one constant.

## 6. Saving does not freeze the editor — and the numbers that decided how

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
| `GetPeakUsage`         |            — |         11 ms |
| `FontCharacterService` |            — |         23 ms |
| `SerializeEnvelope`    |      2796 ms |       9627 ms |
| `DeserializeEnvelope`  |      2779 ms |      12530 ms |

The snapshot is **~1.2% of the write**, and both halves scale linearly with the level, so the ratio
does not drift as levels grow. The frozen window is the snapshot plus the two hint sweeps — ~160 ms
on the larger level against ~9.7 s before.

**The hint sweeps stay on the LIVE level, inside the freeze**, and that is deliberate: they cost
34 ms together, and running them on the snapshot instead would leave the model in memory disagreeing
with the file it was just written to — the Raw tab reads that model. Awaiting them would be worse
than either: an edit landing between the sweep and the snapshot writes hints describing a level that
was never saved.

`EditorView` therefore no longer disables its own root, and `BusyBlockMode` is gone with it — the
freeze is synchronous, so there is nothing to press during it, and the write itself only needs the
write buttons held.

### Two optimisations that were measured and rejected

- **A retained snapshot refilled with `Update`/`Pull` instead of a fresh `Copy` per save.** It should
  allocate less and does not: `GameLevel.Pull` re-copies `Objects` wholesale
  (`Objects = src.Objects.CopyDictionary()`), and the objects ARE the level. Measured
  Copy/Update/Pull: **34/35/32 ms** small, **131/120/124 ms** large — one number inside noise. A
  retained buffer would hold a second full level graph for the entire session, which is the very cost
  that ruled out the live-shadow design, and buy nothing. Make `GameLevel.Pull` merge `Objects` in
  place and this is worth revisiting; it is two lines in `SaveInternal`.
- **Bson instead of Json for a big level.** It is **slower AND larger**, in both directions and on
  both levels: write 3422 ms / 4.1 MB vs 2823 ms / 3.2 MB on the small one, and 15575 ms / 17.9 MB vs
  9627 ms / 13.8 MB on the large one; read 3841 ms vs 3337 ms. A level is mostly small floats, which
  Bson stores as eight fixed bytes each while Json writes a short decimal string — and Newtonsoft's
  cost is dominated by contract resolution rather than by formatting, so the binary writer wins
  nothing back. **Bson is not the lever for save time.**

### What is still slow, and is the real target

Serializing the larger level is 9.6 s and reading it is 12.5 s. Nothing above changes that — it only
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

**The `ContractResolver` is innocent** — 295 against a stock 279 is noise, and it only overrides
`CreateObjectContract` while `DefaultContractResolver` caches contracts per type. **The converter
layer is 1126 ms of 1421, i.e. 79% of the objects tree**, and it produces FEWER bytes while doing it.
Also ruled out by inspection: `TypeNameHandling` is `None`, so no `$type` is written, and
`ConverterRouter` already caches type→converter in a `ConcurrentDictionary`.

Inside that layer, `JsonConverterCustomType.WriteJson` makes **two** full serializer entries per
value — one for the type tag, one for the members — and seventeen converters are built on it,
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

About 10% overall, all of it in `Resources`, and **nothing at all on `Objects`** — against a
prediction of 425 ms. The prediction came from a micro-benchmark that timed the call through
`MethodInfo.Invoke` and outside any surrounding serialization, and it was wrong: an enum takes a fast
path on the way in, so the tag entry was never the expensive one. **Recorded because the number is
still quoted in `JsonConverterCustomType`'s own header** — it is honest about the micro-benchmark and
should not be read as a claim about whole-tree time.

### The second entry was tried too, and it is not the cost either

The remaining suspect was `SerializerDefault.Serialize(writer, value)` — one full top-level
serialization entry per value, ~75 605 of them in this tree. It was tested rather than argued about:
a `TryWriteValue` hook on the base converter, overridden to hand-write the members of
`Vector2Value`, `FloatValue` and `Color4Value` — the three commonest values in a level — straight
onto the writer, skipping that call entirely. Output stayed byte-identical.

**Eight passes on that build: min 1398, max 1437, mean 1419 ms — against 1421 ms without it.** The
change is inside the measurement's own noise. An earlier three-pass reading of 1352 was a low
outlier, and taking it at face value is exactly the mistake the tag prediction already made once.

**Reverted, hook and all.** Each override is a hand-kept duplicate of what the contract writes, so a
field added to one of those three models and not to its writer changes the wire format silently —
a real hazard to carry for a measured zero.

### So what IS the 1120 ms

Not the tag, and not the nested entry: by elimination it is the per-value **dispatch** —
`ConverterRouter`'s resolve plus Newtonsoft's own converter-invocation path around every value, which
the no-converter serializer does not pay at all. That is where anything aimed at this number has to
start, and it should start by measuring, not by reading the shape of the code: two hypotheses that
looked obvious from the source have now been falsified by measurement in a row.

The ceiling is still worth knowing: if the converter layer cost what the no-converter path costs,
`Objects` would go 1421 → ~300 ms and the large level's write 9.6 s → ~3.5 s.

## 8. Deliberately not done

- A second `PanelRenderer` to cover the panel-swap gap — see 5.3.
- A percentage or a progress bar — see decision 3.
- **Autosave.** Done separately, the same day — `AUTOSAVE_HISTORY.md`. It reuses this record's
  snapshot (section 6) and, unlike everything here, deliberately does NOT take the busy slot.
