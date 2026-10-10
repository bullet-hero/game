# Loading a heavy level: `volcano` - handoff

> **Status:** investigation, 2026-08-26; section 7.1 has since been built and changed the question.
> Read section -1 first - statements written before it are marked where they no longer hold.

Written 2026-08-26 as an investigation; **§7.1 has since been done, and it changed the question.**
The measured breakdown is §-1 below, and it is the part to read first - several statements further
down were written before it and are marked where they no longer hold.

Read `LOADING_HISTORY.md` first - §6 and §7 there already hold the timings this builds on, and §7
already falsified two of the obvious hypotheses about the converter layer. Do not repeat them. A
third has now been falsified too; see §-1.

---

## -3. The UNLOAD was quadratic, and the fix for it had been applied to a helper only, 2026-08-28

Closing volcano cost about what opening it did - ~19 s - and the whole of that was one line.

`LevelStateBuilder.RemoveObjectInstance` ended with `levelState.Ids.RemoveDefault(objectId)`, i.e.
`Frame2Id.Remove`, which `NativeQuickIntervalTree` answers by scanning every interval it holds.
That is the exact call `IdsGroup`'s teardown pair was written to keep out of the per-object loop:
commit `2b369af` extracted `RemoveObjectInstance` out of `RemoveObject` and left the trailing
`RemoveDefault` inside the extracted body, so `RemoveObjects` paid the scan per object, then called
`RemoveDefaultKeepSpan` on a span that was already gone, then `ClearSpans` on an empty tree.
`RemoveObject` (the editor's single-object delete) paid it twice.

| | volcano |
|---|---:|
| objects | 19,341 |
| interval comparisons, N^2/2 | ~1.9e8 |
| boxes, 2 per comparison | ~3.7e8 (~9 GB of Boehm garbage per unload) |

The boxing is the predicate itself: `RemoveAll`'s `static (interval, val) => Equals(interval.Value,
val)` resolves to `object.Equals(object, object)` because `TValue` is constrained `unmanaged` and
nothing more, so both ObjectIds box on every comparison. That is upstream
(`vertoker.UnityIntervalTree`) and still stands - `where TValue : unmanaged, IEquatable<TValue>` or
an `EqualityComparer<TValue>.Default` is the fix, and it belongs in that repo.

### Why the regression test did not see it

`Core.Tests`' `IdsGroupTeardownTests` called `RemoveDefaultKeepSpan`/`ClearSpans` **directly** - it
asserted what the teardown was meant to do, not what `RemoveObjects` does - and stayed green through
the whole regression. It drives the real `LevelStateBuilder.RemoveObjects` now (`RemoveObjects` is
`internal`, `Core/AssemblyInfo.cs` opens it to `Core.Tests`), against a hand-built `LevelState`
holding only the two groups that loop touches.

### Measured after the fix

`Teardown_OfHeavyLevel_StaysWellUnderAFrameBudget`, 20,000 objects: **216 ms**, against tens of
seconds before. Linear but not free - 280k removals across the fourteen maps a `RectObject` occupies,
under the Editor's collection safety checks, plus one `NativeListedHashMap.Defragment` per map per
30% of keys retired. The budget is 1000 ms so a slower machine does not read as a regression.
Before the fix teardown was quadratic (the interval tree answers a removal by scanning every interval):
2000 objects took 252 ms and 8000 took 4088 ms. The test uses an ABSOLUTE budget, not a ratio: at a linear
cost both ends of a ratio sit in the noise, while the quadratic path misses the budget by two orders of
magnitude.

**This changes nothing about #-2's memory story**: 216 ms of teardown is not where 22 GB went during
a corpus RUN. It does remove one source of unload-time garbage from the picture.

---

## -2. The load is not the expensive part any more - the RUN is, 2026-08-26

volcano now passes the corpus. The editor it passed in did not survive being closed: it went down at
final teardown, out of memory, with a player build running in another editor on the same machine.

**What the crashed session's log actually says** (`Logs/Editor-prev.log`, run of 2026-08-26 16:08):

```
Memory consumption went from  4.96 GB to  4.96 GB    <- between runs
Memory consumption went from 26.93 GB to 26.93 GB    <- during a corpus run
...
Memory consumption went from 26.02 GB to 25.99 GB    <- editor shutdown, holding all of it
Cleanup mono
abort_threads: Failed aborting id: ...
```

The baseline this editor idles at is **4.2-4.9 GB**. A corpus run takes it to **~27 GB** and it comes
back down only across a domain reload, i.e. between test RUNS, never between cases. The last run's
22 GB was still resident when the editor was asked to quit.

### What this does and does not rule out

Ruled out:

- **Assets.** `UnloadUnusedAssets` moved the number by 0.03 GB, repeatedly.
- **The load.** `CorpusLoadCostTests` already measures the parsed level's live heap at **137 MB**
  (§-1). Whatever grows to 22 GB does it while the level PLAYS, not while it opens.
- **A per-frame managed allocation on the simulation path.** Read end to end -
  `PlayerService.Tick` -> `LevelPlayer.Simulate` -> `LevelFrameStateBuilder.Build*` ->
  `BuildInstancesJob` -> every provider -> `BotService.GetInput` -> `BotLookahead` - and the settled
  path allocates **nothing** managed. Every job payload is a struct, every buffer is `Persistent` and
  taken once, the only temporaries are constant-size `NativeArray<JobHandle>`s. This was the leading
  hypothesis on the arithmetic below and it is dead.

NOT ruled out, and the report that looked like it did rules out less than it appears to: the
process's leak report at exit accounts for **157 MB** across every native label, but that is what was
never FREED, not what was HELD. 22 GB of legitimately-held native memory released during shutdown
leaves exactly that trace. So both halves are still live candidates:

- **The mono heap.** Unity's leak report does not account for it at all, `UnloadUnusedAssets` cannot
  touch it, and Boehm **never returns it to the OS** - a heap that has once grown to 22 GB stays
  22 GB for the session whatever is collected inside it. It also explains the observation that looks
  strangest, that the number resets between test RUNS but never between cases: a domain reload is a
  new heap. (`gcIncremental: 1`; nothing overrides `GarbageCollector.GCMode`.)
- **Native buffers held for the duration of a play session** - anything sized off a capacity that
  grows and, by design here, never shrinks while a level runs (`LevelPlayer.ResetCapacity` is the
  unload path only, and `BotLookahead.EnsureCapacity` never follows it down).

### The arithmetic, and what it is worth

22 GB over volcano's 14,193 ticks is **~1.6 MB per tick**, and 19,341 objects at 80 bytes each is
1.5 MB - which is why "one allocation per frame, sized by the object count" was the first hypothesis.
It has now been read for and is not there. **Do not go looking for a second coincidence of the same
kind**: a spike that is not per-tick at all - one buffer sized wrongly once, or a growth path that
re-runs a few dozen times over a whole pool - reaches the same total and looks identical in every
number recorded so far.

### Measured from now on rather than inferred

`Services.Game.Tests`' `MemoryProbe` reads four counters - native allocated, native reserved, mono
used, mono heap - and both corpus fixtures now report baseline / opened / peak / unloaded from it
(`BotCorpusTests` samples every tick, `CorpusLoadTimeTests` every frame of every wait). The split
between `native` and `heap` in that block is what settles the paragraph above in one run; nothing
below it should be acted on until it has.

Nothing has been changed on the simulation path yet, deliberately: §-1 already records three
hypotheses about this file's subject that were read off the shape of the code and falsified by
measurement, and this is the same trap one layer down.

---

## -1. Measured, 2026-08-26

`LoadingScreenService` now times every stage of every load and prints one line when the outermost
session closes; `Services.Game.Tests`' `CorpusLoadTimeTests` opens each corpus level through the real
composition and stops the moment it is up, and `Core.Tests`' `CorpusLoadCostTests` costs the three
managed passes on the real files without a scene at all.

**volcano opens in 19.2 s, not in more than 60.**

```
Reading 15803 ms | Validating 2233 ms | Resources 452 ms | Building 596 ms | total 19085 ms
[load] 'volcano' opened in 19,16 s (19341 objects)
```

| stage | volcano | share |
|---|---:|---:|
| Reading (deserialize) | 15.8 s | **83%** |
| Validating | 2.2 s | 12% |
| Resources (audio + images) | 0.45 s | 2% |
| Building (`LevelState`) | 0.60 s | 3% |

So **§6's open question is answered and the "30x, therefore superlinear" framing is dead.** Everything
is linear at 5-7x, and the total is what that predicts. The old > 60 s reading was the harness: the
setup waits were bounded in FRAMES then, which §0 already records as having declared volcano hung
while it was still reading its file. Nothing was ever superlinear, and §6.2's GC hypothesis needs no
amplifier to explain a number that is not there.

Off the real files, without a scene (min of three passes, `CorpusLoadCostTests`):

| level | MB | objects | deserialize | rules | graph | resident heap |
|---|---:|---:|---:|---:|---:|---:|
| smoke | 0.0 | 2 | 2 ms | 16 ms | 3 ms | 0.1 MB |
| weathergirl | 3.2 | 4,151 | 2,220 ms | 260 ms | 5 ms | 48.7 MB |
| volcano | 15.7 | 19,341 | **11,243 ms** | 1,645 ms | 34 ms | 137.3 MB |

**The 11.2 s here and the 15.8 s above are both honest, and the gap between them is warm-up.** The
first parse in a fresh process pays JIT and cold caches - 15.6 s on the very first pass of a run,
11.2 s once warm - and a player only ever pays the cold one. Quote whichever the question is about.

### Run-to-run noise on this path is ±20%, and it has now cost three hypotheses

The same build, same file, same machine, measured minutes apart: volcano's deserialize came back at
11,400 ms and again at 13,795 ms, and validation's own 1,548 / 2,224 ms moved 44% with no code
change at all. **Any single reading on this path is worthless.** `CorpusLoadCostTests` reports the
MINIMUM of three passes for exactly this reason - the fastest pass is the one that was interrupted
least, and it is the only one that is about the code.

### Falsified: the type tag on the READ side

`JsonConverterCustomType.ReadCustomType` ran `Enum.ToObject(typeof(TType), Convert.ToInt32(value))`
per tag - a reflective call that boxes twice - and replacing it with a built-once index table looked
like the obvious remaining candidate. Measured, min of three, on the real corpus: volcano **11,634 ms
with it against 11,243 ms without**, weathergirl 2,301 against 2,220. It is not a win; it is not even
distinguishable from noise, and what noise there is points the wrong way. **Reverted**, exactly as
`LOADING_HISTORY.md` §7 reverted the two before it. Do not spend a fourth session on a hypothesis
read off the shape of this code - profile it.

### Done

- **Validation is skipped on the playback path.** `LevelLoaderService.LoadLevel` now takes
  `LevelValidation.Skip`; the editor keeps `Report`. That is §7.2, and it is 2.2 s of volcano's 19.
- **`Resources` and `Building` are reported by `PlayerService.InitLevel` itself.** Both callers used
  to report `Building` AFTER `InitLevel` returned, so the whole main-thread build ran under a screen
  still saying `Resources` - which is the confusion `ILoadingProgress`' own header warns about, and
  is also why the two were not separately measurable.

### Still open, in order

1. **Deserialization, 15.8 s cold / 11.2 s warm - 83% of the load.** `LOADING_HISTORY.md` §7 puts
   79% of the objects tree in the converter layer and three hypotheses about which part of it are now
   falsified. The next step is a profiler on that call, not another reading of the source.
2. `RuleAnalyzer`'s `IsValidType` cache (§7.4), for the editor path where validation stays.

---

## 0. The observation

`Services.Game.Tests`' `BotCorpusTests` stages a real level folder into
`<persistentDataPath>/levels/__bot_<name>/`, loads the Game scene, calls `ScopeManager.Load("Game")`
and waits for `PlayerService.IsInitialized && IsStarted`.

| level | `level.json` | audio | Load("Game") → level started |
|---|---:|---:|---:|
| smoke (near-empty) | 1.9 KB | none | ~1 s |
| weathergirl | 3.4 MB | 8.0 MB ogg | ~2 s |
| **volcano** | **16.5 MB** | 9.5 MB ogg | **> 60 s; a 120 s budget was exceeded outright once** |

Once playing, volcano is fine: the bot's own `Build` averages 0.50 ms (max 5.62), rasterization
2.0 ms. **This is a one-time load cost, not a simulation cost.**

It also broke the test harness in an instructive way: the setup waits were bounded in FRAMES, and
`Time.captureDeltaTime` makes a frame cost whatever the machine takes - volcano burned 1200 frames in
six seconds and was declared hung while it was still reading its own file. They are bounded in real
seconds now (`BotCorpusTests.SetupSeconds`).

---

## 1. What is actually in the two levels

Parsed from the files, not inferred.

| metric | weathergirl | volcano | ratio |
|---|---:|---:|---:|
| `level.json` on disk | 3,377,740 B | 16,479,535 B | **4.88x** |
| `Game.Objects` subtree | 2.83 MB | 18.10 MB | 6.4x |
| objects | 4,151 | 19,341 | 4.66x |
| per-object keyframes, all tracks | 29,823 | 216,951 | **7.27x** |
| JSON container nodes (obj+arr) | 171,697 | 851,779 | 4.96x |
| JSON scalar leaves | 249,057 | 1,279,800 | 5.14x |
| `f_dur` / fps | 15,537 / 60 | 14,193 / 60 | 0.91x |
| max hierarchy depth | 5 | 13 (cap is 15) | - |
| event keyframes (camera + PP + player + events) | 183 | 1,746 | 9.5x |

volcano's keyframes by track: `clr` 61,590 · `rot` 56,306 · `pos` 55,701 · `size` 22,917 · `sca`
10,242 · `pivot` 4,063 · anchors 5,026 · text 1,106.

**Median object has 7 keyframes, p99 = 67, max 90** - many medium objects, not a few enormous tracks.
Object types: 14,271 shapes, 3,781 rects, 553 texts, 418 effects, 318 prefab placements.

Everything above is **linear at 5-7x**. Nothing in the content is superlinear.

---

## 2. The dominant cause: JSON deserialization through the converter stack

Already measured, in `LOADING_HISTORY.md` §6:

| | 3.2 MB level, 4,151 objects (i.e. weathergirl) | 13.8 MB level |
|---|---:|---:|
| `DeserializeEnvelope` | **2,779 ms** | **12,530 ms** |
| `SerializeEnvelope` | 2,796 ms | 9,627 ms |
| `GetPeakUsage` | - | 11 ms |
| `FontCharacterService` | - | 23 ms |

4.31x the bytes → 4.51x the time. **Linear.** volcano at 16.5 MB extrapolates to **~15 s**.

`LOADING_HISTORY.md` §7 pins where inside it: on the objects tree, ours is 1421 ms against 295 ms for
the same contract resolver with no converters - **the converter layer is 1126 ms of 1421, i.e. 79%**.
By elimination it is the per-value *dispatch* (`ConverterRouter` plus Newtonsoft's converter-invocation
path), not the type tag and not the nested `Serialize` entry; both of those were tried and measured at
zero.

**Verdict: a legitimate cost of a 16 MB level, carrying a defect-sized constant.** Nothing quadratic.

---

## 3. Second cause, never measured: the validation pass

`LevelLoaderService.cs:118` runs `ValidationFacade.Validate` - a **second full-graph managed pass**
over the same tree, on the thread pool.

- `RuleAnalyzer.AnalyzeRecursive` does `property.GetValue(target)` per ruled/walkable property
  (`RuleAnalyzer.cs:163`) - a boxing Mono reflection call - over 851,779 container nodes and ~1.28M
  leaves.
- `rule.IsValidType(property)` runs per rule per property **per instance**, uncached
  (`RuleAnalyzer.cs:170` → `BasePropertyRuleAttribute.cs:55`).
- Its own header states the design point is **~150k nodes**. volcano is 851k - **5.7x past it.**

**Nobody has ever timed it.** Linear in shape, ~5x in size.

volcano triggers no rule-issue storm: no numeric value in either file exceeds `ValueRules
.MaxFloatValue` (the largest |value| is 19342, an id), and `LogIssues` caps the console at 20 anyway.

The only consumer of the result on this path is `BHLogger` output. The editor needs validation; a
playback run does not.

---

## 4. Ruled out, with the numbers that rule them out

**Scope:** measured in the Editor, not in a device build, against the corpus levels `volcano` and
`weathergirl` at the revision this file was written. Each bullet carries its own numbers and the
call sites they came from; nothing here transfers to a phone or to a level of a different shape.

- **Pool / capacity allocation.** volcano asks for **fewer** effects than weathergirl (112 vs 153) and
  fewer texts (48 vs 25 - weathergirl asks 25, volcano 48; both trivial); instances 2.4x; shape
  entities 2,143 vs 1,268 (1.7x). `EnsureLevelCapacity` cannot be the cause.
  (`PlayerService.cs:180-209`, `ShapesProvider.cs:98-131`.)
- **`GetPeakUsage`.** O(n log n) sweep-line with two sorts (`LevelCapacityUtils.cs:126-145`), measured
  at 11 ms on the big level. It never walks frames × objects. Recomputing its sweep by hand reproduces
  the stored hints exactly (volcano 1726/1398/233/112/48/1, weathergirl 718/193/563/153/25/1), so the
  hints are accurate and the measured pass agrees with them.
- **Audio.** Both oggs are ~8-9.5 MB / ~240 s. `ResourceUtils.CreateAudioClipRequest` set
  `handler.compressed = true` unconditionally when this was measured, so there was **no**
  `DecompressOnLoad` PCM spike on this path.
  **THAT IS NO LONGER TRUE EVERYWHERE, so this bullet is scoped rather than general.** The load
  type is `AudioLoadPlanner`'s answer now: compressed for a GAME session on MOBILE, decoded
  everywhere else - because a compressed clip answers no `AudioClip.GetData` (no waveform) and
  seeks to the nearest packet (no accurate scrub), which took both away from the editor for a
  month. So an EDITOR load, and a desktop game load, pay the spike again: ~316 ms measured on an
  8.6 MB Vorbis here, 385 ms against 4 ms on a 4.2 MB MP3 on a device
  (`BUILTIN_LEVELS_HISTORY.md`). Re-measure before reusing this line; the mobile game path it was
  written about is unchanged.
- **`IdsGroup` build side.** `AddDefault` is `Intervals.Add` (O(1) append) plus one hash write
  (`IdsGroup.cs:24-28`); `RebuildObjects` is called **once**, after the whole sweep
  (`LevelStateBuilder.cs:306`); `NativeQuickIntervalTree.Build` is O(n log n) with balanced halves.
  The build side does **not** have the teardown's shape - that one was quadratic and is fixed
  (`Assets/Code/Core/Tests/IdsGroupTeardownTests.cs`).
- **`NativeListedHashMap`/`NativeFlattenedList` during load.** Every key in `AddDefault` is new, so it
  lands on `AddSubList`, which appends at the tail; `Data` is a `NativeList` with `ceilpow2` geometric
  growth. Amortized O(1).
- **`FrameSpanFitMath.TryResolve`.** Memoised, one shared cache per sweep
  (`LevelStateBuilder.cs:302`); depth ≤ 13 < `MaxObjectDepth` 15. Failure paths are uncached but
  bounded by depth².
- **Envelope/version reading.** `BaseNewtonsoftDataSerializer.ReadVersion` is a streaming pass that
  stops at `version`, which both files carry first. No `JObject` tree is materialized.
- **`PrefabMaterializer`.** Edit-time only; nothing runs it at load. The 318 placements are ordinary
  materialized objects by then.
- **`LevelGraphAnalyzer`.** O(n·depth); allocates one `HashSet` per object
  (`LevelGraphAnalyzer.cs:117`), which is GC noise rather than a complexity problem.

---

## 5. A real quadratic found on the way - but NOT on this path

`Assets/Code/Shared/Collections/NativeFlattenedList.cs:817-836`, `SetCapacityExact`: growing a
sub-list that is **not the last** memmoves the entire tail of `Data` **one element at a time in a C#
loop**, then walks every later `SubList` to fix its offset. O(Data.Length + SubLists.Length) per
growth.

Level load never hits it - every key is new, so every write is a tail append. **Every editor path that
appends a keyframe to an existing object does.** Worth fixing on its own merits; it is not this bug.

---

## 6. What could NOT be established - treat as unverified

**Everything read is linear at 5-7x, which predicts ~15-25 s for volcano, not > 60 s.** The remaining
factor was not found statically. Two things must be resolved before the "30x, therefore superlinear"
framing is trusted at all:

1. **The two measurements contradict each other.** `LOADING_HISTORY` measured **2,779 ms** to
   deserialize a 3.2 MB / 4,151-object level - that *is* weathergirl, and it alone exceeds the ~2 s the
   corpus test reports for weathergirl's **entire** window. Either the corpus timing is coarser than
   stated, or the `LOADING_HISTORY` run was in a different regime (deep profiler, cold, Editor busy).
   **Check this first.** If weathergirl's real window is ~6 s and volcano's is ~60 s, the ratio is 10x
   rather than 30x, and 10x against 5x of data is explainable by two linear passes plus GC.
2. **GC is the only plausible superlinear amplifier, and there is no measurement of it.** volcano's
   deserialized POCO graph is ~413k model objects plus ~439k `List<T>` and backing arrays ≈ **1.4M live
   managed objects**, against ~280k for weathergirl. The validation pass then boxes ~1.28M values on
   top. Unity's Boehm collector marks the whole live heap per collection, so the cost of the *second*
   pass grows with what the *first* left resident. Plausible; unproven.

Also unverified: whether `Time.captureDeltaTime` interacts with `Application.targetFrameRate`/vsync in
Editor PlayMode in a way that inflates the wall clock here.

---

## 7. Where to start

**Ranked, and the first one is not optional - every number below it is a guess without it.**

1. **Time the stages separately.** `LoadingStage.Reading` / `Validating` / `Resources` / `Building`
   already exist as report points. Put a stopwatch on each and print them for all three corpus levels.
   Then settle the contradiction in §6.1.
2. **Skip validation on the player path, or gate it by graph size.** A whole second full-graph
   reflective pass whose only consumer here is 20 lines of capped log output. Biggest single win
   available, and zero risk to the editor if it stays on there.
3. **Attack the converter dispatch.** §7 of `LOADING_HISTORY` already localised it to 79% of the
   objects tree and already falsified the two source-shaped hypotheses - start from a measurement of
   the dispatch itself.
4. **Cache `IsValidType` per (rule, `PropertyInfo`)** in `RuleAnalyzer`, if validation stays.

**Making the test tolerate it instead** is a separate axis: `BotCorpusTests.SetupSeconds` is 180 s and
that is already enough. Caching a parsed level across the fixture would break "the suite runs the REAL
composition", which is the whole point of it - only consider that after 1-3 fail to move the number.
