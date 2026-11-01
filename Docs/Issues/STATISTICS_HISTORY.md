# Statistics and progress - design record

> **Status:** built and shipped; recorded 2026-09-08. It closed a gap that had no code at all.

What a player has done, kept on disk. This is the record of the decisions behind it; the folder
`AGENTS.md`s carry what shipped.

## The gap this closed

The game had **no persistent statistics at all** - no code, no model, no file, not even dead code.
A run ended, the result window said Win or Lose, and closing it left nothing behind.

Two places in the project were already waiting for the data:

- `LevelMeta.LevelId` had been described in the SDK since it existed as *"Stable identity of the
  level, surviving renames and folder moves - what scores and progress attach to"*. The anchor was
  declared; nothing consumed it.
- `UXML/Game/GameResultScreen.uxml` carried a **fully authored and localized panel** - three
  sections, twelve `result-*-value` rows, all 23 keys already in `Strings.csv` - under a comment
  reading *"RESERVED, NOT IMPLEMENTED. Every value below is a dash and nothing writes it yet"*, plus
  a caption saying so to the player. The shape of the screen had been decided in advance; the
  numbers were missing.

## Decisions

| Question | Answer | Why |
|---|---|---|
| Where on disk | `<persistentDataPath>/stats/` | A sibling of `levels/` and `backups/`, for the reason backups are: a level folder is a portable document that gets zipped, shared and deleted, and progress must survive that. Progress travelling *with* a level would also arrive already won. |
| One file or many | `statistics.json` + one `<LevelId>.json` per level | The menu needs a handful to draw a list, the game needs one. A single document would be rewritten whole for every run of every level, putting the entire history at risk on each write. It also makes "how many levels have been played" answerable by listing a folder. |
| Where the models live | SDK, `Models/Statistics/` | Player data, same argument as `UserSettings`: longevity, migrations, and a future server or website reading it without Unity. |
| Records | One per `RunProfile` = (lives, speed, checkpoints, bot) | Three lives at half speed with a bot is not the same achievement as one life at double speed. A single "best" over all of them is meaningless in exactly the cases a player cares about. |
| Editor runs | Count, but never record | See below. |
| Write cadence | Time into the model every 1 s, disk every 30 s | Plus an immediate flush at the end of a run, on a screen swap and on quit. A crash costs at most thirty seconds, never a run. |

## What made the implementation non-obvious

### Three traps in the player lifecycle

None of them are visible from the outside, and each would have produced quietly wrong numbers.

1. **`LevelStopped` fires on a restart.** `Restart`, `RestartFrom` and `RestartFromCheckpoint` all
   call `Stop()` then `Resume()`, synchronously - so the stop and the next start arrive in the same
   frame. Anything inferring "the run ended, was the player alive?" would count a restart as a
   clear. The fix is a **close deferred by one frame**: a `LevelStarted` arriving first means it was
   a restart, a `Tick` arriving first means the run really ended. `PlayerService` needed no change.

2. **A death does not end a run.** With the default settings (`OpenMenuOnLose` is off) a death
   rewinds the level to its last checkpoint, `GameCycleService.Start()` hands the lives back, and
   play continues. So deaths are counted from `GameDeath` rather than derived from an ending;
   progress is a **maximum**, so a rewind cannot lower it; and the life count is **read** at the
   close rather than accumulated.

3. **An Editor→Game round trip never initializes the level**, so `LevelInitialized` and
   `LevelDisposed` do not fire. Nothing may hang off them: identity is read at `LevelStarted`, and
   the final close hangs off the collector's own `Dispose`.

A fourth, found while writing it: **`GameAlive` fires a second time inside one run**, because a
respawn calls `GameCycleService.Start()` while `IsAlive` is false. Subscribing to it would have
counted every respawn as a new attempt.

### An editor run counts but never records

A run launched from the editor plays a level that exists only in memory and differs from the file on
disk - its `LevelVersion` has not moved either. A record set on it is reproducible by nobody, not
even by the author after one undo. But an author testing a ten-second passage starts it hundreds of
times in an evening, and folding those into `Attempts` would make the level's clear rate meaningless
for everyone.

So an editor run counts towards attempts, deaths, hits and the difficulty histograms, and sets no
record, no best progress and no first clear. The editor's own numbers - time, saves, operations -
are the honest measure of that evening and are collected separately.

