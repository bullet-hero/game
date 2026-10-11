# A level folder missing one of its two documents

## Goal

A level folder holding only `level.*` or only `metadata.*` is listed by every level browser: a
metadata-only level shows its full card and cannot be played, a level-only one shows a minimal card
and plays; the in-game editor opens either one after a confirmation that names what will be
recreated on disk, and writes the recreated document immediately.

## Context

Read first, in this order: `Docs/Architecture/FILE_IO.md` ("Level documents", "LevelLoaderService",
"Paths and what a folder means"), `Assets/Code/Core/Models/LevelMetaInfo.cs` (the `NewerFile` stub is
the pattern this plan copies), `LevelLoaderService.LoadMetaInfo`, `Services.Root`'s
`LevelsCache.RegisterLoad`, `Services.Shared`'s `LevelBrowserView.Bind`/`BindNewerFile`,
`Services.Menu`'s `LevelView`, `Services.GameEditor`'s `EditorLevelsView.LoadLevel` and
`EditorService` (`RestoreBackupAsync`, `LoadLevelInternal`, `CreateLevelAsync`, `SaveInternal`).

How it works today:

- A level is a folder with two documents: `level.*` (may be encrypted, `level.<fmt>.gpg`) and
  `metadata.*` (never encrypted). `<fmt>` is `json` or `blob`.
- **The scan lists a folder if and only if its metadata reads.** `DirectoryLevelSource` offers every
  subfolder; `LevelsCache.RegisterLoad` calls `LevelLoaderService.LoadMetaInfo`, and a result failing
  `IsValid()` (`Meta == null`) is dropped with the log line "Not a level (no readable metadata)". A
  missing metadata file and an unreadable one look the same: `FileLoaderService.LoadEnvelope` returns
  `default` for both. The level document is never required at scan time.
- So today: **level only** - not listed anywhere. **Metadata only** - listed with a full card;
  Play fails in `GameEntryPoint` ("The level could not be read", back to the boot scope), and the
  editor shows the toast `editor_protection_missing` AFTER `LoadLevelInternal` has already disposed
  whatever level was open.
- Identity is `LevelMeta.LevelId` and nothing else (`Level` carries no id). Statistics
  (`stats/<id>.json`), backups (`backups/<id>/`), the passphrase cache (`LevelProtectionService`),
  the Workshop `bhid` tag and the orphan sweep (`LevelCacheCleanupService`) all key off it. A new
  level's folder is named by its id (`PathUtils.GetLevelDirectoryInfo(LevelId)`), so for an ordinary
  folder the folder name IS the id. `new LevelMeta()` mints a FRESH id - never use it as is for a
  stub.
- `LevelsCache` keys entries by base location, and `Clear(metaInfo)` keeps exactly the entry passed
  (both browsers call it with `GameData.MetaInfo` before a rescan), so after a repair the open
  level's repaired info replaces the stub on the next rescan with no extra work.
- Every editor write takes the busy slot (`BusyGateService.TryEnter`), which is NOT reentrant. Any
  question to the author (passphrase, confirmation) is therefore asked by `EditorLevelsView` BEFORE
  `EditorService` takes the slot, exactly as `EnsurePassphrase` already is.
- `LevelOpened` clears the dirty flag and resets autosave, so a document recreated only in memory
  would never be written. `CreateLevelAsync` saves immediately for the same reason; the repair does too.

Decisions taken with the author. These are not open:

- **A damaged metadata file is treated as a missing one.** The repair moves it aside to
  `metadata.<fmt>.bak` (overwriting an older `.bak`) and writes a fresh one.
- **A missing level file is restored from the newest backup by default**
  (`LevelBackupService.GetBackups(levelId)[0]`); only a level with no backups gets an empty level.
- **A folder whose name is not a Guid and that has no metadata** lists with `LevelId.Null` (records
  no statistics - `GameStatisticsService` refuses an id that is not `IsEnabled()`), and the repair
  mints a fresh id for it.
- The editor asks through the shared `DangerousActionView.AskAsync` (its confirm button text is fixed
  in its markup; that is accepted).

Decisions taken in planning, with the reason each one holds:

- **The stub carries a NON-null placeholder `Meta`**, like `OfNewerFile`. About fifteen call sites
  read `info.Meta.*` behind `IsValid()` (the browser, `LevelFacts`, `LevelView`, delete, Discord
  presence, launch args); a null `Meta` on a valid entry would need a guard in each.
