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
  repointing the level underneath it.