The menu background arena is excluded **structurally** rather than by a check: it runs in
`MenuScope`, and the collector exists only in `GameScope`.

### The histograms had to be able to go stale honestly

`DeathsByBucket` means "deaths at this fraction of the level". That claim silently becomes false the
moment the level changes length - every bucket then names a different moment of the music. So the
length the buckets were built against is stored beside them (`BucketFrameDuration`) and a change
clears both histograms. What this cannot catch is content **rearranged inside the same length**;
that is the known limit of the cheap version.

### Two format traps found by the tests

Both predate this work and affected existing data:

- **BSON read dates back as `DateTimeKind.Local`.** The instant survives (BSON stores milliseconds
  since the epoch) but the **ticks** are rewritten into the reading machine's timezone, and
  `DateTime.Equals` compares ticks. A round trip therefore failed anywhere but UTC+0. Fixed by
  setting `DateTimeKindHandling = Utc` on the reader - which also fixes `PermissionGrant`, the only
  other `DateTime` the format carried.
- **`MemberSerialization.OptIn` does not actually filter members here.** The contract resolver sets
  it after `CreateProperties` has already run, so a public member carrying neither `[JsonProperty]`
  nor `[JsonIgnore]` enters the format under its C# name and stays part of it. Existing models had
  been working around this with explicit `[JsonIgnore]`s without the cause being written down. Two
  tests now pin the exact key set of both roots.

A third, in the UI rather than the format: numbers were being formatted with `CurrentCulture`, so
the same build rendered `50.0%` or `50,0%` depending on the Windows region. `InvariantCulture`
throughout, matching what `PlayerSpeedOptionsView` already did.

### Why the store does not use `DebounceSave`

