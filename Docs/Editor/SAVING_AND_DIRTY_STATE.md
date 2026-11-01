# Saving, the dirty flag and autosave

**What an author sees is public: `DocsPublic/en/docs/2_editor/5_workflow/4_not-losing-work.md`** - that page is the source for behaviour, labels and defaults, and a change is not finished until it says so. This file keeps the internals.

What counts as unsaved, what the save button shows, and when the game writes without being asked.
Straddles `Services/` and `ViewsUnmanaged/`.

## `LevelDirtyService`

+ `UnsavedChangesGuard` + `ViewsUnmanaged/UnsavedChangesView` - **the one gate
  in front of everything that can lose unsaved work**, which is seven operations rather than the two
  it started as. `LevelDirtyService` answers "are there edits the file on disk does not have" off
  `OperationBuffer.BufferUpdated`, cleared by `EditorService.LevelOpened`/`LevelSaved` - the same
  three signals `AutosaveService` uses, deliberately NOT the same flag: autosave clears its own when
  it takes a SNAPSHOT, and a backup leaves the level exactly as unsaved as it was.
  - **The seven askers**: the level browser (`EditorLevelsView`, open and copy-and-open), the
    create-level screen (`EditorCreateLevelView`), **Play** (`EditorLevelView`), **Quit to the menu**
    (`EditorSettingsView` and `LevelSettingsView`), **restoring a backup** (`LevelBackupsView`), and
    the Dangerous Zone's **copy-and-open**, **file-format** and **password** buttons
    (`LevelDangerousView`). Five of those used to call `EditorService.Save()` on the author's behalf
    and carry on, and two threw the edits away without a word - so which button was pressed decided
    what became of the work. That is what the gate removes.
  - **Save means save and CARRY ON** (`ConfirmReplaceAsync` returns `true` after saving). It used to
    return `false` - "saved, now press it again" - which reads as deliberate for a level browser and
    as a bug for Play and Quit, and five of the seven are Play and Quit's shape. Discard is the red
    button (`btn-dangerous1`) and the only one that loses work.
  - **Play is the one kind with TWO answers** (`ConfirmPlayAsync` → `UnsavedChangesKind.Play`), and
    the reason is not in the modal: the trip back from Game re-reads the level FROM DISK, so a
    Discard there would look like it worked and take the work at the RETURN. Discard is hidden, not
    disabled, and the title and Save button say what is about to happen
    (`editor_unsaved-changes_title-play`/`_save-play`).
  - **The element lives at the top of `EditorRoot.uxml`, after all three screen instances**, and that
    move is what made five of the seven possible at all: it used to sit inside
    `EditorSettingsScreen.uxml`, so only the two screens hosted there could ask it - a modal declared
    inside a sibling screen opens UNDERNEATH the screen covering it, the same trap `LevelBackupsView`
    and `RawAddView` each record. `EditorRoot.uxml` therefore carries a `Style.uss` import of its own
    now; it had none, and a class only resolves inside a subtree a sheet is attached to. `EditorView`
    `AddChild`s the view, where `DangerousActionView` already is.
  - Its labels are filled through `LocalizedBinder` rather than bound in the `.uxml` - hence
    `runtime-text` on all four - and the title and Save button are **rebound per ask** (`Unbind` then
    `BindText`), so the kind-specific pair follows a language change like the other two.
  - Covered by `Tests/UnsavedChangesViewTests` (which answers are offered, what they are called, and
    every path out that is not a button press). The guard itself is out of EditMode's reach for
    `MultiSelectModeService`'s reason - it needs `EditorService`, i.e. the whole service graph.
- **`EditorService.WriteCaptured` (the tail of every save) is the only place
  `OperationBuffer.ResetDirty()` is called.** When that call sat in `EditorView.OnSaveClicked` and
  nowhere else, a save started from Quit, Play, a format change or the modal left `LevelDirtyService`
  saying clean while `OperationBuffer` still marked the node. One writer, one answer, whoever started
  the save.
- **The save button wears the dirty flag** (`EditorView`'s `save--dirty`, tinted `--color-warning` by
  `EditorStyle.uss`). `LevelDirtyService.IsDirty` existed with nothing drawing it, so the modal was the
  first time an author heard there was anything to lose. Pushed from `Changed` **and** read back on
  build, since the service outlives this view.

## `AutosaveService`

