# Profile transfer: the whole player in one zip

The orchestrator is `ProfileTransferService` (`Services.Root/Services/ProfileTransfer/`), with
`ViewsUnmanaged/ProfileTransferView.cs`/`ProfileTransferWindowView.cs` on Settings > Other; the
format and the pure halves (layout, manifest, reader/writer, merge planner, `StatisticsMerge`) are
the SDK's `Services/Profile`. This file keeps the flow and the reasons behind its rules; the plan is
`Docs/Plans/PROFILE_TRANSFER_PLAN*.md`.

**The flow in short.** An import unpacks into `profile-backups/staging/`, refuses the whole archive
if any document is newer than this build, builds the final trees there, writes the ONE backup
(`profile-backups/profile-backup.zip`) and only then swaps by rename (`ProfileSwap`, journalled,
rolled back on failure and again at boot by `RootEntryPoint` BEFORE settings are read). Every file the
feature writes on the device lives under `profile-backups/` - never `temporaryCachePath`; the SAF
transport's own staged copies (`Specifics.Android`) are the one exception. **Settings are not
swapped**: they arrive through `GameData.PullSettings` and a save. **Statistics are suspended**
(`StatisticsStore.SuspendWrites`) across the swap and reloaded inside it. A merge asks a second,
risk-naming question between two loading sessions, since the loading screen draws above every modal.

## Why it exists

A device the game cannot follow a player to on its own: a reinstall on Android wipes
`persistentDataPath`, and an independent build and a store build of the same game cannot update each
other (different signing keys). A phone is the case it was built for; a PC gets it for free.

## Import

- **Nothing touches the profile until the very end.** Unpack into `profile-backups/staging/`, refuse
  the whole archive if any document is from a newer build (Rule 11), build the final trees there, write
  the one backup, then swap by rename. A failure before the swap leaves the profile as it was; a failure
  during it is rolled back, now or at the next boot.
- **Every document the game will read back is read during validation**, so a newer one refuses the
  archive whole instead of surfacing the first time the menu opens the level. The library is not read:
  its readers already skip a newer file and say so, which is the documented collection behaviour.
- **Settings are not swapped like a folder.** The game holds them live (sub-objects handed out by
  reference), so they arrive as `GameSavesFlow` writes them: `PullSettings` into the live instance, then a
  save. Controls and graphics stay local when the archive came from the other platform class (a phone's
  controls on a desktop are worse than none).
- **Import and restore are menu-only; export is not.** A running level or open editor holds level files
  and statistics open. Export only reads (and flushes statistics first). Statistics and settings follow
  `GameSavesFlow`: while saves are suppressed they cannot be imported, and while newer files sit on disk
  memory holds defaults, so exporting them would carry wrong numbers. Levels and the library are never
  gated.
- **A merge adds what is missing and keeps what is there.** Nothing in the library, an autosave or a
  report has a timestamp a merge could compare, so a path the profile already holds stays. A COLLECTION is
  one unit, never mixed file by file (half of two collections under one guid is a collection neither side
  had). A local level folder is described like a manifest entry; its id comes from `metadata.*`, and a
  level whose metadata is protected, damaged or newer answers `LevelId.Null`, which the planner treats as
  "matches nothing": kept, never replaced.

## The swap (`ProfileSwap`)

- **Renames alone.** Staging sits on the same volume as the live data, so each step is a
  `Directory.Move`/`File.Move`: it happened or it did not. `temporaryCachePath` is wrong for staging - on
  a desktop it is another drive, where a move silently becomes a copy.
- **A journal line is written BEFORE each step.** An exception rolls back in reverse on the spot; a
  process that died is rolled back by `RecoverIfInterrupted` at the next boot, BEFORE `settings.json` is
  read (it can be one of the paths in flight). A journal that reached its commit line is finished, not
  rolled back: only the stash is left to delete. The journal is plain text, not a model - it lives
  seconds and nothing else reads it.

## Export and cleanup

- **Cancellable while packing, and only then.** The archive is packed into staging and copied to the
  picked location once whole, so a cancel never leaves half a zip; on Android a write stream commits to
  the picked document when disposed, failed or not. The copy out is quick and not cancellable.
- **Clearing backups empties the whole `profile-backups/` folder**, the one place this feature writes. A
  half-done swap's journal cannot be lost this way: `RecoverIfInterrupted` consumes it at boot, and the
  busy slot keeps the clear from running under an import.
