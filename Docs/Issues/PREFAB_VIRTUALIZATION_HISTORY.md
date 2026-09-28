# Prefab virtualization - history

> **Status:** built and shipped; recorded 2026-09-12. Closes `PRE_RELEASE_STRUCTURAL_ANALYSIS.md`
> section 4. **Verification outstanding:** `BotCorpusTests` has never been run against the re-saved
> corpus - PlayMode, `5_extreme`, ParrelSync clone - and the manual checks at the end are undone.
**Built.** This was `PRE_RELEASE_STRUCTURAL_ANALYSIS.md` §4, decided and now done: **placements no
longer write their materialized copies into the file; they are expanded at load instead.** Everything
the running game sees is unchanged - by the time a level plays, the same flat `GameLevel.Objects` map
exists as before. What changed is what reaches the disk and what the parser has to read back.

**JSON stays the default format, deliberately.** It is what makes a broken level fixable by hand and a
bug report readable, and that is worth more than the load time `Blob` would buy; anyone who wants the
binary saves their own level as `Blob`. That decision is what made this worth doing: the whole win
lands on the JSON path, and the file a person opens is no longer mostly duplicates.

---

## What it cost and what it bought

Five corpus levels (`TestLevels/BotCorpus`), measured on the same machine in one session, before and
after. **The file sizes are the point; the load times follow from them.**

| level | objects | of them copies | file before | after | gzip before | after |
|---|---:|---:|---:|---:|---:|---:|
| party | 5015 | 4193 (84%) | 2.52 MB | **0.61** | 0.10 | 0.05 |
| maze | 5776 | 4862 (84%) | 2.97 | **0.80** | 0.12 | 0.06 |
| weathergirl | 5068 | 3135 (62%) | 3.26 | **1.73** | 0.19 | 0.14 |
| quaternions | 8033 | 6343 (79%) | 5.97 | **1.95** | 0.16 | 0.07 |
| volcano | 16056 | 3285 (20%) | 13.88 | **12.14** | 0.54 | 0.46 |

Sizes are MiB throughout, as `CorpusLoadCostTests` prints them - `PRE_RELEASE_STRUCTURAL_ANALYSIS.md`
§4 quotes the same files in MB (10⁶), which is why its volcano reads 14.56 against this table's 13.88.

Volcano is the outlier in the other direction and always was: 14.5 MB of hand-placed content, of
which prefabs are a fifth. **Compression never absorbed this** - copies are not byte-identical (each
carries its own id and span offset) and deflate's window is 32 KB, so duplicates sat too far apart to
match. The gzip column moves with the raw one, as predicted.

**Where a load's time goes now** (`Core.Tests`' `CorpusLoadCostTests`, EditMode). `expand` is a new
stage and is timed as one, because it is one:

| level | JSON | parse before → after | expand | rules before → after | total before → after | resident |
|---|---:|---:|---:|---:|---:|---:|
| party | 2.5 → 0.6 MB | 399 → **94** ms | 22 ms | 154 → 142 | 560 → **264** ms | 17.0 → 5.0 MB |
| maze | 3.0 → 0.8 | 480 → **128** | 40 | 211 → 205 | 705 → **382** | 14.5 → 6.2 |
| weathergirl | 3.3 → 1.7 | 479 → **253** | 14 | 174 → 151 | 658 → **423** | 14.9 → 13.3 |
| quaternions | 6.0 → 1.9 | 1016 → **340** | 117 | 338 → 317 | 1363 → **786** | 45.8 → 15.2 |
| volcano | 13.9 → 12.1 | 2435 → **2148** | 23 | 1025 → 1070 | 3476 → **3256** | 82.1 → 92.2 |

Parse plus expand against parse alone: **3.4x on party, 2.9x on maze, 2.2x on quaternions, 1.8x on
weathergirl, 1.12x on volcano.** The design document had extrapolated maze at 499 → 90 ms and volcano
at 2461 → 2100; volcano landed where predicted and maze did not, and the difference is the `ids`
table, which the extrapolation had not costed. **Writing got cheaper by about the same factor** (maze
210 → 54 ms through the generated writer), which nothing had predicted and which matters more in
practice: a save is a thing an author waits for.

Rules and graph are untouched by design - they sweep the expanded level, i.e. the same graph as
before. The residual movement in that column is run-to-run noise on this machine.