the editor's autosave, and it is POLICY only: the timer, the dirty flag and
  the snapshot. The files are `Core`'s `LevelBackupService`
  (`backups/<level id>/backup_level_<timestamp>.<the level's own format>`, outside the level's folder
  on purpose). Three things about it are decisions rather than defaults, all recorded in
  `Docs/Issues/AUTOSAVE_HISTORY.md`: the clock **only runs while the level is dirty** (so an idle
  editor writes nothing and the delay between an edit and its copy is one number rather than a range);
  dirtiness comes from `OperationBuffer.BufferUpdated`, the same signal the unsaved-changes indicator
  uses, cleared by `EditorService.LevelOpened`/`LevelSaved` (the first is not an optimization -
  opening a level clears the buffer, which raises `BufferUpdated` like any edit would); and it
  **does not take the busy slot**, unlike every `EditorService` entry point, because it writes
  somewhere a save cannot collide with and greying the toolbar on a timer is the interruption the
  save path was rewritten to avoid. It only waits for the slot, since a load or a delete is
  repointing the level underneath it. One autosave is ONE snapshot and ONE serialization, both taken
  here and handed to the save that follows (`EditorService.TryCaptureSave`/`SerializeCaptured`/
  `SaveCaptured`).

An autosave is a save AND a copy, reported as one line, and the order is the recovery story: the copy
goes first, so the backup holds the state BEFORE the save overwrote `level.*` - the file an author
reaches for when the save is what they regret. The backup goes to `backups/` and can collide with
nothing; the save writes the level's own folder like `Ctrl+S`, so `EditorService.SaveCaptured` takes
the busy slot for that half only. A slot the gate refused puts the debt back (`_changed = true`),
otherwise the edit would wait for the next edit instead of the next tick. `--autosave on|off`
overrides the setting for the process and never writes it back, so a debugging run cannot disarm
autosave for every session after it. Encryption stays per file (a passphrase binds the plaintext to
the name it is written under) and there is no cancellation token (cancelling the file write is how a
truncated backup happens).

## A save in flight

A running write disables only the write buttons, not the whole screen: `EditorService.SaveInternal`
snapshots the level first, so the ~10 s of serializing and writing touch nothing the author can reach.
The freeze is the snapshot alone, measured at 31 ms on a 3.2 MB level and 124 ms on a 13.8 MB one,
taken synchronously with nothing to press during it. Serializing the LIVE level instead would turn any concurrent edit
into `Collection was modified` or a torn file.

## Every write in the editor takes the busy slot

Stated in short in `Assets/Code/Services/GameEditor/AGENTS.md`; the full rules are here.

- **EVERY write in `Services.GameEditor` takes the busy slot, whether or not it goes through
  `EditorService`.** The service's own entry points always did; what did not were the paths a view
  does its own file IO from - `ShareView`'s archive export, `BaseLevelResourceView`'s reimport, the
  four `Level*View` exports into the device library, and `LevelMetadataView`'s logo pair. Each was a
  double-click away from two concurrent writes to one path, and the library exports additionally
  passed their own "does this file exist yet" check twice, filing the entry in the library list two
  times over. A row button inside a `ListView` is pooled and rebound, so for those the slot is the
  WHOLE guard - there is no fixed button for a `BusyButtonView` to grey.
- **A button wired to an `AsyncRunner` checks `IsBusy` in front of it too.** `CallAsync` cancels the
  run in flight BEFORE it invokes the body, so a gate sitting only inside the body lets a second
  press abandon a write already running and then refuse to replace it - strictly worse than refusing
  the press outright, and for the archive export it left a `.tar.gz` truncated by the `FileMode
  .Create` that had already opened it. `LevelDangerousView.DeleteLevel` is the shape.
- **A write that greys a button gets its availability THROUGH `BusyButtonView`, never beside it.**
  That wrapper takes an optional `available` predicate and exposes `Refresh()` for when the answer
  changes (`ShareView`'s run button, whose predicate is the destination's own check;
  `EditorCreateLevelView`'s Create). A screen calling `SetEnabled` itself alongside one is the bug
  that shape exists to remove: the two writers overwrote each other, so a panel refreshed mid-save
  re-enabled a greyed button and the release at the end of a write enabled one that was never usable
  on this platform. The level browser has no button at all - a level is opened by choosing a row -
  so `EditorLevelsView` disables the whole `ListView` instead.

## `EditorService`: the save path and the level lifecycle

`EditorService` is the level lifecycle - `LoadLevelAsync`/`CreateLevelAsync`/`Save`/`Delete` - plus
wiring `OperationBuffer`'s undo/redo events to force a player resimulate.

- **`Save` is the only place the level's advisory per-frame capacity hint is recomputed**
  (`LevelCapacityUtils.GetPeakUsage` → `Level.Hints.Limits`), and `Initialize` flips
  `LevelPlayer.RoutineCapacityGrowth` on for the editor's lifetime (objects are created live here, so
  outgrowing the per-frame buffers is routine rather than an emergency) - the same reset-on-Dispose
  shape as `EditorAudioMuteService`/`EditorPostProcessingService`. See `GamePlayer`'s `AGENTS.md`,
  "Frame capacities".
