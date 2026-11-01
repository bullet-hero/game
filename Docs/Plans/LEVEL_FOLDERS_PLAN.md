# Level folders: player-added read-only level sources

## Goal

On desktop, a player can add any folder of level folders as an extra, read-only level source from a
**Folders** window opened in the level browser (menu and editor alike), remove it again, and see its
levels listed under a chip of their own - persisted per device, never in `settings.json`.

## Context

Read first, in this order: `Assets/Code/Services/Shared/Levels/AGENTS.md` and the doc it points to,
`Docs/Architecture/LEVEL_BROWSER.md` ("Level sources", "The root half", "Search, order, bar"),
`Assets/Code/Core/Models/Levels/ILevelSource.cs`, `Assets/Code/Services/Root/Services/LevelsExplorer.cs`,
`RootScope.BuildLevelSources` (`Assets/Code/Services/Root/RootScope.cs`), and
`Assets/Code/Services/Shared/ViewsUnmanaged/LevelFiltersView.cs` (the window this plan copies the
shape of).

How sources work today:

- `Core`'s `ILevelSource` yields `LevelSourceEntry` values; `DirectoryLevelSource` is "a folder of
  level folders" and is exactly what a player-added folder is. Nothing new is needed at that level.
- `RootScope.BuildLevelSources` composes the list ONCE at boot (local, builtin, then whatever the
  `BuildSpec` adds) and registers it as `RegisterInstance<IReadOnlyList<ILevelSource>>`. Its comment
  says the list "never changes afterwards" - this plan makes that false, so the list moves into a
  mutable registry.
- `LevelsExplorer.Sources` is what both browser hosts read (a child scope resolving the list itself
  gets an EMPTY one - the comment in `RootScope` above the registration explains the trap). Hosts
  build the source chips once, in `InitializeImpl`, via `LevelBrowserView.Register(ids)`.
- A chip's label is the localization key `root_level-source_<id>`; a player's folder has no key, so
  its label is the folder's own name.
- `LevelsCache` keys a level by its resolved base path and the FIRST source to offer it wins, so a
  folder reached through two sources is listed once.
- `LevelWritability.Resolve` already does the right thing for a read-only source: the editor offers
  such a level as a COPY (`EditorLevelsView.OfferCopy`), exactly as it does for a builtin one, and
  Delete stays greyed because the source implements no `IReleasableLevelSource`.

Decisions taken with the author. These are not open:

- **Read-only.** A player folder is never written to: no save into it, no delete from it. Opening one
  of its levels in the editor goes through the existing copy offer.
- **Desktop only.** The Folders button exists only where `FileSystemService.CanUseRawPaths` is true.
  Android (SAF tree uris) is out of scope.
- **The window lives in the level browser**, not in Settings. One window, root-registered beside
  `LevelFiltersView`, opened by a button in `LevelBrowser.uxml` - so both hosts get it.

Decisions taken in planning, with the reason each one holds:

- **Stored in `PlayerPrefs`, not in `UserSettings` and not in an SDK model.** A path is a fact about
  THIS device: `settings.json` travels with a profile export (`ProfileTransferService`) and would
  carry `D:\Levels` onto a phone. `PlayerPrefs` is what `FileSystemService` already uses for its own
  per-device flag (`bh.storage.consent-shown`). It touches no model, so Rule 11 (bump + migrator)
  does not apply, and the SDK gains nothing (it is a future server DLL and has no business knowing a
  local path).
- **The registry lives in `Services.Shared/Levels/`**, not in `Services.Root`, because the Folders
  window is a `Services.Shared` view and must reach it; `Services.Shared` cannot see `Services.Root`.
  `RootScope` still composes the builtin half and hands it in.
- **Sources are a copy-on-write snapshot.** `LevelsExplorer.Fetch` awaits across sources; a folder
  removed mid-scan must not mutate the list being iterated.
- **A folder that is not there is KEPT**, shown as "Not found" in the window, and contributes no
  levels (`DirectoryLevelSource` with `createIfMissing: false` already treats absence as a non-event).
  A USB drive or a network share comes and goes; silently dropping the entry would lose the player's
  configuration.
- **The orphan cleanup refuses while any player folder is unreachable.** `LevelCacheCleanupService`
  treats every level it cannot see as an orphan; an unplugged drive would otherwise make its levels'
  statistics and backups deletable by the Settings > Other sweep. This is the same reasoning
  `LevelCacheOrphans` already applies to an empty scan.
- **`DirectoryLevelSource` stops throwing on an unreadable folder.** A player can pick a folder they
  have no permission to enumerate; today the exception would abort the WHOLE scan, every source
  included.

Must not break:

- the source chip rules in `Docs/Architecture/LEVEL_BROWSER.md`, "Search, order, bar" (every chip starts on, the last live chip refuses to
  switch off, muted ids pruned to the sources that exist);
- the source tint classes `browser-cell--source-<id>` for `builtin` and `workshop`;
- `LevelWritability` and its tests (`ILevelSource` is NOT changed);
- `TryOpenLaunchTarget` in both hosts;
- the Discord presence: `DiscordPresenceComposer` only names `workshop` and `builtin` as public, so a
  player folder is treated as private like `local`. No change there, and that is intended.

## Files

Created:

- `Assets/Code/Services/Shared/Levels/LevelFolder.cs` - `LevelFolder` (id + path) and
  `LevelFolderVerdict`.
- `Assets/Code/Services/Shared/Levels/LevelFolderRules.cs` - pure validation and path normalization.
- `Assets/Code/Services/Shared/Levels/ILevelFolderStore.cs` - the persistence seam.
- `Assets/Code/Services/Shared/Levels/PlayerPrefsLevelFolderStore.cs` - the device implementation.
- `Assets/Code/Services/Shared/Levels/LevelSourceRegistry.cs` - builtin sources + player folders,
  mutable, observable.