`FileLoaderService.DebounceSave` - what `settings.json` uses - holds **one process-wide**
`CancellationTokenSource` and cancels it before writing. That cancel reaches the token a *different*
caller's `File.WriteAllTextAsync` is already running under. With statistics writing every thirty
seconds, it would eventually truncate `settings.json` mid-write. Statistics write through
`SaveAtomic` with their own token instead (temp file plus `File.Replace`, since losing this file
loses the player's whole history).

The underlying defect in `DebounceSave` is untouched and deserves its own fix: two quick settings
edits can already abort each other's write.

### Store traps that have no symptom on screen

- **One file per level** (not one document): the menu needs a handful of levels and the game exactly
  one, so a single document would be read and rewritten whole for every run and put the whole history
  at risk per write; it also makes "which levels were ever played" a folder listing, which cleanup uses
  by reading NAMES only (a stem that is not a Guid belongs to something else and is left alone).
- **A prefetch copies the caller's ids before its first `await`.** The level browser hands the SAME
  `List` field on every scan-progress tick (clear, refill, fire and forget); enumerating it across a file
  read threw `Collection was modified` into a forgotten task (five levels scanned, four
  `UnobservedTaskException`s, nothing on screen). `IReadOnlyList<T>` only forbids the callee writing. An
  index loop would not throw but end early, silently dropping progress badges - loud beats quiet.
- **Writes are SKIPPED, not dropped, while game saves are suppressed**: dirty marks stay, and turning the
  mode off is what discards them (`DiscardPendingAsync`). A profile import suspends writes the same way for
  the length of its swap, or the 30 s flush (or `FlushBlocking` on quit) would write old numbers into the
  new folder.
- **Deleting a level's statistics must drop the cache too**: the file has a second copy in `_levels`, which
  answers the browser badge and which `FlushAsync` writes straight back, so deleting only the file looks
  like a silently failed delete 30 s later.
- **Time accounting:** screen totals do not add up to the app total by design (it is measured on its own);
  a loading screen is charged to loading, not to the screen underneath.

## Shape of the result

- **SDK** - `Models/Statistics/` (12 types), `Rules/StatisticsRules`, two `DataDomains`, one new
  dictionary converter. `Records` uses `DictionaryAsPairListConverter` rather than the key-from-value
  form, because the value deliberately carries none of the key's four numbers.
- **Pure core** - `Services.Shared/Statistics/`: `RunAccumulator`, `RunSnapshot`, `StatisticsMath`.
  Everything decidable lives here, because the service that drives it lives in `Services.Game`,
  whose only test assembly is the PlayMode bot corpus.
- **Persistence** - `Services.Root`: `StatisticsStore` (files) and `StatisticsService` (cadence,
  screen and device time, the one door screens submit through) - `Services/StatisticsStore.cs` +
  `Services/StatisticsService.cs`, split the way `LevelBackupService`
  and `AutosaveService` are: one owns FILES, the other owns WHEN. Root-lifetime for `ControlService`'s
  reason - three of the things measured (time in the app, time per screen, which control device is
  leading) are precisely what no single screen can measure about itself. `RootEntryPoint` reads the
  device-wide file after the settings and before the first screen, since the menu draws level cards
  with progress on them. **The flow of data is strictly upwards**: `Services.Root` cannot see
  `Services.Game` or `Services.GameEditor`, so the screens call `Submit*`; what goes back down is
  `ILevelProgressSource` (`Services.Shared`), which the level browser reads without naming the store
  at all - and which the EDITOR is simply never handed, so it opens no statistics file. The deletion
  half is in `Docs/Architecture/LEVEL_BROWSER.md` ("The root half").
- **Collection** - `Services.Game`'s `GameStatisticsService` (runs) and `Services.GameEditor`'s
  `EditorStatisticsService` (authoring).
- **UI** - the result panel filled at last, a badge on every level card **in the menu only**, a
  record block on the level screen that follows the selected launch options, and a Profile tab in
  Settings.

## Rules the code keeps one line of

- **A cleared run is 100% by statement, not by arithmetic.** What a run reached and what ENDED it are
  two facts; only the second is the promise on the result screen, so "cleared" beside "99.x%" cannot
  occur whatever a rounding or a clamp does to the frame the level stopped on.
- **`LevelProgressBadge` is the three numbers and one flag a card shows**, a value copied per card
  (a card is drawn for every level in a folder on every keystroke of the search field). Its "cleared
  without a bot" flag is derived from the records, because `Clears` is a plain counter that knows
  nothing of the run's conditions; it therefore inherits `StatisticsRules.MaxRecordProfiles` - a player
  who cleared a level unaided long ago and has since set records under many other profiles can lose the
  evidence. The failure is toward the bot mark, never away from a clear. The walk takes full progress to
  mean "reached the end" (a record carries no outcome), the same equality the result screen draws its
  100% from.
- **`RunSnapshot` is the one value the result screen and the store both read**, so they cannot
  disagree about the run. `BestFrame` is the FURTHEST frame reached: checkpoints rewind the playhead.
- **`StatisticsMath` tie-breaks a better run as**: further, then fewer hits, then more lives left, then
  earlier - inside one `RunProfile` only. The SDK's `BestRunOrder` (profile merge) uses the same order.
  `BucketOf` and progress measure ELAPSED frames, so both subtract the origin; a bucket is a slice of
  the length while progress is a position between two reachable frames, hence divisors one apart.
- **The histogram fold takes the accumulator, not the snapshot**: three collections travel one way,
  into the file, and arrays in the snapshot would make copying it allocate for data no screen reads.
- **Seconds are formatted in `StatisticsMath`** because three screens show the same number and an hour
  must not read as `75:12`; invariant culture, since the machine locale would give `50.0%` or `50,0%`.

## Known limits

- **Copying a level folder gives two levels one `LevelId`**, so they share a statistics file. That
  is the identifier's own contract rather than a defect here.
- **`LevelVersion` is not part of the record key**, so a record set before a level was reworked stays
  visible. The level screen shows the version beside it rather than hiding the discrepancy.
- **`DeathsByCheckpoint` is keyed by the checkpoint's frame**, so moving a checkpoint orphans its
  entry - the same price the level-global keyframe tracks already pay.
- **The atomic write is atomic, not durable.** `FileLoaderService.WriteAtomic` guarantees that no
  reader ever sees half a document - the rename either happened or it did not. It does not guarantee
  the bytes reached the drive, does not clean up or claim an orphaned `.tmp`, is unverified on
  Android and on removable storage, is not the path `settings.json` takes, and enforces its
  one-writer contract by convention only. Five numbered TODOs sit on that method with what each
  would take; none is a defect in what ships today, since statistics is the only caller and losing a
  session of it costs a player some numbers.
- **The browser prefetches one file per level.** Cheap today because a level never played has no
  file and answers with a single existence probe. If a folder of several hundred played levels ever
  makes it visible, the answer is a summary index - and only after measuring, since that introduces
  a second copy of the same state.