For scale, and it is why this was never sold as a performance fix: the same test measures `Blob` at
**7.7-10.3x** faster than JSON at 0.34-0.41x the size. The binary format still beats anything here -
it is simply not the default, on purpose.

---

## What changed in the file

A placement (`PrefabObject`) already carried everything needed to rebuild its copies - `pfid` (which
template), `ids` (inner template id → outer level id, per copy) and `mod` (the per-instance
overrides), so the placement is written exactly as it always was and **the copies simply stopped
being written**.

**`ids` stays in the file.** It could be regenerated at load from the host id counter, but an outer id
is addressable from outside the placement: `OpLevelObjectParent` does not refuse reparenting an
ordinary object under a materialized copy, and such a reparent is itself recorded as a `Modification`
through `TryFindOwningPlacement`. Keeping the table costs **0.4-2.7% of the file** and removes the
whole class of "ids shifted between two loads". Nothing in the corpus parents an outsider into a copy
today (measured: zero on all five), but that is a property of the AfterBeat importer, not a rule of
the editor.

**Nothing else about the model changed.** `GameLevel.Objects` is still the flat map; the editor, every
operation, `LevelStateBuilder` and every job keep seeing ordinary objects and never learn that a
load-time step exists.

---

## Where the two halves live

`BH.SDK.Utils.PrefabVirtualizationUtils` - `Thin(Level)` before a write, `Expand(Level)` after a read,
plus `PrefabExpandReport`. **It is SDK code rather than a `PrefabMaterializer` sibling in `Core`**, and
that was the one structural decision taken before writing any of it: the SDK's own readers need a
complete level too (`gen_level_package` deserializes one, `ABLevelExporter` exports the materialized
copies), and the SDK is meant to run as a server DLL. `BH.Core.Utils.ObjectDepthUtils` moved down with
it for the same reason - the expander has to refuse the chains the editor refuses - leaving
`BH.Core.Utils.HierarchyMath` a forwarding facade.

| Direction | Where |
|---|---|
| Thin | `Core`'s `FileLoaderService.SerializePayload` - the choke point every envelope write funnels through, backups and level copies included |
| Thin | `LevelPackageWriter`, the one writer that never reaches it |
| Expand | `LevelLoaderService`, both read paths, between the deserializer and the validator |
| Expand | `LevelPackageGenerator`, both of its own reads |

**The edit-time materializer still mints every outer id**; the expander only reads them back out of
`placement.ObjectIds` and **reports rather than inventing one**. Ids are born at edit time, which is
what makes the table in the file authoritative.

**`Expand` writes by indexer rather than by `Add`**, and that one character is what lets a level saved
before this change still open: such a file holds its flat copies AND its table, so an `Add` would
throw or double them while an indexer overwrites them where they stand. No migration, no drop pass,
nothing Rule 11 would call a shim.

Four things that were silent before are reported now, through `PrefabExpandReport` →
`LevelLoaderService`'s console log → `EditorService`'s `editor_level_placements-incomplete`: a `pfid`
naming no template, a placement carrying no id table, one refused on depth, and a template object
missing from the table. An empty placement (`PrefabId.Null`) is a real authored state and is not a
finding.

---

## The one-frame bug this uncovered

**`PrefabMaterializer.ApplyPlacementFrameOffset` had been putting every materialized copy one frame
late since commit `bd95692c`**, the change that moved this file onto `FrameSpan`. It replaced a
correct `FrameUtils.ToGlobalFrame` pair with `Span.Shifted(placementStartFrame)` - and a local frame
is a FRAME, not an offset: the placement's own first frame is local `FrameRules.MinFrame`, so
composing two positions has to give the origin back exactly once (`ToGlobalFrame` = `start + local -
MinFrame`). Adding them outright counts it twice.

It went unnoticed for as long as the copies lived in the FILE, where an old span simply stayed put and
only a resync rewrote it. Virtualization recomputes every copy's span on every load, which turned a
dormant one-frame error into one that would apply to every level every time it opened - so it was
fixed on both sides rather than reproduced.

**The corpus is the evidence and it was split down the middle**: maze held 2521 copies written under
the correct formula and 2341 under the broken one, with **zero** matching neither. The same two
populations exist in all five levels. Re-saving normalised them (2197-5349 spans per level).