- `Assets/Code/Services/Shared/ViewsUnmanaged/LevelFoldersView.cs` - the window.
- `Assets/UI Toolkit/UXML/Root/LevelFoldersWindow.uxml`
- `Assets/UI Toolkit/UXML/Root/LevelFoldersStyle.uss`
- `Assets/Code/Services/Shared/Tests/LevelFolderRulesTests.cs`
- `Assets/Code/Services/Shared/Tests/LevelSourceRegistryTests.cs`

Modified:

- `Assets/Code/Core/Models/Levels/LevelSourceIds.cs`
- `Assets/Code/Core/Models/Levels/DirectoryLevelSource.cs`
- `Assets/Code/Services/Root/RootScope.cs`
- `Assets/Code/Services/Root/Services/LevelsExplorer.cs`
- `Assets/Code/Services/Root/Services/LevelCacheCleanupService.cs`
- `Assets/Code/Services/Root/ViewsUnmanaged/CacheCleanupView.cs`
- `Assets/Code/Services/Shared/Levels/LevelBrowserView.cs`
- `Assets/Code/Services/Menu/Views/LevelsView.cs`
- `Assets/Code/Services/GameEditor/ViewsUnmanaged/EditorLevelsView.cs`
- `Assets/UI Toolkit/UXML/Root.uxml`
- `Assets/UI Toolkit/UXML/Levels/LevelBrowser.uxml`
- `Assets/UI Toolkit/UXML/Levels/LevelBrowserStyle.uss`
- `Assets/UI Toolkit/USS/Style.uss` (two tokens)
- `DocsPublic/game/en.yaml`, `ru.yaml`, `zh.yaml`
- `DocsPublic/en/docs/1_game/2_playing-levels.md` and its `ru`/`zh` siblings
- `Docs/Architecture/LEVEL_FOLDERS.md` (new - the reasons the header comments do not carry, see
  `Docs/AgentRules/code-comments.md`)
- `Docs/Architecture/LEVEL_BROWSER.md`
- `Docs/Architecture/COMPOSITION.md`
- `Assets/Code/Services/Shared/Levels/AGENTS.md`
- `Assets/Code/Services/Shared/ViewsUnmanaged/AGENTS.md`

No `.asmdef` is created or changed: both test classes go into the existing
`Services.Shared.Tests` assembly.

## Steps

Work top to bottom. Every new `.cs` needs `refresh_unity` and a finished domain reload before
anything is run. A run reporting `total: 0` means read `Docs/TROUBLESHOOTING.md` first (new file not
joining its asmdef; compile errors live in `Library/Bee/tundra.log.json`). Every key literal in code
is a FULL literal - never a prefix concatenated at runtime (`LocalizationCoverageTests` checks the
grammar of literals and cannot see a concatenated key).

### 1. `Core`: the id prefix and a scan that survives an unreadable folder

**`LevelSourceIds.cs`** - add below `Builtin`:

```csharp
/// <summary> Prefix of every source the PLAYER added - a folder of levels picked in the level
/// browser's Folders window. The rest of the id is random, so it carries no localization key; the
/// browser labels such a chip with the folder's own name. </summary>
public const string FolderPrefix = "folder-";

/// <summary> Whether this id names a player-added folder. </summary>
public static bool IsFolder(string id) => id != null && id.StartsWith(FolderPrefix, StringComparison.Ordinal);

/// <summary> A fresh id for a player-added folder: the prefix plus eight lowercase hex digits, so
/// it stays one kebab-case segment like every other source id. </summary>
public static string NewFolderId() => FolderPrefix + Guid.NewGuid().ToString("N").Substring(0, 8);
```

Add `using System;`. Add one line to the header comment (the comment limits are
`Docs/AgentRules/code-comments.md`): player folders are the one kind of id this class does not name.
Why (an id is per device and random; its label is the folder name) goes to
`Docs/Architecture/LEVEL_FOLDERS.md` (step 12).

**`DirectoryLevelSource.cs`** - wrap the `foreach` over `_root.EnumerateDirectories()` in a
`try`/`catch` for `UnauthorizedAccessException`, `IOException` and
`System.Security.SecurityException` (three `catch` clauses or one `when` filter). On a catch, log
once with `BHLogger.LogWarning<DirectoryLevelSource>($"Cannot list levels in {_root.FullName}: {e.Message}")`
and return; whatever was already appended stays in `output`. Add one line to the header comment: a
folder the process cannot enumerate is a non-event, since a throw would end the walk of every source
after it.

Check: compiles. No test of its own (the throw needs real ACLs).

### 2. The pure model: `LevelFolder`, `LevelFolderVerdict`, `LevelFolderRules`

Namespace `BH.Services.Shared.Levels` for all of them. No Unity types except where stated.

**`LevelFolder.cs`**

```csharp
/// <summary> A folder of levels the player added on this device. </summary>
public readonly struct LevelFolder
{
    /// <summary> The source id, <see cref="LevelSourceIds.FolderPrefix"/> plus a random suffix. </summary>
    public readonly string Id;

    /// <summary> The normalized absolute path. </summary>
    public readonly string Path;

    public LevelFolder(string id, string path) { Id = id; Path = path; }

    /// <summary> What the chip and the window call it: the folder's own name, or the whole path for
    /// a drive root, which has no name. </summary>
    public string Label { get { var name = System.IO.Path.GetFileName(Path); return string.IsNullOrEmpty(name) ? Path : name; } }
}

/// <summary> Why a picked folder was or was not added. </summary>
public enum LevelFolderVerdict : byte
{
    Ok = 0,
    Invalid = 1,        // empty, not absolute, or the path could not be normalized
    TooMany = 2,        // LevelFolderRules.MaxFolders already reached
    Missing = 3,        // the folder does not exist
    GameFolder = 4,     // the game's own data or install folder, or inside one
    AlreadyAdded = 5,   // the same folder is in the list already
    IsALevel = 6,       // the folder IS a level (holds level.* or metadata.*), not a folder of them
}
```