- **Two flags on `LevelMetaInfo`, not one enum**: `MetaMissing` (the `Meta` is a placeholder) and
  `LevelMissing` (no `level.*` and no `level.*.gpg` in the folder). A stub is only created when the
  level document exists, so the two are never both true. Both are runtime-only facts about FILES:
  no SDK model changes, so Rule 11 (bump + migrator) does not apply.
- **The stub's `LevelProtected` is probed honestly** (`PathUtils.IsLevelProtected`), or the passphrase
  prompt is skipped and the open answers `PassphraseRequired`.
- **The repair READS the level before writing metadata.** A level that turns out `Newer`, `Damaged`
  or behind a wrong passphrase must not leave a fresh `metadata.json` behind.
- **`EditorService.LoadLevelAsync` refuses a stub.** Only the repair entry point may open one;
  otherwise the next ordinary save (or the agent bridge's `level.open`) would write the placeholder
  over a damaged file with no `.bak`.
- **A read-only source** (Workshop, builtin, a player-added folder) is never repaired in place. A
  metadata-less level there goes through the existing copy offer, which already writes both
  documents from the stub (new id, "(copy)" name). A level-less one cannot be copied (there is
  nothing to read), so it is refused with a toast.
- **The repaired id must keep the passphrase.** When the repair mints a new id (non-Guid folder),
  the cached passphrase moves from the old id to the new one BEFORE the save, or
  `TryCaptureSave` reads no passphrase and writes a protected level in the clear.

## Files

Modified:

- `Assets/Code/Core/Models/LevelMetaInfo.cs`
- `Assets/Code/Core/Utils/PathUtils.cs`
- `Assets/Code/Core/Services/LevelLoaderService.cs`
- `Assets/Code/Services/Root/Services/LevelDeleteService.cs`
- `Assets/Code/Services/Shared/Levels/LevelBrowserView.cs`
- `Assets/Code/Services/Menu/Views/LevelView.cs`
- `Assets/UI Toolkit/UXML/Levels/LevelView.uxml`
- `Assets/Code/Services/GameEditor/Services/EditorService.cs`
- `Assets/Code/Services/GameEditor/ViewsUnmanaged/EditorLevelsView.cs`
- `Assets/Code/Core/Tests/PathUtilsTests.cs`
- `DocsPublic/game/en.yaml`, `DocsPublic/game/ru.yaml`, `DocsPublic/game/zh.yaml`
- `Assets/Addressables/Strings/*.asset` - only through the `localization-sync` skill's import
- `DocsPublic/en/docs/2_editor/2_resources/4_level-folder-and-backups.md` and its `ru` twin
- `DocsPublic/en/docs/1_game/2_playing-levels.md` and its `ru` twin
- `Docs/Architecture/FILE_IO.md`

Created:

- `Assets/Code/Core/Utils/LevelMetaRepair.cs`
- `Assets/Code/Core/Tests/LevelMetaInfoMissingTests.cs`
- `Assets/Code/Core/Tests/LevelMetaRepairTests.cs`
- `Assets/Code/Core/Tests/LoadMetaInfoMissingTests.cs`

No `.asmdef` is created or changed: every new file lands in an assembly that exists.

## Steps

### 1. `PathUtils.HasLevelDocument`

In `PathUtils.cs`, beside `IsLevelProtected`, add:

```csharp
/// <summary> Whether this folder holds a level document, plain or encrypted. False for no folder. </summary>
public static bool HasLevelDocument(DirectoryInfo levelDirectory) =>
    levelDirectory is { Exists: true }
    && (FindDataFile(levelDirectory, FileNames.LevelFileBaseName) != null
        || FindProtectedDataFile(levelDirectory, FileNames.LevelFileBaseName) != null);
```

Check: `PathUtilsTests` gains four cases (step 9).

### 2. `LevelMetaInfo`: two flags, one factory, one `With*`

In `LevelMetaInfo.cs`:

1. Add two `public readonly bool` fields with XML docs, after `NewerFile`:
   - `MetaMissing` - "The folder's metadata was missing or unreadable, so `Meta` is a placeholder
     (`OfMissingMeta`). Only the editor's repair may write it."
   - `LevelMissing` - "The folder holds no level document, plain or encrypted. Never true together
     with `MetaMissing`."
2. Extend the private all-fields constructor with `bool metaMissing, bool levelMissing` (last two
   parameters) and assign them. Every existing public constructor passes `false, false`.
3. Every `With*` method (`WithLevelFormat`, `WithMetaFormat`, `WithLevelProtection`,
   `WithModifiedUtc`, `WithLogo`) passes `MetaMissing, LevelMissing` through unchanged. `OfNewerFile`
   passes `false, false`.
4. Add `WithLevelMissing(bool levelMissing)` - same shape, only that flag changes. Used by step 3.
5. Add the factory:

```csharp
/// <summary> The stub listed for a folder that holds a level document and no readable metadata. </summary>
public static LevelMetaInfo OfMissingMeta(DirectoryInfo levelDirectory, bool levelProtected,
    DateTime modifiedUtc)
```

   Its body: `var meta = LevelMetaRepair.CreatePlaceholder(levelDirectory);` (step 4), then the
   private constructor with `levelFormat` and `metaFormat` `SerializationType.Json`, the given
   `levelProtected` and `modifiedUtc`, `newerFile: false`, `metaMissing: true`, `levelMissing: false`.
6. Add the one way out of the stub state:

```csharp
/// <summary> This info with a real metadata document in place of the placeholder. </summary>
public LevelMetaInfo WithRepairedMeta(LevelMeta meta, SerializationType metaFormat)
```

   It keeps every other field and sets `metaMissing: false`.
7. `Equals` and `GetHashCode` include both new fields (nest one more `HashCode.Combine`, as the
   existing code already does for `ModifiedUtc, NewerFile`).

Check: compiles; `LevelMetaInfoMissingTests` (step 9) pass.

### 3. `LevelLoaderService.LoadMetaInfo` produces the stub and the flag

In `LoadMetaInfo`, replace `if (meta == null) return default;` with:

```csharp
if (meta == null)
{
    // A level document with no readable metadata is LISTED as a stub (LevelMetaInfo.MetaMissing).
    if (!location.IsDirectory || !PathUtils.HasLevelDocument(location.Directory)) return default;

    BHLogger.LogWarning<LevelLoaderService>($"Level has no readable metadata: {location.Directory.Name}");
    return LevelMetaInfo.OfMissingMeta(location.Directory,
        PathUtils.IsLevelProtected(location.Directory), PathUtils.GetLevelModifiedUtc(location.Directory));
}
```

At the folder return (`if (location.IsDirectory) return new LevelMetaInfo(...)`), append
`.WithLevelMissing(!PathUtils.HasLevelDocument(location.Directory))` to the constructed value.
The URI branch (a shipped level) is untouched: it never sets either flag.

In `LoadLogo`, the early return stays as it is: a stub's placeholder `LevelLogo` points at whichever
cover file exists (step 4), so loading it is correct.

Check: `LoadMetaInfoMissingTests` (step 9) pass. `LevelsCache.RegisterLoad` needs no change: a stub
is valid, so it is cached and published like any level.

### 4. `LevelMetaRepair` (new, `Assets/Code/Core/Utils/`)

A static class in namespace `BH.Core.Utils`, no Unity types beyond what `PathUtils` already uses.
Three members:

1. `public static LevelMeta CreatePlaceholder(DirectoryInfo levelDirectory)` - what the stub carries
   AND what the repair writes:
   - `var meta = new LevelMeta();`
   - `meta.LevelId = Guid.TryParse(levelDirectory.Name, out var guid) ? new LevelId(guid) : LevelId.Null;`
     (never leave the constructor's fresh id: a rescan would mint another one every time)
   - `meta.LevelName = new StringValue(levelDirectory.Name);`
   - cover: walk `LevelLogoFile.FileNamesAll`; for the first name whose file exists in the folder,
     `meta.LevelLogo = new ResourceKey(ResourceUriType.LevelPath, name);`. None exists - leave the
     constructor's default.
2. `public static LevelMeta CreateRepaired(DirectoryInfo levelDirectory, LevelMeta placeholder)` -
   `placeholder.Copy()`, and if its `LevelId` is not `IsEnabled()`, `LevelId.NewId()`. (The repair
   passes the stub's own `Meta`, so a Guid folder keeps its id.)
3. `public static FileInfo MoveDamagedAside(DirectoryInfo levelDirectory)` - if
   `PathUtils.FindDataFile(levelDirectory, FileNames.MetadataFileBaseName)` finds a file, move it to
   the same full name plus `.bak` (delete an existing `.bak` of that name first) and return the new
   `FileInfo`; otherwise return null. A failed move throws - the caller (step 6) aborts the repair
   rather than overwrite the only copy.

`.bak` is safe from every existing sweep: `SweepTemporaries` matches only `*.tmp`, `FindDataFile`
probes exact extensions, `DeleteOtherFormats` deletes exact `metadata.<fmt>` names, and
`PathUtils.IsLevelDocument("metadata.json.bak")` is false.

Check: `LevelMetaRepairTests` (step 9) pass.

### 5. `LevelDeleteService`: no statistics or backups for an id that is not one

In `DeleteAsync`, guard the two id-keyed deletes:

```csharp
if (levelId.IsEnabled())
{
    if (deleteStatistics) await _statistics.DeleteLevelAsync(levelId);
    if (deleteBackups) await LevelBackupService.DeleteBackups(levelId);
}
```

Check: compiles. A stub with `LevelId.Null` deletes its folder and touches nothing under `stats/`
or `backups/`.

### 6. `EditorService`: refuse a stub, and the repair entry point

1. In `LoadLevelAsync`, before `TryEnter`:

```csharp
// A stub opens only through RepairLevelAsync: an ordinary save would write its placeholder.
if (info.MetaMissing || info.LevelMissing)
{
    LastLoadResult = ProtectedLoadResult.NotFound;
    _logger.WarnKey("editor_level_needs-repair");
    return;
}
```

2. Extract the tail of `CreateLevelAsync` (from `if (_playData.levelInitialized) DisposeLevel();` to
   the end) into a private `OpenInMemoryAndSave(LevelMetaInfo metaInfo, Level level, bool created,
   CancellationToken token)`: dispose, `_degraded.OnLevelCreated()`, `SetMeta`/`SetPlayerInfo
   (LevelPlayerInfo.Default)`/`SetLevel`, `InitLevel`, `HasOpenLevel = true`, `_levelCreated.OnNext`
   **only when `created`**, `_levelOpened.OnNext`, `_loading.Report(LoadingStage.Saving)`,
   `SaveInternal(token)`. `CreateLevelAsync` keeps its slot, its `LoadingStage.Creating` session and
   its directory/metaInfo construction, then calls it with `created: true`. Behaviour of
   `CreateLevelAsync` must not change.
3. Add the public entry point, in `RestoreBackupAsync`'s shape (one slot covers everything):

```csharp
/// <summary> Recreates the missing document of a listed stub on disk, opens the level and saves it.
/// `backup` is the level file to restore, or null for an empty level; unused when metadata is missing. </summary>
public async UniTask RepairLevelAsync(LevelMetaInfo info, FileInfo backup, CancellationToken token = new())
```

   Body:
   - `if (!_busy.TryEnter(out var slot)) return; using var _ = slot;`
   - `using var session = BeginCancellable(LoadingStage.Reading, token);`
   - **`info.MetaMissing`**:
     1. `await LoadLevelInternal(info, session.Token);` then `if (LastLoadResult != ProtectedLoadResult.Ok) return;`
        (nothing has been written; the existing result handling in the browser applies).
     2. `var meta = LevelMetaRepair.CreateRepaired(info.LevelDirectory, info.Meta);`
     3. If `!meta.LevelId.Equals(info.Meta.LevelId)` and `_protection.Has(info.Meta.LevelId)`:
        `_protection.Set(meta.LevelId, _protection.Get(info.Meta.LevelId));` then
        `_protection.Forget(info.Meta.LevelId);`. Read `LevelProtectionService` first to use its
        real member names and to zero any copied `char[]` the way `SetProtection` does.
     4. Move the damaged file aside: `LevelMetaRepair.MoveDamagedAside(info.LevelDirectory)` inside a
        `try`; on exception `BHLogger.LogError`, `_logger.ErrorKey("editor_level_repair-failed")`,
        and return (the level stays open, nothing was written).
     5. `_gameData.SetMeta(_gameData.MetaInfo.WithRepairedMeta(meta,
        _gameData.Settings.GameEditor.Serialization.LevelMode));`
     6. `_loading.Report(LoadingStage.Saving); await SaveInternal(token);`
        (outer `token`, as `RestoreBackupAsync` passes it: the write is not abandoned midway).
   - **`info.LevelMissing` with a backup**:
     1. `await _backups.RestoreBackup(backup, info.LevelDirectory, info.Meta.LevelId,
        _gameData.Settings.GameEditor.Savings.MaxAutosaveFiles, DateTime.Now, session.Token);`
        in the same `try/catch` as `RestoreBackupAsync` (`editor_level_backup-failed`, return).
     2. `var restored = info.WithLevelMissing(false).WithLevelProtection(backup.Name.EndsWith(FileNames.EncryptedExtension, StringComparison.Ordinal));`
     3. `await LoadLevelInternal(restored, token);` and return if not `Ok`. The restored file stays
        on disk either way: it is a real copy of the level, better than no file.
     4. No save: the level file is on disk and the metadata was never missing.
   - **`info.LevelMissing` without a backup**:
     1. `var (level, _) = new EmptyLevelGenerator().Create(new EmptyLevelGenerator.Parameters());`
        (check `GeneratedLevel`'s deconstruction against `EditorCreateLevelView.OnCreateLevel`, which
        does the same). The generated `LevelMeta` is discarded: the folder's own metadata stays.
     2. `var metaInfo = info.WithLevelMissing(false).WithLevelProtection(false)
        .WithLevelFormat(_gameData.Settings.GameEditor.Serialization.LevelMode);`
     3. `await OpenInMemoryAndSave(metaInfo, level, created: false, token);`
   - Last line of every successful branch: `_logger.InfoKey("editor_level_repaired");`.

Check: compiles; Rider/`mcp__ide__getDiagnostics` clean on the file. Grep the file afterwards for
`RepairLevelAsync` and `OpenInMemoryAndSave` - a `.cs` edit can be silently reverted by a Rider hook.

### 7. `EditorLevelsView`: the question, before the slot

1. Inject `DangerousActionView dangerousAction` and `UserLogger logger` through the constructor and
   keep the already-injected `ILocalizedText text` in a field. Do NOT `AddChild` the
   `DangerousActionView` - it is root-registered and app-wide (its own header says so).
2. In `LoadLevel`, after the `NewerThanThisBuild` check and BEFORE the `IsWritable` branch:

```csharp
// Nothing to read and nowhere to write: a read-only level with no level file has no way back.
if (info.LevelMissing && !_levelsExplorer.IsWritable(info))
{
    _logger.WarnKey("editor_level_missing-readonly");
    return;
}
```

   A read-only `MetaMissing` stub needs nothing here: `OfferCopy` copies it like any level.
3. After `if (!await _unsavedChanges.ConfirmReplaceAsync(token)) return;` and BEFORE
   `EnsurePassphrase`, branch out:

```csharp
if (info.MetaMissing || info.LevelMissing)
{
    await RepairAndOpen(info, token);
    return;
}
```

4. Add `private async UniTask RepairAndOpen(LevelMetaInfo info, CancellationToken token)`:
   - `FileInfo backup = null;` and if `info.LevelMissing`:
     `var backups = LevelBackupService.GetBackups(info.Meta.LevelId); if (backups.Count > 0) backup = backups[0];`
   - The message:
     - `MetaMissing` - `_text.Get("editor_level_repair-meta")`
     - `LevelMissing` with a backup - `_text.Get("editor_level_repair-level-backup", backup.Name)`
     - `LevelMissing` without - `_text.Get("editor_level_repair-level-empty")`
   - `if (!await _dangerousAction.AskAsync(message, token)) return;`
   - The passphrase:
     - `MetaMissing`: `if (!await EnsurePassphrase(info, token)) return;` (the stub's
       `LevelProtected` was probed in step 3).
     - `LevelMissing` with a backup whose name ends in `FileNames.EncryptedExtension`: the same
       prompt, forced. Add a `bool force` parameter to `EnsurePassphrase` that replaces its
       `if (!info.LevelProtected) return true;` check with `if (!info.LevelProtected && !force)`.
   - `await _editorService.RepairLevelAsync(info, backup, token);`
   - Then exactly the result handling `LoadLevel` already has after `LoadLevelAsync` (forget a wrong
     passphrase, `Newer` opens the update window, anything but `Ok` returns,
     `_manager.Hide<EditorSettingsView>()` on success). Factor it into one private method both call
     rather than copying it.

Check: compiles; grep the file for `RepairAndOpen`.

### 8. The game: card and preview

1. `LevelBrowserView`:
   - Add four key constants beside `NewerVersionKey`:
     `MetaMissingKey = "root_level-entry_meta-missing"`,
     `MetaMissingBadgeKey = "root_level-entry_meta-missing-badge"`,
     `LevelMissingKey = "root_level-entry_level-missing"`,
     `LevelMissingBadgeKey = "root_level-entry_level-missing-badge"`. Full literals: a key built by
     concatenation fails `LocalizationCoverageTests`.
   - At the end of `Bind` (after `ApplyProgress`, before the logo), when `info.MetaMissing` or
     `info.LevelMissing`: set the badge to the matching `*BadgeKey` text (`_text.GetOr(key,
     fallback)` with the English text from step 10 as the fallback), and in the List layout set the
     subtitle to the matching long text instead of the description. The title, search, filters and
     sort need nothing: the stub's name is the folder name and its duration is 0, which
     `FormatDuration` already answers with null.
2. `LevelView.uxml`: add one row directly after `ai-container`, same classes as it:

```xml
<ui:VisualElement name="missing-container" class="level-hero-row">
    <ui:Label text="" name="missing-line" class="text2 runtime-text level-ai-line"/>
</ui:VisualElement>
```

   Read `.claude/rules/ui-toolkit.md` first (it loads with the file). No new USS: the row reuses
   the AI line's look. **No `--` inside any XML comment** - it breaks the file silently.
3. `LevelView.cs`:
   - Query the two new elements beside `_aiLine`/`_aiContainer`.
   - In `ShowImpl`, after the AI line: text from `root_level-entry_meta-missing` /
     `root_level-entry_level-missing` (the same keys the card uses), container shown only when one
     applies.
   - `_play.SetEnabled(!_gameData.MetaInfo.LevelMissing);` in `ShowImpl`, and
     `_play.SetEnabled(true)` in `HideImpl` so a pooled screen never keeps a dead button.
   - In `StartPlay`, after the `NewerThanThisBuild` check: `if (_gameData.MetaInfo.LevelMissing)
     return;` - the guard for `--level x` with auto-play, which presses Play from code.
   - Clear `missing-line` in `HideImpl` with the others.

Check: compiles. `LevelsView.LoadLevel` needs no change: a metadata-only level opens the preview
with Play disabled, a level-only one plays (protected ones prompt in `LevelsView` as before).

### 9. Tests

Every test carries `[Author]` and its two `[Category]`s (`.claude/rules/tests.md` loads with the
files); `Core/Tests` already has its `Metadata.cs`.

- `LevelMetaInfoMissingTests` (sync, `[Test]`, the shape of `LevelMetaInfoNewerTests`):
  - `OfMissingMeta` on a Guid-named `DirectoryInfo` (need not exist): `MetaMissing`, `IsValid()`,
    `!LevelMissing`, `!NewerThanThisBuild`, `Meta.LevelId` equals the Guid.
  - On a non-Guid name: `Meta.LevelId` equals `LevelId.Null`.
  - Each of `WithLevelFormat`, `WithMetaFormat`, `WithLevelProtection`, `WithModifiedUtc`,
    `WithLogo(null, ResourceId.Null)` keeps `MetaMissing`; `WithLevelMissing(true)` then each of them
    keeps `LevelMissing`.
  - `WithRepairedMeta` clears `MetaMissing` and carries the given `Meta`.
  - Two infos differing only in `MetaMissing` are not `Equals`.
- `LevelMetaRepairTests` (temp folder under `Path.GetTempPath()`, deleted in `[TearDown]`):
  - `CreatePlaceholder` names the meta after the folder; picks `logo.jpg` when only it exists.
  - `CreateRepaired` keeps a Guid folder's id; on `LevelId.Null` mints an id that `IsEnabled()`.
  - `MoveDamagedAside` turns `metadata.json` into `metadata.json.bak`, overwrites an existing
    `.bak`, returns null and touches nothing when there is no metadata file.
- `LoadMetaInfoMissingTests` (`[UnityTest]` + `UniTask.ToCoroutine()`, the pattern of
  `FileLoaderServiceEnvelopeTests`; build the loader as
  `new LevelLoaderService(new FileLoaderService(new SerializationService()), null, null)` and call
  `LoadMetaInfo(LevelLocation.OfDirectory(dir), token, loadLogo: false)` - that path touches neither
  null). Write real documents with `FileLoaderService.SaveEnvelope`:
  - level only: `MetaMissing`, valid.
  - level + a `metadata.json` holding `not json`: `MetaMissing`, valid.
  - metadata only: `LevelMissing`, not `MetaMissing`.
  - `level.json.gpg` only (any bytes): `MetaMissing` and `LevelProtected`.
  - neither: `IsValid()` is false.
  - both: neither flag.
- `PathUtilsTests`: `HasLevelDocument` true for `level.json`, `level.blob`, `level.json.gpg`; false
  for a folder with only `metadata.json`; false for null.

### 10. Strings

Read `Assets/Addressables/CLAUDE.md` first, then use the `localization-sync` skill. Add the keys to
`DocsPublic/game/en.yaml`, `ru.yaml` and `zh.yaml` (alphabetical placement as the files already
are), then run the skill's Import. Texts (en / ru):

| Key | en | ru |
|---|---|---|
| `root_level-entry_meta-missing` | `Metadata is missing or damaged` | `Метаданные отсутствуют или повреждены` |
| `root_level-entry_meta-missing-badge` | `No metadata` | `Нет метаданных` |
| `root_level-entry_level-missing` | `The level file is missing, so it cannot be played` | `Файл уровня отсутствует, играть нельзя` |
| `root_level-entry_level-missing-badge` | `No level file` | `Нет файла уровня` |
| `editor_level_needs-repair` | `This level is missing a file. Open it from the level list to recreate it` | `У уровня не хватает файла. Откройте его из списка уровней, чтобы воссоздать` |
| `editor_level_missing-readonly` | `The level file is missing and this level cannot be written to` | `Файл уровня отсутствует, а этот уровень нельзя изменять` |
| `editor_level_repair-meta` | `The metadata of this level is missing or damaged. A new metadata file with the folder name and default settings will be written to disk. A damaged file is kept beside it with a .bak extension.` | `Метаданные уровня отсутствуют или повреждены. На диск будет записан новый файл метаданных с именем папки и настройками по умолчанию. Повреждённый файл останется рядом с расширением .bak.` |
| `editor_level_repair-level-backup` | `The level file is missing. The newest backup, {0}, will be restored to disk.` | `Файл уровня отсутствует. На диск будет восстановлена последняя резервная копия, {0}.` |
| `editor_level_repair-level-empty` | `The level file is missing and there are no backups. An empty level will be written to disk; the metadata is kept.` | `Файл уровня отсутствует, резервных копий нет. На диск будет записан пустой уровень, метаданные сохранятся.` |
| `editor_level_repair-failed` | `Could not move the damaged metadata aside. Nothing was written` | `Не удалось отложить повреждённые метаданные. Ничего не записано` |
| `editor_level_repaired` | `The missing file was recreated on disk` | `Недостающий файл воссоздан на диске` |

`zh`: translate in the register of the existing `root_level-entry_*` and `editor_level_*` entries,
unless the skill says a new `zh` entry may be left to the English fallback - then follow the skill.
No dash characters other than `-` in any of them (root Rule 3).

Check: `LocalizationCoverageTests` passes (it is in `Services.Shared.Tests`).

### 11. Docs

- `DocsPublic/en/docs/2_editor/2_resources/4_level-folder-and-backups.md` and the `ru` twin: a short
  section "When one of the two files is missing" stating the player-visible facts: such a folder is
  still listed; without `level.*` it cannot be played; without `metadata.*` it plays with the folder
  name; opening it in the editor asks first, then recreates the file - metadata with the folder name
  and default settings (a damaged one is kept as `.bak`), a level file from the newest backup or,
  with none, an empty level; a read-only level is copied instead. Read `DocsPublic/CLAUDE.md` before
  writing.
- `DocsPublic/en/docs/1_game/2_playing-levels.md` and the `ru` twin: one sentence that a level with
  no level file shows in the list but cannot be started.
- `Docs/Architecture/FILE_IO.md`, "LevelLoaderService": one paragraph - the scan lists a folder with
  a level document and no readable metadata as a stub (`LevelMetaInfo.MetaMissing`, id from the
  folder name or `LevelId.Null`), marks a metadata-only folder `LevelMissing`, and only
  `EditorService.RepairLevelAsync` may write a stub's placeholder.

## Verification

1. Compile: `refresh_unity`, wait for the domain reload to finish (polling `mcpforunity://editor/state`
   until `ready_for_tools`), then `read_console` for errors. An empty console with `total: 0` on the
   next test run means an assembly did not compile - `Library/Bee/tundra.log.json` has the errors.
2. **Pinpoint** (`Docs/TESTING.md`): `test_names` = `LevelMetaInfoMissingTests`,
   `LevelMetaRepairTests`, `LoadMetaInfoMissingTests`, `PathUtilsTests`, `LevelMetaInfoNewerTests`.
   All pass, and the total equals the number of tests in those fixtures (a total that did not move
   means a stale assembly ran).
3. **Pinpoint assemblies** for `Core.Tests`, `Services.Shared.Tests` (localization coverage) and
   `Shared.Tests` (`CommentLimitTests`). Report the actual numbers.
4. For the author, by hand, in Play mode (`Docs/TESTING.md` covers what the suite cannot):
   - In `persistentData/levels/`, copy an existing level folder three times and in the copies delete
     `metadata.json`, delete `level.json`, and replace `metadata.json`'s content with `xxx`.
   - Menu > Levels: all three are listed. The metadata-less ones show the folder name and the
     "No metadata" badge; the level-less one shows its full card and "No level file".
   - Open the level-less one: the preview shows the missing-file line and Play is disabled. Open a
     metadata-less one: Play starts the level.
   - Editor > open the metadata-less copy: the confirmation names the metadata; confirm - the level
     opens, `metadata.json` exists again, and in the damaged copy `metadata.json.bak` holds `xxx`.
   - Editor > open the level-less copy of a level that has autosave backups: the confirmation names
     the backup; confirm - `level.json` is back with that backup's content. Repeat on a copy whose
     id has no folder under `backups/`: an empty level is created and saved.
   - Cancel at any confirmation: nothing in the folder changes, and the previously open level is
     still open.

## Out of scope

- **The menu does not pass the cached passphrase to the game.** `GameEntryPoint` calls
  `LevelLoaderService.LoadLevel`, which passes `passphrase: null`, so a protected level started from
  the menu is likely refused as `PassphraseRequired` -> "The level could not be read". Found while
  planning, not verified at runtime; it affects every protected level, not only these. Separate fix.
- **A crash during `FileLoaderService.Commit`'s fallback** (delete, then move) leaves only the
  `.tmp`, which the next read's `SweepTemporaries` deletes. It is one way a folder loses a document;
  recovering the `.tmp` instead of deleting it is a separate change.
- **`EditorService.LoadLevelInternal` disposes the open level before learning the file is missing.**
  This plan keeps stubs away from that path; the ordering itself is not changed.
- Profile transfer (`ProfileLocalIndex` reads a metadata-less folder as `LevelId.Null` and never
  replaces it) and the agent bridge's `level.list` (it lists stubs like any entry; `level.open` is
  refused by step 6.1).
- Folders with neither document stay unlisted, as today.
- Shipped (builtin) levels: their index guarantees both documents, and no flag is ever set on them.

## Execution notes

Executed 2026-10-11. Deviations from the steps above, each small:

- `LevelMetaRepair.CreateRepaired` takes the placeholder alone - the folder argument was unused.
- The strings follow `Assets/Addressables/TEXT-STYLE.md` rather than the table in step 10: no full
  stop closing a line, no semicolon, `.bak` in the technical-name colour.
- DocsPublic is written in `zh` too (its rule 4: every language), and the card markers table of
  `1_game/2_playing-levels` gained the two badges.

Verified: Pinpoint 37/37; Pinpoint assemblies `Core.Tests` + `Services.Shared.Tests` +
`Shared.Tests` 2909/2909, and `Services.GameEditor.Tests` + `Services.Root.Tests` +
`Services.Menu.Tests` 1412/1412 (every category but `5_extreme`). The hand checks under
Verification are the author's.