Both halves use `placementSpan.ToGlobalFrame(inner.Span.StartFrame)` now, and
`Core.Tests`' `PrefabExpandParityTests` is what keeps them from drifting apart again - it materializes
a level through the real `PrefabMaterializer`, thins it, expands it, and compares the whole `Level`.

---

## The validation baselines moved twice, and both moves were the corpus

`Docs/validation-baselines/*.txt` was regenerated twice while this was built, and the second
regeneration put every count back exactly where the first one had found it:

| level | before virtualization | re-saved corpus | re-imported corpus |
|---|---:|---:|---:|
| maze | 34622 | 39046 | 34622 |
| party | 29182 | 33041 | 29182 |
| weathergirl | 30239 | 34091 | 30239 |
| quaternions | 44373 | 51255 | 44373 |
| volcano | 89186 | 101336 | 89186 |

`ValidationParityTests` mutates every object of every scope and counts what the analyzer says, so the
number is a census: two findings per object, plus one per non-empty keyframe track. **Five levels
landing back on their pre-virtualization counts to the unit is the strongest statement this document
makes about the expander.** The fixture expands before it mutates, so the census now runs over
expanded copies where it used to run over materialized ones - and the two populations are identical.
That equality holds independently of the analyzer too: counting objects and non-empty tracks straight
out of the JSON and expanding the placements by hand reproduces all five numbers exactly.

**The middle column was a bad corpus, not a bad expander.** Those files were re-saved by the session
that built this, while the corpus still mixed data from several builds - the vintage problem
`NAMING.md` warns about, and the same one that left maze with 2521 copies written under the correct
span formula and 2341 under the broken one. Re-importing every level from its source removed it and
the counts fell back. The old files were overwritten both times, so the inflation itself can no longer
be dissected; what matters is that it does not survive a clean corpus.

**The digests differ in all three columns even where the counts match, and that means nothing**: an
expanded scope enumerates in a different dictionary order, so the report's `first 200 lines` block
starts somewhere else. What does matter is pinned by
`Analyze_OfEveryMutatedCorpusLevel_AgreesBetweenBothWalks` - the generated and the reflective walk
produce the same text, digest for digest, on all five levels.

---

## What this deliberately does not do

- **It does not make a level cheaper to play.** The same objects exist in `LevelState` and in every
  frame either way; per-frame cost and `FrameCapacities` are untouched.
- **It does not save memory at rest.** The expanded level is the same object graph in RAM as before -
  what dropped in the resident column is the parse's own garbage, not the level.
- **It does not change `Resync` or anything about editing.** A placement is still materialized while
  editing, and a template edit still rebuilds its copies through `Resync`.
- **It does not touch the default format.** JSON stays the default; `Blob` stays an author's choice.
- **It does not address the validation pass**, still 1070 ms and 68414 findings on volcano - now the
  largest single item in a heavy load. Validating templates once instead of every copy would cut it
  by the same proportion as the parse, and is a separate decision, because it means the rules stop
  seeing what plays. `LOADING_VOLCANO_HANDOFF.md` §7 carries it.

---

## Still open

- **`BotCorpusTests` has not been run against the re-saved corpus.** It is PlayMode, `5_extreme`, and
  belongs in a ParrelSync clone - read `Assets/Code/Services/Game/Tests/README.md` first. The bot runs
  are the one thing that can notice the normalised spans, since a frame is a frame to a bot.
- The manual checks below.

## Manual checks

Automated tests cannot answer these.

1. Place a prefab, save, reopen - the children are all there, in the right places, at the right frames.
2. Override a child (position, colour, layer), save, reopen - the override survives and nothing else moved.
3. Edit a template with placements already on the level, save, reopen - every placement shows the edit.
4. Open a saved `level.json` - a placement reads as one object with a template id, an id table and its
   overrides, and the file no longer contains hundreds of near-identical object blocks.
5. Open a level saved BEFORE this change - the copies are overwritten where they stand rather than
   doubled. Pinned by `PrefabVirtualizationTests`, but worth seeing once on a real file.
6. Import an Afterbeat `.vgd` with prefabs - the placements draw immediately, with no resync first.
7. Export a level as a package and re-import it - the placements survive the round trip.