Write the enum members' explanations as `/// <summary>` docs, not trailing comments, matching the
rest of the file (the trailing comments above are only for this plan).

**`LevelFolderRules.cs`** - `public static class LevelFolderRules`:

- `public const int MaxFolders = 16;` with a one-line summary: a cap so a scan stays bounded; no
  player keeps more.
- `public static bool PathsAreCaseSensitive => RuntimeInformation.IsOSPlatform(OSPlatform.Linux);`
  (`System.Runtime.InteropServices`). Windows and macOS compare paths case-insensitively.
- `public static string Normalize(string path)`:
  return `null` when `string.IsNullOrWhiteSpace(path)` or `!Path.IsPathRooted(path)` (a `content://`
  uri is not rooted, so it lands here too). Otherwise `Path.GetFullPath(path)` inside a `try` that
  returns `null` on `ArgumentException`, `NotSupportedException`, `PathTooLongException` or
  `SecurityException`. Then strip trailing `Path.DirectorySeparatorChar` /
  `Path.AltDirectorySeparatorChar`, but never shorter than `Path.GetPathRoot(full).Length` (so
  `C:\` stays `C:\` and `/` stays `/`).
- `public static bool IsSameOrInside(string child, string parent, bool caseSensitive)`: both already
  normalized. Equal under the comparison, or `child` starts with `parent` followed by a separator.
  Handle a `parent` that already ends with a separator (a root) by not appending a second one.
- `public static LevelFolderVerdict Validate(string candidate, IReadOnlyList<string> existing,
  IReadOnlyList<string> protectedRoots, bool caseSensitive, Func<string, bool> directoryExists,
  Func<string, bool> isLevelFolder, out string normalized)`:
  `existing` and `protectedRoots` are already normalized. Checks in exactly this order, returning the
  first that fails:
  1. `normalized = Normalize(candidate)`; null → `Invalid`.
  2. `existing.Count >= MaxFolders` → `TooMany`.
  3. `!directoryExists(normalized)` → `Missing`.
  4. any root in `protectedRoots` with `IsSameOrInside(normalized, root, caseSensitive)` → `GameFolder`.
  5. any entry in `existing` equal to `normalized` under the comparison → `AlreadyAdded`.
  6. `isLevelFolder(normalized)` → `IsALevel`.
  7. `Ok`.
- `public static bool IsLevelFolder(string path)` - the runtime answer for step 6: `true` when
  `PathUtils.FindDataFile(dir, FileNames.LevelFileBaseName)`,
  `PathUtils.FindDataFile(dir, FileNames.MetadataFileBaseName)` or
  `PathUtils.FindProtectedDataFile(dir, FileNames.LevelFileBaseName)` is non-null, with
  `dir = new DirectoryInfo(path)`. Use the same `using` for `FileNames` that `PathUtils.cs` uses.
- `public static IReadOnlyList<string> GameRoots()` - the runtime `protectedRoots`:
  `Normalize(Application.persistentDataPath)` and `Normalize(Application.dataPath)` (UnityEngine; the
  second covers the install's `StreamingAssets`, whose levels the builtin source already lists under
  a different key and would otherwise be listed twice). Skip a null.

Header comment above the class, at most 3 lines: the order of checks is fixed, and a folder
CONTAINING the game's data is allowed. The reasons go to `Docs/Architecture/LEVEL_FOLDERS.md`
(step 12): why `GameFolder` exists (duplicates under a key `LevelsCache` cannot dedup, and the
player's own folder already listed), why the order is fixed (the message must name the most basic
problem first), and why a containing folder is allowed (its children are scanned one level deep and
a non-level folder is skipped with one log line by `LevelsCache.RegisterLoad`).

**`LevelFolderRulesTests.cs`** (`Services/Shared/Tests/`) - follow `Docs/AgentRules/tests.md` (the three
attributes; `Metadata.cs` already exists in that folder). Use real temp directories under
`Path.Combine(Path.GetTempPath(), "bh-level-folders-" + Guid)`, created in `[SetUp]`, deleted in
`[TearDown]`, and `Directory.Exists` as `directoryExists`. Cases:

- `Normalize_TrimsTrailingSeparator_ButKeepsARoot`
- `Normalize_RelativePath_IsNull` and `Normalize_ContentUri_IsNull` (`"content://x/y"`)
- `Validate_EmptyOrRelative_IsInvalid`
- `Validate_AtTheCap_IsTooMany` (pass `MaxFolders` dummy strings as `existing`)
- `Validate_NonexistentFolder_IsMissing`
- `Validate_TheGameRootOrInsideIt_IsGameFolder` (protected root = the temp dir; candidate = it, and a
  subfolder of it)
- `Validate_SiblingWithACommonPrefix_IsNotInside` (`...\levels` vs `...\levels2` - the prefix trap)
- `Validate_SameFolderWithTrailingSeparator_IsAlreadyAdded`
- `Validate_CaseDiffers_IsAlreadyAdded_OnlyWhenCaseInsensitive` (two calls, `caseSensitive` false/true)
- `Validate_FolderHoldingAMetadataFile_IsALevel` (use the real `LevelFolderRules.IsLevelFolder` and
  write an empty `metadata.json` into the candidate)
- `Validate_OrdinaryFolder_IsOk_AndReturnsTheNormalizedPath`

Check: Pinpoint run of `LevelFolderRulesTests` passes.

### 3. Persistence: `ILevelFolderStore` and `PlayerPrefsLevelFolderStore`

**`ILevelFolderStore.cs`**

```csharp
/// <summary> Where the player's level folders are kept between sessions. </summary>
public interface ILevelFolderStore
{
    /// <summary> Every stored folder, in the order they were added. Never null. </summary>
    IReadOnlyList<LevelFolder> Load();

    /// <summary> Replaces what is stored. </summary>
    void Save(IReadOnlyList<LevelFolder> folders);
}
```

**`PlayerPrefsLevelFolderStore.cs`** - `public sealed class PlayerPrefsLevelFolderStore : ILevelFolderStore`.

- `private const string Key = "bh.levels.folders";` (the same dotted shape as
  `FileSystemService.ConsentShownKey`).
- Private nested `[Serializable] private sealed class Entry { public string id; public string path; }`
  and `[Serializable] private sealed class Document { public List<Entry> folders = new(); }`,
  serialized with `JsonUtility`.
- `Load`: `PlayerPrefs.GetString(Key, string.Empty)`; empty → empty list. `JsonUtility.FromJson`
  inside a `try` (`ArgumentException`) → on failure `BHLogger.LogWarning` once and return empty. Map
  entries to `LevelFolder` without validating - the registry validates.
- `Save`: build the `Document`, `PlayerPrefs.SetString(Key, JsonUtility.ToJson(doc))`,
  `PlayerPrefs.Save()`.

Header comment, one or two lines: per-device `PlayerPrefs`, and nothing about it is a format under
Rule 11. The per-device argument from Context goes to `Docs/Architecture/LEVEL_FOLDERS.md`.

### 4. `LevelSourceRegistry`

`Assets/Code/Services/Shared/Levels/LevelSourceRegistry.cs`,
`public sealed class LevelSourceRegistry : IDisposable`.

Constructor: `(IReadOnlyList<ILevelSource> builtIn, ILevelFolderStore store)`. Keeps both, then
loads: for every stored folder, keep it only when `LevelSourceIds.IsFolder(id)`,
`LevelFolderRules.Normalize(path)` is non-null, and neither its id nor its normalized path (under
`PathsAreCaseSensitive`) is already kept; stop at `MaxFolders`. Store the normalized path. **Missing
folders are kept.** If anything was dropped, `Save` the cleaned list back once. Then build the
snapshot.

Members:

- `private readonly Subject<Unit> _changed = new(); public IObservable<Unit> Changed => _changed;`
- `public IReadOnlyList<ILevelSource> Sources` - the snapshot: a NEW `ILevelSource[]` built on every
  change, the builtin sources first (their order unchanged), then one
  `new DirectoryLevelSource(folder.Id, new DirectoryInfo(folder.Path), isWritable: false, createIfMissing: false)`
  per folder in stored order. Never mutate an array once published.
- `public IReadOnlyList<LevelFolder> Folders` - same copy-on-write rule.
- `public string LabelOf(string sourceId)` - the folder's `Label` for a known folder id, else `null`.
- `public bool IsAvailable(in LevelFolder folder) => Directory.Exists(folder.Path);`
- `public bool HasUnavailableFolder` - any folder for which `IsAvailable` is false.
- `public LevelFolderVerdict TryAdd(string path, out LevelFolder added)`: runs
  `LevelFolderRules.Validate(path, <current normalized paths>, LevelFolderRules.GameRoots(),
  LevelFolderRules.PathsAreCaseSensitive, Directory.Exists, LevelFolderRules.IsLevelFolder, out var normalized)`.
  On `Ok`: new `LevelFolder(LevelSourceIds.NewFolderId(), normalized)` (regenerate the id while it
  collides with an existing one), append, `Save`, rebuild snapshot, `_changed.OnNext(Unit.Default)`.
  Otherwise `added = default` and nothing changes.
- `public bool Remove(string id)` - unknown id → `false`, no event. Otherwise remove, `Save`,
  rebuild, raise `Changed`.
- `Dispose` - `_changed.OnCompleted(); _changed.Dispose();`

For testability, give the class a second, `internal` constructor that also takes the three injected
functions `Validate` needs at runtime (`protectedRoots`, `directoryExists`, `isLevelFolder`) and have
the public one forward the runtime answers. `Assets/Code/Services/Shared/AssemblyInfo.cs` already
carries `InternalsVisibleTo("Services.Shared.Tests")`, so the tests reach it as is.

Header comment, at most 3 lines: the list is copy-on-write, and ORDER is the browser's order - the
game's own sources first. The reasons go to `Docs/Architecture/LEVEL_FOLDERS.md`: why a registry
rather than the boot-time list (the list now changes while the game runs), why copy-on-write (a scan
awaits across sources), why it lives in `Services.Shared` (the window must reach it).

**`LevelSourceRegistryTests.cs`** - with an in-memory `FakeStore : ILevelFolderStore` (records every
`Save`) and real temp directories as in step 2. Cases:

- `Sources_BuiltInFirst_ThenFoldersInAddOrder`
- `TryAdd_Ok_SavesAndRaisesChangedOnce`
- `TryAdd_Refused_ChangesNothing_AndRaisesNothing` (a missing path)
- `Remove_Known_SavesAndRaisesChanged`; `Remove_Unknown_ReturnsFalse_AndRaisesNothing`
- `Sources_IsASnapshot_AnOldReferenceDoesNotChange` (hold `Sources`, add a folder, the held list
  has the old count)
- `FolderSource_IsReadOnly` (`IsWritable == false`)
- `Load_DropsBadIdsAndDuplicates_AndSavesTheCleanedList`
- `Load_KeepsAMissingFolder_AndReportsItUnavailable`
- `LabelOf_FolderIdIsTheFolderName_BuiltInIsNull`
- `NewFolderId_IsOneKebabSegment` (matches `^[a-z0-9]+(-[a-z0-9]+)*$` and `IsFolder`)

Check: Pinpoint run of both new test classes passes.

### 5. Composition: `RootScope` and `LevelsExplorer`

**`RootScope.cs`**, at the registration currently on the `RegisterInstance<IReadOnlyList<ILevelSource>>`
lines: replace that registration with

```csharp
builder.Register<LevelSourceRegistry>(Lifetime.Singleton)
    .WithParameter<IReadOnlyList<ILevelSource>>(BuildLevelSources(gameData.Settings.General, buildSpec))
    .WithParameter<ILevelFolderStore>(new PlayerPrefsLevelFolderStore())
    .AsSelf();
```

`Register` rather than `RegisterInstance`, so the container disposes it. Rewrite the comment block
above it into at most 3 lines: the child-scope `IReadOnlyList<T>` trap (why nothing resolves the list
directly - `WithParameter` is typed and resolves nothing from the container), and that the game's
own sources are decided at boot while the player's folders are added and removed through the
registry. Update the comment above
`BuildLevelSources` ("composed once at boot") to say it composes the BUILT-IN half.

In `ConfigureSharedUI`, beside `LevelFiltersView`:

```csharp
builder.RegisterViewUnmanaged<LevelFoldersView>(root, "level-folders-view");
```

with a one-line comment: the Folders window, root-registered for the Filters window's reasons.

**`LevelsExplorer.cs`**:

- Constructor `(LevelsCache levelsCache, LevelSourceRegistry registry)`; field `_registry`; drop
  `_sources`.
- `Sources => _registry.Sources`.
- `Writable`, `IsWritable`, `ReleasableSourceOf` read `_registry.Sources` once into a local and use
  that.
- `Fetch`: first line `var sources = _registry.Sources;` and loop over the local. Comment: the
  snapshot is what makes a folder removed mid-scan harmless.
- Update the comment above `Sources` (it now forwards the registry, and the reason it is published -
  hosts filter by what was walked - still holds).

Check: compiles; Pinpoint assemblies run of `Services.Root.Tests` and `Services.Shared.Tests` passes
with the same totals as before plus the new tests.

### 6. The orphan sweep refuses while a player folder is unreachable

**`LevelCacheCleanupService.cs`**:

- Add `public enum CacheCleanupRefusal : byte { None = 0, EmptyScan = 1, FolderUnavailable = 2 }`
  with `/// <summary>` docs.
- `CacheCleanupPlan`: replace the `Refused` field with `public readonly CacheCleanupRefusal Refusal;`
  plus `public bool Refused => Refusal != CacheCleanupRefusal.None;`; constructor's last parameter
  becomes `CacheCleanupRefusal refusal`. Update the three existing constructions (`None` for the two
  whole-store kinds and the success path, `EmptyScan` for the `LevelCacheOrphans` refusal).
- Inject `LevelSourceRegistry`. In `PlanAsync`, for the two orphan kinds, BEFORE `Fetch`:
  `if (_registry.HasUnavailableFolder) return new CacheCleanupPlan(kind, null, 0, CacheCleanupRefusal.FolderUnavailable);`
- Extend the class header's second paragraph by two sentences: an unreachable player folder hides its
  levels from the scan, so their statistics and backups would read as orphans; refusing until it is
  back or removed from the list is the same rule as the empty scan.

**`CacheCleanupView.cs`**: add `private const string RefusedFolderKey = "settings_other_cache-refused-folder";`
and at the `if (plan.Refused)` branch write
`_text.Get(plan.Refusal == CacheCleanupRefusal.FolderUnavailable ? RefusedFolderKey : RefusedKey)`.

### 7. The browser: sources that change, labels that are not keys, the Folders button

**`LevelBrowser.uxml`** - in `browser-filters`, directly after the `browser-filters-open` button and
before `browser-sources`, add:

```xml
<!-- The player's own level folders (LevelFoldersView). Desktop only: the host hides it where a
     picked folder is not a path. Its tooltip is written from C#, so it carries no binding. -->
<ui:Button name="browser-folders-open" class="btn-icon1 browser-folders-open" style="background-image: url(&quot;project://database/Assets/Art/Sprites/Vector/Folder.svg?fileID=7388822144124034973&amp;guid=GUID&amp;type=3#Folder&quot;);"/>
```

Replace `GUID` with the `guid:` from `Assets/Art/Sprites/Vector/Folder.svg.meta`. The `fileID`
`7388822144124034973` is what the neighbouring `Restart.svg`/`Clear.svg` references use; if the
icon reads back null in Play mode, force-reimport `Folder.svg` (memory: a fresh icon reference reads
null until the `.svg` itself is reimported). Do NOT write a `--` inside the comment. Patch by hand,
not by regex (the `&quot;` trap in `Docs/AgentRules/ui-toolkit.md`).

**`LevelBrowserStyle.uss`** - give `.browser-folders-open` the same size rules `.browser-refresh` has
(copy its rule block, change the selector). After the `workshop` tint rules add the folder tint:

```css
.browser .search-cell.browser-cell--source-folder {
    background-color: var(--color-background-source-folder);
}

.browser .search-cell.browser-cell--source-folder:hover {
    background-color: var(--color-background-source-folder-hovered);
}
```

and extend the comment above the tint block: a player folder takes a warm cast, one class for all of
them since their ids are random.

**`Style.uss`** - after the two `--color-background-source-workshop*` tokens:

```css
--color-background-source-folder: rgb(36, 33, 28);
--color-background-source-folder-hovered: rgb(48, 44, 37);
```

and extend the comment above the source tokens with "or a folder the player added (a warm cast)".

**`LevelBrowserView.cs`**:

- Constants: `private const string FolderCellClass = "browser-cell--source-folder";`,
  `private const string FoldersTooltipKey = "root_level-browser_folders";`.
- Fields: `private readonly Button _foldersButton;` (`root.Q<Button>("browser-folders-open")`),
  `private readonly LevelFoldersView _folders;`, `private Func<string, string> _labelOf;`.
- Constructor: add a `LevelFoldersView folders` parameter directly after `LevelFiltersView filters`,
  stored in `_folders`.
- `Register` becomes `Register(IReadOnlyList<string> sourceIds, Func<string, string> labelOf)`: stores
  `labelOf`, and wires `_foldersButton` - when `_folders == null || !_folders.IsAvailable`, set
  `_foldersButton.style.display = DisplayStyle.None`; otherwise subscribe its `ClickEvent` to
  `_folders.Open()` and set `_foldersButton.tooltip = _text.Get(FoldersTooltipKey)`.
- New `public void SetSources(IReadOnlyList<string> sourceIds)` - calls `BuildSourceChips(sourceIds)`
  then `RefreshRequested?.Invoke()`. `Register` keeps calling `BuildSourceChips` directly as today.
- New private `string SourceLabel(string id) => _labelOf?.Invoke(id) ?? _text.GetOr(SourceKeyPrefix + id, id);`
  and use it in the three places that build a source label today: the chip text in
  `BuildSourceChips`, `OnLanguageChanged`'s loop, and `DescribeSource`. In `OnLanguageChanged` also
  rewrite `_foldersButton.tooltip` when it is shown.
- `ApplySourceClass`: after the loop, `cell.EnableInClassList(FolderCellClass, LevelSourceIds.IsFolder(id));`
- `CloseMenu`: also `_folders?.Close();` (the window belongs to the panel and must not outlive the
  screen, the same reason the Filters window is closed there).

### 8. The Folders window

**`LevelFoldersWindow.uxml`** (`Assets/UI Toolkit/UXML/Root/`) - copy the skeleton of
`LevelFiltersWindow.uxml`: same three `Style` imports but `LevelFoldersStyle.uss` instead of
`LevelFiltersStyle.uss`; root `level-folders-view` with classes `safe-area-bleed nav-layer`, the same
inline absolute/backdrop/`display: none` style. Inside `window` (`background bg1 level-folders-window`):

- `ui:Label name="level-folders-title"` - `text1 runtime-text level-folders-title`
- `ui:Label name="level-folders-description"` - `text2 runtime-text level-folders-description`
- `ui:ScrollView name="level-folders-list"` - `scrollview1 level-folders-list` (rows are built in C#)
- `ui:Label name="level-folders-empty"` - `text2 runtime-text level-folders-empty`
- `ui:Label name="level-folders-message"` - `text2 runtime-text level-folders-message`, `display: none`
- footer `level-folders-footer` with `ui:Button name="level-folders-add"`
  (`btn1 runtime-text nav-first level-folders-footer-btn`) and `ui:Button name="level-folders-done"`
  (`btn1 runtime-text level-folders-footer-btn`)
- the shared close cross, copied verbatim from `LevelFiltersWindow.uxml`.

Every visible text is `runtime-text` with no binding, as in the Filters window. Placeholder English
text in the markup is fine.

**`LevelFoldersStyle.uss`** - copy `.level-filters-window`, `.portrait .level-filters-window`,
`.level-filters-title` and the footer rules from `LevelFiltersStyle.uss` under the `level-folders-`
names, except the window's `height`, which becomes `auto` with `max-height: 88%` (a short list should
not stretch the card). Add:

- `.level-folders-list` - `flex-grow: 1; flex-shrink: 1; min-height: 0;`
- `.level-folders-row` - row direction, `align-items: center`, a gap, `border-radius: var(--radius-small)`,
  `padding: 8px`
- `.level-folders-row-text` - column, `flex-grow: 1; flex-shrink: 1; min-width: 0;`
- `.level-folders-row-name` / `.level-folders-row-path` - the path is `-unity-text-overflow-position: start`
  with `text-overflow: ellipsis; overflow: hidden; white-space: nowrap;` so a long path keeps its end
- `.level-folders-row--missing .level-folders-row-name` - `opacity: 0.5`
- `.level-folders-description`, `.level-folders-empty`, `.level-folders-message` - margins only

No literal colour and no literal radius: tokens only (`Docs/AgentRules/ui-toolkit.md`).

**`Root.uxml`** - add the `ui:Template name="LevelFoldersWindow"` line after `LevelFiltersWindow`'s
and an `ui:Instance template="LevelFoldersWindow" name="level-folders-container"` right after the
`level-filters-container` instance, with the same attributes and a one-line comment (both browsers
open it, same reason as the Filters window).

**`LevelFoldersView.cs`** (`Services/Shared/ViewsUnmanaged/`) -
`public class LevelFoldersView : View, IInitializable`. Copy the lifecycle of `LevelFiltersView`
exactly: `InitializeImpl` subscribes everything into a `CompositeDisposable` and ends with `Hide()`;
`DisposeImpl` closes and `_disposables.Clear()`; `ShowImpl`/`HideImpl` take and drop
`SubscribeCancelWindow(Close)`; `DetachWhenHidden => true`; `Root.SubscribeBackdropClose(Close)`.
Nothing may `AddChild` it (header comment says so, as `LevelFiltersView`'s does).

Constructor: `(ILocalizedText text, KeybindingsService keybindings, FileSystemService fileSystem,
LevelSourceRegistry registry, BusyGateService busy, VisualElement root)`.

Members:

- `public bool IsAvailable => _fileSystem.CanUseRawPaths && _fileSystem.CanPickFolder;`
- `public void Open()` - clear the message, `Rebuild()`, `Show()`.
- `public void Close()` - `if (IsVisible) Hide();`
- `Rebuild()` - clear the list; for every `registry.Folders` entry build a row
  (`VisualElement` `.level-folders-row`, plus `.level-folders-row--missing` when
  `!registry.IsAvailable(folder)`): a text column with the name label (`text1`, `folder.Label`) and
  the path label (`text2`, `folder.Path`, or `"<path> · " + Get(MissingKey)` when missing), and a
  `Button` (`btn1`, text `Get(RemoveKey)`) whose click calls `Remove(folder.Id)`. Show
  `level-folders-empty` only when there are no folders. Disable `level-folders-add` when
  `registry.Folders.Count >= LevelFolderRules.MaxFolders`.
- `Add()` - `async UniTaskVoid`. Guard with a `_picking` bool (a second press while the OS dialog is
  open is dropped). `var path = await _fileSystem.PickFolderAsync(Get(TitleKey));` null → return.
  `if (!_busy.TryEnter(out var slot)) return; using (slot) verdict = _registry.TryAdd(path, out _);`
  On `Ok` hide the message; otherwise show `level-folders-message` with the verdict's text (below).
- `Remove(string id)` - inside the busy slot, `_registry.Remove(id)`. No confirmation: nothing on
  disk changes.
- Subscribe `_registry.Changed` → `Rebuild()` while visible (the window is the usual cause, but a
  rebuild from outside must not leave stale rows).
- `RefreshLabels()` on `LanguageChanged`, writing title, description, empty, Add, Done, then
  `Rebuild()` for the row texts.

Keys, as FULL literals, one `private const string` each:

| Constant | Key | English value |
|---|---|---|
| `TitleKey` | `root_level-folders_title` | `Level folders` |
| `DescriptionKey` | `root_level-folders_description` | `Folders the game also reads levels from. Their levels are read-only: the editor offers a copy` |
| `EmptyKey` | `root_level-folders_empty` | `No folders added` |
| `AddKey` | `root_level-folders_add` | `Add folder` |
| `DoneKey` | `root_level-folders_done` | `Done` |
| `RemoveKey` | `root_level-folders_remove` | `Remove` |
| `MissingKey` | `root_level-folders_missing` | `not found` |
| `InvalidKey` | `root_level-folders_verdict-invalid` | `This location cannot be read as a folder` |
| `TooManyKey` | `root_level-folders_verdict-too-many` | `No more than {0} folders` |
| `NotFoundKey` | `root_level-folders_verdict-missing` | `That folder does not exist` |
| `GameFolderKey` | `root_level-folders_verdict-game-folder` | `This is the game's own folder, its levels are already listed` |
| `AlreadyAddedKey` | `root_level-folders_verdict-already-added` | `This folder is already in the list` |
| `IsALevelKey` | `root_level-folders_verdict-is-a-level` | `This folder is a level. Pick the folder that contains it` |

`TooManyKey` is read with `_text.Get(TooManyKey, LevelFolderRules.MaxFolders)`. The verdict-to-key
mapping is a `switch` over `LevelFolderVerdict` returning those constants.

Two more keys, used elsewhere: `root_level-browser_folders` = `Level folders` (the browser button's
tooltip, step 7) and `settings_other_cache-refused-folder` = `A level folder you added is not
reachable, so this cleanup was refused. Connect it or remove it from the list` (step 6).

### 9. The two hosts

Both `Services/Menu/Views/LevelsView.cs` and
`Services/GameEditor/ViewsUnmanaged/EditorLevelsView.cs` get the same change:

- Constructor: inject `LevelSourceRegistry registry` and `LevelFoldersView folders`; pass `folders`
  to the `LevelBrowserView` constructor after `filters`.
- `InitializeImpl`: replace the three lines building `ids` and calling `_browser.Register(ids)` with
  `_browser.Register(SourceIds(), _registry.LabelOf).AddTo(_disposables);` and add
  `_registry.Changed.Subscribe(_ => OnSourcesChanged()).AddTo(_disposables);`
- `private List<string> SourceIds()` - the existing loop over `_levelsExplorer.Sources`.
- `private void OnSourcesChanged()`:
  `_browser.SetSources(SourceIds());` then, when `IsVisible`, `Rescan();` - otherwise
  `_levelsCache.Clear(_gameData.MetaInfo);` so the next `ShowImpl` fetch does not keep listing a
  removed folder's levels (`LevelsExplorer.Fetch` only adds - see the comment above `Rescan`).
- Raise `_disposables`' initial capacity by one in each.

`EditorLevelsView`: nothing else. A player-folder level is not writable, so `LoadLevel` already
routes it to `OfferCopy`.

Check: the menu's `MenuScope` and the editor's `EditorScope` need no registration change (both types
resolve from the root scope). Pinpoint assemblies run: `Services.Shared.Tests`, `Services.Root.Tests`,
`Services.GameEditor.Tests` - all green.

### 10. Strings

Use the `localization-sync` skill. Add every key from step 8's table plus the two extra keys to
`DocsPublic/game/en.yaml`, `ru.yaml` and `zh.yaml`, in the sorted position the file keeps. Russian
values (use the glossary's terms, `DocsPublic/ru/docs/2_editor/7_reference/1_glossary.md`):

| Key | ru |
|---|---|
| `root_level-browser_folders` | `Папки уровней` |
| `root_level-folders_title` | `Папки уровней` |
| `root_level-folders_description` | `Папки, из которых игра тоже читает уровни. Их уровни только для чтения: редактор предложит копию` |
| `root_level-folders_empty` | `Папок нет` |
| `root_level-folders_add` | `Добавить папку` |
| `root_level-folders_done` | `Готово` |
| `root_level-folders_remove` | `Убрать` |
| `root_level-folders_missing` | `не найдена` |
| `root_level-folders_verdict-invalid` | `Это расположение нельзя прочитать как папку` |
| `root_level-folders_verdict-too-many` | `Не больше {0} папок` |
| `root_level-folders_verdict-missing` | `Такой папки нет` |
| `root_level-folders_verdict-game-folder` | `Это папка самой игры, её уровни уже в списке` |
| `root_level-folders_verdict-already-added` | `Эта папка уже в списке` |
| `root_level-folders_verdict-is-a-level` | `Эта папка - уровень. Выберите папку, в которой он лежит` |
| `settings_other_cache-refused-folder` | `Одна из добавленных папок уровней недоступна, поэтому очистка отменена. Подключите её или уберите из списка` |

`zh.yaml`: translate the English values, following `Docs/Architecture/LOCALIZATION.md` section 9b and
`DocsPublic/game/zh-glossary.md`. No em dash or en dash anywhere (root Rule 3).

Then `Import Strings (YAML → table)` through the skill. Check: `LocalizationCoverageTests` and
`LocalizationTableTests` pass (Pinpoint).

### 11. Public docs

`DocsPublic/en/docs/1_game/2_playing-levels.md`, and the same page in `ru/` and `zh/`. Load the
`bullet-hero-text-style` skill first; run `compare-translations` on the page afterwards. Move each
page's `date` to the day of the edit.

- In "The level list", the sentence "Levels come from three places:" becomes "Levels come from these
  places:" (no number - it now depends on the player), and add a fourth bullet after `Workshop`:
  ``- folders you added yourself - PC only, see below. The chip carries the folder's name``
- After the paragraph that ends with `{{ui:root_level-browser_refresh}}` and the list updates, add a
  short section `### Your own folders` saying, in the house style: the `{{ui:root_level-browser_folders}}`
  button next to the filters opens `{{ui:root_level-folders_title}}`; `{{ui:root_level-folders_add}}`
  picks a folder that CONTAINS level folders (not a level itself); levels from it can be played but
  not edited in place or deleted from the game - the editor offers to copy one into your own folder;
  `{{ui:root_level-folders_remove}}` takes a folder off the list and leaves the files where they are;
  a folder that is not connected stays in the list as not found, and while it is, the cleanup in
  Settings that removes statistics of deleted levels refuses to run; the list is kept on this device
  only and is not part of a profile export; PC only.

Do not write the folder cap as a number on the page (it lives in code; the in-game message names it).

### 12. Contributor docs

- `Docs/Architecture/LEVEL_FOLDERS.md` (new; facts in the present tense): the registry,
  copy-on-write, `PlayerPrefs` and why, the chip label is the folder name rather than a key, the
  `browser-cell--source-folder` tint, read-only via the existing copy offer, a missing folder kept and
  shown as not found, `LevelFolderRules` as the pure piece (`Tests/LevelFolderRulesTests`,
  `Tests/LevelSourceRegistryTests`), and every reason steps 1-4 sent here instead of into a header
  comment. Point to this plan.
- `Assets/Code/Services/Shared/Levels/AGENTS.md`: one line after the source-chip bullet,
  "**Player folders**: `LevelSourceRegistry` + `LevelFoldersView`, see
  `Docs/Architecture/LEVEL_FOLDERS.md`".
- `Assets/Code/Services/Shared/ViewsUnmanaged/AGENTS.md`: one bullet for `LevelFoldersView`
  (root-registered like the Filters window, desktop only through `CanUseRawPaths`, takes the busy slot
  around a registry write).
- `Docs/Architecture/LEVEL_BROWSER.md`, "The root half: cache, explorer, delete, cleanup": in the
  `LevelsExplorer.Fetch` bullet, the sources now come from `LevelSourceRegistry` and `Fetch` walks a
  snapshot; in the `LevelCacheCleanupService` bullet, the second refusal (`FolderUnavailable`). In
  "Level sources", one line pointing at `Docs/Architecture/LEVEL_FOLDERS.md`.
- `Docs/Architecture/COMPOSITION.md`: add `LevelSourceRegistry` to the "content and browsing" item
  of "Registration order", and `LevelFoldersView` to the list in "What every screen shares is
  registered once, in `RootScope.ConfigureSharedUI`".
- `Assets/Code/Services/Root/Services/AGENTS.md` and `Assets/Code/Services/Root/AGENTS.md` are
  summaries now: touch them only if the registry adds a trap a session editing that folder must not
  miss, and then as one line with a pointer. Explanations never go into a per-folder `AGENTS.md`
  (`Docs/AgentRules/code-comments.md`, the `folder-instructions` skill).

Write no counts that move (Conventions: "one number, one owner") - name `LevelFolderRules.MaxFolders`
instead of 16.

## Verification

1. **Tests** (`Docs/TESTING.md` for how each mode is spelled as a `run_tests` call; refresh and wait
   for the domain reload first, and confirm the total moved by the number of new tests):
   - Pinpoint: `LevelFolderRulesTests`, `LevelSourceRegistryTests` - all pass.
   - Pinpoint: `LocalizationCoverageTests`, `LocalizationTableTests` - pass after step 10.
   - Pinpoint assemblies: `Services.Shared.Tests`, `Services.Root.Tests`, `Services.GameEditor.Tests`,
     `Core.Tests` - no new failures against a run taken before step 1 (record that baseline first).
2. **By hand, in the Editor, Play mode** (report these as the author's steps; Play mode needs the
   author's permission per `Docs/AgentRules/mcp-usage.md`):
   - Main menu > Levels: a folder button sits between Filters and the source chips, with a tooltip.
   - Press it: the window opens, says no folders are added. Add a folder holding two level folders
     (copy two from `<persistentData>/levels`, renamed, into e.g. `D:\BH-Test`). The window lists it;
     closing it shows a new chip `BH-Test`, both levels listed, cards in the warm tint.
   - Add the same folder again: "already in the list". Add `<persistentData>/levels`: "the game's own
     folder". Add one of the level folders themselves: "this folder is a level".
   - Open one of its levels in the editor (Editor > Open): the copy offer appears instead of an
     in-place open. Its card menu in the menu browser shows Delete greyed.
   - Restart Play mode: the folder and its chip are still there.
   - Rename `D:\BH-Test` in Explorer, reopen the window: the row shows "not found", the chip lists no
     levels, and Settings > Other > orphan statistics cleanup reports the new refusal text.
   - Remove the row: the chip and its levels disappear at once; the files on disk are untouched.
   - Build for Android is NOT needed; in the Editor, `CanUseRawPaths` is true. Confirm the button's
     hide path by reading the code, not by a device.

## Out of scope

- Android and iOS (SAF tree uris, `content://` level loading).
- Writing into a player folder: saving, creating a level there, deleting from it, choosing a save
  target.
- Recursive scanning; a folder is read one level deep, like every other source.
- Watching folders for changes on disk - the browser's refresh button is how a change is picked up,
  as for every source today.
- Showing player folders in Discord presence, Steam, or anywhere outside the two level browsers.
- A changelog entry - written at release time by the `changelog` skill.
