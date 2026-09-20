# AUTOSAVE_HISTORY

> **Status:** built and shipped, 2026-08-24. Kept for the rejected alternatives.

Design record for the editor's autosave, written 2026-08-24. It is the task `LOADING_HISTORY.md`
deferred in its section 8, and it rests on the save path that record describes — read section 6 of it
first, since the snapshot trick and the numbers behind it are what make a backup affordable at all.

## 0. Status — implemented 2026-08-24

Everything below shipped. The author's brief was three lines and every one of them is honoured
literally:

- the file goes to `<game folder>/backups/<level guid>/backup_level_<date + time>.<level's format>`,
- the on/off switch and the interval are the settings that already existed
  (`GameEditorSettings.Autosave` / `AutosaveRate`), and
- anything else the feature needed was to be a setting in the same group — it needed exactly one,
  `MaxAutosaveFiles`, which was already there too. **No new setting was added**, and
  `UserSettings`' model generation did not move.

One thing that was NOT in the brief and is a change: the `AutosaveRate` hint read
`Minutes between automatic copies` while the model's own doc comment read `Seconds between
autosaves`. The code is the record, so the hint was corrected to seconds in both locales; the
default stays 60.

## 1. What a backup is, and what it is not

Every decision here follows from one line: **a backup is not a save.**

- It is written to `backups/`, never into the level's own folder. A level folder is a portable
  document — zip it, send it, unzip it, play it — and a history hidden inside it would be copied,
  shared and deleted along with it. `FileNames.BackupsDirectory` carries that reasoning.
- It carries the **level alone**: no metadata, no audio, no images. Those are not what an edit
  breaks.
- **It outlives the level.** Deleting a level does not delete its backups, deliberately: the folder
  is named by the level's ID, and the case this feature exists for is the author's own file having
  gone wrong.
- **Nothing reads one back on its own.** Restoring is a copy and a rename — put the file in the
  level's folder as `level.json` (or `.blob`). That is the whole procedure, it is legible without any
  of this code, and it is what the editor's own restore does on the author's behalf (section 8). Both
  are the point of writing plain level files rather than an archive format of our own.
- The **format is the level's own**, so a bson level's backup is bson, and a restore stays a rename.

## 2. The clock runs only while there is something to save

`AutosaveService.Tick` accumulates `Time.unscaledDeltaTime` **only while the level is dirty**. An
author who leaves the editor open overnight writes nothing at all; one who moves a single object gets
a copy `AutosaveRate` seconds later.

The alternative — count always, skip the write when nothing changed — writes the same files, and was
rejected for a reason that only shows up in use: the delay between an edit and its copy would then
depend on where in the cycle the edit happened to land, anywhere from zero to a full interval. The
author cannot see the cycle, so they cannot predict the answer. This way the promise is one sentence.

**What marks it dirty is `OperationBuffer.BufferUpdated`** — the same signal the unsaved-changes
indicator is built on, so "the editor thinks there are unsaved edits" and "a backup is owed" cannot
disagree. An edit reaching the level without going through an operation is invisible here, and that
is a bug in the edit rather than a case to special-case.

The flag is cleared by `EditorService.LevelOpened` and `LevelSaved`, two new UniRx subjects that say
"the file on disk and the model in memory just agreed". `LevelOpened` has to be one of them and is
not an optimization: opening a level CLEARS the operation buffer, which raises `BufferUpdated` like
any other edit would, so without it every level would write a spurious backup a minute after opening.

## 3. It does not take the busy slot

Every entry point on `EditorService` takes `BusyGateService`'s single slot, and this one does not.
The difference is what it touches: a backup writes to `backups/`, never to the level's folder, so it
cannot collide with a save, and it changes nothing the author can see. Greying the toolbar for the
ten seconds a large level takes to serialize — unasked, on a timer — is precisely the interruption
the previous task's section 6 exists to avoid.

It only **waits** for the slot: while a load, a save or a delete is running the level is being
repointed underneath it, so the copy would be of nothing in particular. Neither that nor a write
already in flight resets the clock — the moment is still owed, it is only a bad moment, and the next
frame that is not busy takes it.

## 4. What it costs, and what it deliberately skips

The freeze is the snapshot and nothing else, exactly as a manual save's is
(`LOADING_HISTORY.md` section 6): **31 ms on this project's 3.2 MB level, 124 ms on its 13.8 MB
one**. Everything after it runs on the pool against a copy nothing else can reach.

Two things a manual save does are skipped:

- **The hint sweeps** (`LevelCapacityUtils.GetPeakUsage`, `FontCharacterService.Apply`, ~34 ms
  together on the large level). They are advisory, and a backup is read by a human deciding to
  restore it, never by the loader's fast path.
- **The metadata write.** See section 1.

The rotation is applied AFTER the write, so a failed write never costs an existing copy, and it is
best-effort: a file that will not delete is reported and left rather than being allowed to fail a
backup that has already succeeded.

At the shipped defaults (60 s, 25 files) a large level can therefore occupy 25 × 13.8 MB ≈ 345 MB of
backups. That is the author's own setting and the hint says what it does; nothing here second-guesses
it.

## 5. No cancellation token, on purpose

`AutosaveService.WriteAsync` passes none. A half-written backup is worse than a late one, and
cancelling `File.WriteAllBytesAsync` is exactly how a truncated file happens. What the call holds is
a snapshot nothing else can reach, so letting it finish after the editor closes costs one pool thread
and nothing else.

A failure never takes the session with it: a full disk, a read-only folder or a locked file are all
ordinary, the level in memory is fine, and the author gets one console line
(`editor_level_autosave-failed`) plus the exception in the log.

## 6. Naming, and why it is sortable

`backup_level_2026-08-24_18-05-03.json` — `LevelBackupService.TimestampFormat`, invariant culture,
second resolution.

**The ordinal sort of these names IS chronological order**, which is what both the rotation and the
newest-first listing rely on, rather than reading file timestamps: a copied or synced folder loses
those, and the name travels with the file.

Two backups inside one second are not the ordinary case — the timer counts in seconds at the least —
but "save now" beside a firing timer can produce one, so a `_2` suffix is appended rather than
overwriting. It sorts AFTER the bare name (`.` < `_` ordinally), so chronological order survives it.
The free-name check asks about **both** extensions, because `FileLoaderService.SaveEnvelope` removes
the other format's file under the same base name — a name free in one format and taken in the other
would have deleted a real backup on the way past.

## 7. Where it lives

| Piece | Where | Why there |
|---|---|---|
| `BackupsDirectory`, `BackupLevelFilePrefix` | SDK `FileNames` | Same table as every other on-disk name |
| `PathUtils.GetBackupsDirectoryInfo(...)` | `Core/Utils` | Beside the levels/resources folder resolvers |
| `LevelBackupService` | `Core/Services` | Writes files, needs `FileLoaderService`, engine-light |
| `AutosaveService` | `Services.GameEditor/Services` | Policy: the timer, the dirty flag, the snapshot |
| `LevelOpened` / `LevelSaved` | `EditorService` | The only thing that knows disk and model agree |

Both are registered in `EditorScope` rather than `RootScope`, for the same reason `EditorService` is:
only the editor writes a level, so only the editor can owe it a backup.

## 8. Restoring, added the same day

The manual procedure in section 1 still works and is still the ground truth; this is the same thing
with the file picking done for the author.

**Where.** Level Settings, the Dangerous Zone tab, beside Delete level - restoring is the other
operation that replaces the level's own file with something else. It opens `LevelBackupsView`, a
browser modal declared in `LevelSettingsScreen.uxml`.

**The list reads file NAMES and nothing else.** A level is seconds of deserialization and the folder
holds up to `MaxAutosaveFiles` of them; a preview would pay for every one to answer a question the
timestamp in the name already answers. Newest first, by the ordinal sort of the names (section 6).

**Two modals, one view.** Picking a row commits nothing - it opens a confirmation carrying that
file's name. The confirmation is a SIBLING element declared AFTER the browser, because sibling order
is draw order. The shared `DangerousActionView` could not serve here: it lives in
`EditorScreen.uxml`, which this whole screen covers, so it would have opened underneath - the same
trap `RawAddView` already records.

**Open Folder** sits beside Refresh, and is the escape hatch the modal deliberately does not grow
features for: copying a copy out to keep it, moving one somewhere else, deleting a batch by hand. It
is disabled for two separate real reasons - no native file browser on the platform at all
(`FileSystemService.IsSupported`), or a level that has never been backed up, whose folder does not
exist yet. The folder is **not** created on demand: an empty folder minted by a button press is a
worse answer than the button being unavailable.

**What restore does** is `EditorService.RestoreBackupAsync`: a file copy plus an ordinary reload,
under ONE busy slot. The slot has to cover both - between overwriting `level.*` and reading it back,
the level in memory and the level on disk are different documents, and a save landing in that window
would write the old one straight back over the restored file.

`LevelBackupService.RestoreBackup` does three things in an order that is the correctness:

1. **the chosen backup is read into memory first.** Step 2 rotates, and rotation can delete the very
   file being restored from - restore the oldest of `MaxAutosaveFiles` copies and the one step 2 adds
   pushes it out;
2. **what is being replaced is copied into the backups folder**, so a restore is itself undoable by
   restoring the copy it just made. This is the one operation here that destroys the author's own
   saved file, so it is the one that must leave a way back. A plain file copy, not a `SaveBackup` of
   the model: what is about to be lost is the FILE, which may differ from the model (unsaved edits)
   or be unreadable, which is the case a restore exists for;
3. **`level.*` is overwritten and the OTHER format's `level.*` removed** - the same "one (directory,
   base name) pair names exactly one file" rule `SaveEnvelope` enforces. Restoring a bson backup into
   a folder holding `level.json` would otherwise leave the json behind, and `PathUtils.FindDataFile`
   prefers it unconditionally, so the restore would look like it did nothing at all.

**A restore is a copy, never a load-and-save.** The bytes that reach `level.*` are the bytes that
were backed up, so nothing this project might change about serialization later can rewrite them on
the way in - and it costs a file copy instead of a full serialize.

**The metadata is untouched**, since a backup never carried any (section 1). The format is
re-resolved from disk by the reload, which is what makes restoring across formats correct with
nothing being told.

Afterwards all three surfaces close - both modals and the Level Settings screen - because every tab
behind them describes the level that has just been replaced.

## 9. Deliberately not done

- **No "back up now" command.** Every backup is the timer's. A manual one is a Save.
- **Backups are not pruned by AGE or by total size**, only by count — one number the author already
  had, against two they would have to reason about together.
- **Nothing backs up on exit.** The editor closing is not an edit, and the last one is at most
  `AutosaveRate` old.

## 10. Tests

`Core.Tests/LevelBackupServiceTests` — the path mapping (a backup lands under
`backups/<level id>/`, which is half of what makes it findable), the same-second collision keeping
both files, the rotation dropping the OLDEST rather than the newest, and both halves of a restore:
the level file ending up with the backup's own bytes while the file it replaced becomes a backup of
its own, and a cross-format restore removing the stale `level.json`. The backups folder is the real
one, with a fresh `LevelId` per fixture; the LEVEL folder is a temp one, since writing a level with
no metadata into the real `levels/` would put a broken entry in front of the level browser for as
long as the run lasts.

`AutosaveService` and `LevelBackupsView` are not covered: one is `Time`-driven and `GameData`-bound,
the other is a UI Toolkit view, the same reason `LevelRulesService` and `RawEditService` have none
either.

---

## 11. The unsaved-changes gate, 2026-09-02

The complaint that opened this was "autosave is not great", and what it turned out to be about was
not the timer at all: **operations that destroy unsaved work were saving it silently and carrying
on.** Autosave writes to `backups/` and nothing else, correctly (§1) — but five buttons wrote
`level.*` on the author's behalf without saying so, and two threw the edits away without asking.

### What each of the seven did

| Operation | Was | Is |
|---|---|---|
| Play (`EditorLevelView`) | `await Save()`, silently | asks, **two answers** |
| Quit to menu (`EditorSettingsView`) | `await Save()`, silently | asks, three answers |
| Quit to menu (`LevelSettingsView`) | `await Save()`, silently | asks, three answers |
| Level/metadata format (`LevelDangerousView`) | `SaveLevelAs`/`SaveMetaAs` wrote the unsaved model and left `IsDirty` **true** | asks first |
| Set password (`LevelDangerousView`) | `SetProtection` wrote the level | asks first |
| Restore a backup (`LevelBackupsView`) | edits lost silently; the confirm asks about the FILE | asks, after that confirm |
| Copy and open (`LevelDangerousView`) | edits lost silently — no guard, unlike the same feature in `EditorLevelsView` | asks |

### Three decisions

- **Save now means save and CARRY ON.** It returned `false` — save and stop — which reads as
  deliberate in a level browser ("I did not mean to leave this yet") and as a defect for Play and
  Quit, which are five of the seven. Word, Visual Studio and Photoshop all answer the same way.
- **Play offers no Discard**, and the reason is outside the modal: the trip back from Game re-reads
  the level from disk, so discarding would look like it worked and take the work at the RETURN. Two
  answers is the honest shape; the alternative was fixing the round trip, which is a bigger change
  to the one path a preview run already survives.
- **The modal moved to `EditorRoot.uxml`**, after all three screen instances. It lived inside
  `EditorSettingsScreen.uxml`, so only the two screens hosted there could ever ask it — a modal
  declared inside a sibling screen opens underneath the screen covering it (the trap
  `LevelBackupsView` §8 and `RawAddView` both already record). That file carried no stylesheet, so it
  gained a `Style.uss` import: a class resolves only inside a subtree a sheet is attached to.

### Two things fixed on the way

- **`OperationBuffer.ResetDirty()` moved into `EditorService.SaveInternal`.** It was called by
  `EditorView.OnSaveClicked` alone, so a save started anywhere else left `LevelDirtyService` saying
  clean while the operation graph still marked the node — two flags for one question, disagreeing.
- **The save button now wears the dirty flag** (`save--dirty`, `--color-warning`). `IsDirty` had
  existed since it was written with nothing drawing it, which is why the modal was the first time an
  author ever heard there was something to lose.

### Protection, and the two defects it fixed

A backup of a protected level is **protected**, under that level's own passphrase:
`SaveBackup` takes one and writes through `SaveEnvelopeProtected`, the capture reads it off
`LevelProtectionService` inside the frozen window like everything else the write needs, and the file
is `backup_level_<timestamp>.<format>.gpg`. It used to go through the plain path, so an author who
put a password on a level got the content that password was for accumulating beside it in the clear,
on a timer.

Two more things had to move for that to be true, and both were already broken without it:

- **`DeleteOtherLevelFormats` did not sweep the encrypted twins.** Restoring a backup over a
  protected level left `level.json.gpg` beside the `level.json` just written, and the loader
  consults the protected probe first — so the restore appeared to do nothing at all and went on
  asking for a passphrase. It now names FILES rather than extensions, exactly as
  `FileLoaderService.DeleteOtherFormats` does one layer up.
- **`BackUpCurrentLevelFile` could not see a protected level's own file.** It probed
  `FindDataFile` alone, and a protected level has no `level.json` — so the one operation here that
  destroys the author's saved file skipped the safety copy that makes it undoable, silently.

Restoring stays a byte copy, so an encrypted backup restores as `level.*.gpg` and a plain one as
`level.*`; the level ends up protected or not according to the bytes, which is the only answer that
cannot produce a file nobody can open. `Core.Tests`' `LevelBackupServiceTests` covers all four
(the encrypted write, the listing and free-name probe, the restore, and the restore over a protected
level).

## One snapshot and one serialization per autosave

**Added 2026-09-20.** `Docs/Plans/AUTOSAVE_SPIKE_PLAN.md` is the plan; this is what it measured and
what it left behind.

An autosave used to pay for the same state TWICE. `AutosaveService` took a `Level.Copy()` for the
backup and then called `EditorService.SaveQuietly`, which took a second one for the save, and each
half serialized that model independently. Measured in the Editor's own Mono by `Core.Tests`'
`SaveCostTests` over `TestLevels/BotCorpus` (min of three passes per stage):

| level | level.json | objects | `Copy()` | heap kept | `GetPeakUsage` | `FontCharacters` | serialize |
|---|---|---|---|---|---|---|---|
| party | 0.7 MB | 822 | 13 ms | 0.0 MB | 0 ms | 0 ms | 70 ms |
| maze | 0.9 MB | 914 | 18 ms | 0.8 MB | 0 ms | 0 ms | 88 ms |
| weathergirl | 1.8 MB | 1933 | 28 ms | 0.1 MB | 2 ms | 2 ms | 142 ms |
| quaternions | 2.1 MB | 1690 | 31 ms | 1.0 MB | 1 ms | 0 ms | 191 ms |
| volcano | 12.3 MB | 12771 | 121 ms | 12.1 MB | 8 ms | 16 ms | 931 ms |

So the frozen main-thread window was `2 x copy + both hint sweeps` — **265 ms on volcano, 37 ms on a
0.9 MB level** — beside ~2 x 931 ms of pool time allocating the payload twice. (The 9627 ms in
`LOADING_HISTORY.md` §6 predates the generated codecs; serialization is an order of magnitude cheaper
now, which is what moved the copy to the top of the bill.)

Four changes, in the order they matter:

- **One capture serves both halves.** `EditorService.TryCaptureSave(refreshHints)` is the frozen
  window on its own, returning a `SaveRequest` (snapshot, metadata, directory, both formats, the
  level's own passphrase); `SaveCaptured` is `SaveQuietly` taking one of those instead of the live
  level. `SaveQuietly` is gone — autosave was its only caller.
- **One serialization reaches both files.** `FileLoaderService` split into
  `SerializeEnvelopeBytes` + `WriteEnvelopeBytes`, so `backups/` and the level's own folder are
  written from the same payload. The ENCRYPTION is still per file: a passphrase binds the plaintext
  to the name it is written under, so a protected level and its backup differ in bytes.
- **An autosave skips the hint sweeps** (`refreshHints: false`). They are advisory, the next explicit
  save recomputes them, and a backup never read them at all.
- **The file-system tails moved onto the pool.** `DeleteOtherFormats` now runs inside the same
  `RunOnThreadPool` as the write it follows, and `LevelBackupService.Prune` in one of its own. Both
  used to resume on the main thread — four directory probes and deletes mid-frame, on a timer.

The frozen window an autosave now holds is ONE copy: 121 ms on volcano, 18 ms on maze. What that
does not do is make the copy itself cheaper, and it is what is left of this problem — a time-sliced
snapshot (copy N objects per frame, restart on `BufferUpdated`, blocking fallback) is the next design
and has no plan yet. Refilling a retained buffer with `Pull` is NOT that design and was measured
again the same day: see `LOADING_HISTORY.md`, "Two optimisations that were measured and rejected".

### Still not done

Everything in §9 stands. The defects found while reading this area and still left alone: the backup
write is not atomic; `AutosaveService._changed` is cleared BEFORE the write and not restored if it
fails; and rotation is still by count alone, which is ~345 MB per level at the defaults.