- **What the save-time validation costs and says**: it runs on the thread pool AFTER the file is on
  disk because it costs ~850 ms on the largest level here, and by then nothing waits on it. It reports
  through `UserLogger` - `WarnKey` on errors, `InfoKey` otherwise, a distinction worth anything only
  since eight rules stopped being Error. The rest of the rule is the validation bullet below.

- **A save writes a SNAPSHOT, not the live level.** Operations mutate `Level` in place on the main
  thread while `SerializeEnvelope` walks it on a pool thread (a `Collection was modified`, or a torn
  file), so the sequence is freeze, snapshot, thaw, serialize the snapshot: the author edits through
  the write, and the blocked window is the snapshot alone. Both halves scale linearly with the level
  (the numbers are in `Docs/Issues/AUTOSAVE_HISTORY.md`, "One snapshot and one serialization per
  autosave"). A save raises no loading screen - the level stays open and unchanged, so the busy slot and
  the spinner on the button that started it are the whole feedback.
- **The capture is a struct of VALUES** (`SaveRequest`), not a reference to `GameData`: a load, a
  delete or a format change repoints `GameData` underneath a write in flight, and the write must read
  the frozen answer to every question. The frozen half (`TryCaptureSave`) reads the LIVE level, so an
  `await` anywhere in it lets an edit land mid-snapshot.
- **The hint sweeps** (capacity, font characters) stay on the LIVE level inside the freeze: computing
  them on the snapshot would leave the model in memory disagreeing with the file just written (the Raw
  tab reads that model), and awaiting them would let an edit land between sweep and snapshot and write
  hints for a level that was never saved. An autosave skips them (`refreshHints: false`). The Auto
  verdicts come from `LevelState`, so the two shape pools split as `PlayerService.EnsureLevelCapacity`
  does.
- **A fresh copy per save.** Refilling a retained snapshot with `Pull` allocates 80-95 % of what
  `Copy` does and is no faster (`Docs/Issues/LOADING_HISTORY.md`), and a retained buffer would hold a
  second full level graph for the whole session.
- **A degraded level is backed up before it is overwritten**, from the FILE read back off disk rather
  than from the snapshot - the only copy still holding what this build could not understand. Best
  effort (a failing backup never refuses the save) but loud, since a silent failure leaves the author
  believing in a copy that does not exist.
- **Validation runs on an explicit save and on level creation, and nowhere else on this path.** The
  Rules tab is manual and nobody opens a tab to be told there is nothing to see. It validates the
  SNAPSHOT (the one copy nothing can edit under the walk), after the write and off the main thread,
  and it reports and never repairs - a save is the worst moment to change the thing being saved. It
  runs only when `GameEditor.Interface.LogRuleFindings` is on (off by default), checked BEFORE the walk
  rather than before the line it writes: the walk is thread-pool time for a report nobody would read,
  and the console row, the notification and its sound are three readers of one `UserLogger` entry.
  Both roots are analysed, as the Rules tab does, since two disagreeing counts are worse than none.
  Autosave and backup never reach it; level creation does, because a created level is usually an
  imported one and findings there are exactly what nobody would otherwise look for.
- **Opening a level reports on two lines.** `ReportSubstitutions` (another build wrote the file) and
  `ReportPlacements` (this build could not rebuild a prefab's content: a missing template, a placement
  without an id table, a chain too deep) are separate causes with separate fixes, and the second does
  NOT feed `DegradedSavePolicy` - it is authored data the editor can repair, not data the reader could
  not carry. Each is one line, not one per value.
- **A created level is saved before the author touches it.** For an import the folder holds a song
  and a cover and no `level.*`, which the loader reads as an invalid directory, so a crash or a scope
  switch would leave that half behind for the level browser to trip over. The save runs last (its hints
  read the built `LevelState`) and is the ungated half, since the creation already holds the slot.
- **Restore is a file operation followed by an ordinary load under ONE slot.** Between overwriting
  `level.*` and reading it back, memory and disk are different documents and a save landing there would
  write the old one back. The metadata is untouched (a backup carries the level alone) and the format
  is re-resolved from disk, which is what makes restoring a bson backup into a json level correct.
- **Protection (add, change, remove) and a format change are file operations**: the model in memory is
  already what is written, so no reload, resimulation or undo entry. Protection must also move the
  session's cached passphrase (or the next autosave writes a file nobody can open) and `MetaInfo`'s flag
  (or the save after writes the level back in the clear). Do not reopen the level "for consistency".
- **Cancel is offered only on the reading paths** (open, restore). The open level is disposed only
  once the new file has READ (`LoadLevelInternal`), so a file that will not open - missing, damaged,
  newer, a wrong passphrase - and a cancel during reading leave the open level open
  (`editor_level_load-cancelled-kept`); a cancel during building leaves no level open, a state the
  editor starts in. Create and Delete write files - stopping either halfway leaves a
  folder that is neither the old thing nor the new one - and Save raises no loading screen at all.
- **`HasOpenLevel` is the session's own answer** to "is a level open": nothing clears `MetaInfo` or
  `Level` on the way out of the editor, so both survive a scope switch and every "is this the open one"
  rule would answer yes for a level nothing loaded. It is seeded true only for the Play round trip.
  Leaving also ends Prefab Mode (`ResetActiveScope`): selection is a no-op while `ActivePrefabId` is
  set, which would hand the next session an editor that cannot select and says nothing about why.
- **Disposing a level releases the managed half too**: `GameData.Level` holds the whole SDK model, the
  largest managed allocation on a heavy level. The Editor to Game round trip skips this on purpose
  (`GameData.IsEditorRoundTrip`). Under low memory the editor drops only abandoned history branches
  (`OperationGraph.DropAbandonedBranches`) and logs it rather than announcing it.
- **`LevelOpened` / `LevelSaved` carry no level** - "the file on disk and the model in memory just
  agreed" is all a listener can act on. `LevelSaved`'s payload says whether the save announced itself,
  because an autosave fires the channel exactly as `Ctrl+S` does and a SOUND listener must tell them
  apart.
- **The length in metadata is a frame COUNT**, denormalised by every path that writes metadata
  (`EditorService.DenormaliseDuration`, shared with `LevelDurationSyncService`) because the level
  browser reads metadata only: it converts with `ToSecondsCount`, since `ToTime` answers the instant
  the last frame begins, one frame short.

## Metadata that follows an edit (`LevelDurationSyncService`, `LevelLogoService`)

- **`LevelDurationSyncService`** mirrors `Level.Settings` into `LevelMeta.LevelDuration` on every
  `OperationBuffer.BufferUpdated`, so the length metadata carries follows an EDIT rather than a save.
  Following the save alone, and into the COPY the save serializes, left the file right and everything
  reading memory wrong for the rest of the session, which the editor's own level list shows directly
  (`LevelsCache.Clear(metaInfo)` re-seeds itself from the open level's in-memory `MetaInfo`) and
  `LevelCopyService` writes into a brand new copy. `EditorService.DenormaliseDuration` is the one
  derivation both callers use; it is a frame COUNT, not a frame's time. Dirties nothing:
  metadata.json is written by the same Save that writes level.json.
- **`LevelLogoService`** sets, clears and reloads the open level's cover image. The credit record
  (`ResourceType.LevelLogo`) follows the file in one `GroupBuilder` with `OpMetaLevelLogo`: a new image
  gets a fresh hash-only record unless it holds that hash, clearing the cover drops it.

## The backups browser (`LevelBackupsView`)

`ViewsUnmanaged/LevelBackupsView`, opened from the Dangerous Zone tab beside Delete level. Three
things about it are decisions:

- **The list reads file NAMES only** - a level is seconds of deserialization, and the timestamp in
  the name is the question the author is asking.
- **The confirmation is a sibling element declared AFTER it** in `LevelSettingsScreen.uxml`, since
  sibling order is draw order and the shared `DangerousActionView` lives in `EditorScreen.uxml`, which
  this screen covers.
- **A row IS the button** rather than a label with one beside it, with `clickable` REPLACED per bind -
  rows are pooled, so an added callback would keep firing for the file the row used to hold.

Restoring itself is `EditorService.RestoreBackupAsync` - a file copy plus an ordinary reload under one
busy slot; see `Docs/Issues/AUTOSAVE_HISTORY.md` section 8 for why the three file steps happen in that
order.
