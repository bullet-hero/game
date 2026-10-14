# Cloud saves: the player's profile follows their Steam account

The orchestrator is `CloudSyncService` (`Services.Root/Services/Cloud/`), which owns WHEN; the
decisions are `CloudSyncEngine` (files) and `CloudLevelSync` (levels), both against a folder and an
`ICloudStore`, so they run in EditMode over a temp directory and `InMemoryCloudStore`. The pure halves
are `Services.Shared/Cloud/`: the seam (`ICloudStore`, `CloudStoreProvider`), the one path mapping
(`CloudPaths`), the per-machine record (`CloudSyncState`) and the decision table (`CloudSyncPlanner`).
The only store is `Specifics.Steam/Cloud/SteamCloudStore`. The plan that built it is
`Docs/Plans/STEAM_CLOUD_PLAN*.md`; the player's side is `DocsPublic/<lang>/docs/1_game/14_profile-transfer.md`,
"Steam Cloud".

**In short.** No button: one reconcile per launch, every settings and statistics write mirrored on the
statistics cadence, and a final push while the Steam client is still up. Steam's own per-game
checkbox is the switch. Nothing is ever decided by comparing clocks alone - every decision is
three-way, against what both sides held after the last sync on THIS machine.

## The Steam Cloud API, never Auto-Cloud

Auto-Cloud is configuration only (Steamworks lists folders, the client copies them before launch and
after exit); the API (`ISteamRemoteStorage`, Facepunch's `SteamRemoteStorage`) is code. Auto-Cloud is
rejected for four reasons, each enough on its own, and its root list stays EMPTY in Steamworks:

1. **Its conflict answer is "pick one side".** Two machines that both played offline get Steam's
   dialog, and the losing side loses its statistics. `StatisticsMerge` exists so that never happens.
2. **`settings.json` holds machine-bound sections** (`Graphics`: resolution, window mode; `Controls`:
   the devices on this machine). Auto-Cloud would carry a desktop's window onto a Steam Deck.
3. **Rule 11.** A file from a newer build is refused, never overwritten and never degraded.
   Auto-Cloud copies blindly; the API lets the game decide per file.
4. **The saves gate must cover the cloud too** (`--suppress-game-saves`, the manual switch, newer
   files). Auto-Cloud runs outside the process and cannot be told.

## What syncs

`CloudPaths.SyncedCategories`, on top of `ProfileLayout`'s whitelist: what a profile IS is decided once.

| Part | Unit | Both sides changed |
|---|---|---|
| `settings.json` | the file | the newer side wins whole; this machine's `Graphics` and `Controls` always stay |
| `stats/` | each file | merged (`StatisticsMerge`, max per counter; `achievements.json` as a union of ids, the earlier date winning), the result written to both sides; a delete travels three-way |
| `levels/<folder>/` | the whole folder, by `LevelId` | the newer level document wins whole; the loser becomes an editor backup |
| `resources/` (incl. `collections/`) | each file | the newer side wins whole |
| `skins/` (incl. `selection.json`) | each file | the newer side wins whole; a pull reloads the worn skin |

Never: `backups/`, `reports/`, `recordings/`, `local.json`, `mcp/`, `tools/`, `profile-backups/`,
`PlayerPrefs`. Workshop subscriptions are not under `persistentDataPath`; Steam re-downloads them.

A cloud name is the path relative to `persistentDataPath` with `/` separators, compared
case-insensitively (`CloudPaths.Comparer`). The cloud also holds `cloud.json` (`FileNames.CloudManifestFileName`),
the level index, which is no local file at all.

## The three-way rule

`CloudSyncState` is `local.json`, section `cloud` (`Docs/Architecture/LOCAL_SETTINGS.md`): per cloud
name, the SHA-256 of the local file and of the cloud file as they were after the last sync, per level
id the two fingerprints, the pending tombstones and `LastSyncUtc`.

- **Two hashes, not one.** A pulled settings file is rewritten with this machine's `Graphics` and
  `Controls`, so after a sync the two sides legitimately differ. "Changed" is per side, against its
  own record.
- **Settings are hashed without `Graphics` and `Controls`** (`CloudSyncEngine.HashOf`). A change to
  this machine's screen or devices is not a change the cloud carries, so it can never outrank another
  machine's newer language. The cloud copy still carries the pushing machine's sections; nobody
  reads them.
- **The table** (`CloudSyncPlanner.Plan`): nothing changed - nothing; one side changed - it wins;
  both changed, or never synced here - statistics merge, everything else goes to the newer side;
  identical bytes - nothing. The tests are the table, row by row (`CloudSyncPlannerTests`).
- **A delete travels for statistics alone, and only three-way.** Clear statistics and deleting a
  level's statistics delete files; a statistics file this side recorded and no longer has is deleted
  in the cloud when the cloud did not change since (`DeleteCloud`), and the mirror image deletes it
  here (`DeleteLocal`, then the store reloads). A delete loses to anything the other side did since:
  new play is kept, not cleared with it. Every other file a side lost is restored from the other -
  settings and the library are never deleted by a sync. `PushAll` walks the recorded names too, so a
  clear made during the session leaves at the final push. **An empty local file is a damaged one,
  never a delete**: it is repaired from the cloud.

## Levels

A level syncs as ONE unit, decided by `LevelId` (`CloudLevelSync`), never file by file - half a level
is worse than an old one. The cloud keeps an index, `cloud.json` - a `CloudManifest` of
`CloudLevelEntry` (`LevelId`, `Folder`, `ModifiedUtc`, `Deleted`), a wholly new SDK domain and not a bump.

- **Change is a fingerprint**, not a content hash: locally every file's relative name, size and write
  time (a level can carry megabytes of audio); in the cloud the listing's names, sizes and times.
  `ModifiedUtc` is the level document's write time, as profile transfer uses it: it decides a
  conflict, and a pull writes it back onto the document so the next sync compares like with like.
- **A conflict goes to the newer document, whole.** Equal times are the same level reached twice (a
  profile import on both machines) and change nothing.
- **Every pull and every applied tombstone backs the local level document up first**, into
  `backups/<LevelId>/` under `LevelBackupService.GetBaseName` - an ordinary editor backup, rotated by
  the editor's own limit. That is how the losing machine keeps its copy whichever machine syncs first.
  A protected level is not backed up: its encryption is bound to the name it was written under.
- **A pull is staged** in `cloud-staging/` at the profile root (in no category), then the old folder
  goes and the staged one is moved in.
- **Deleting is a tombstone.** `LevelDeleteService` (own levels only) and `EditorService.Delete` call
  `CloudSyncService.RecordDeletion`; the id waits in `CloudSyncState.PendingTombstones` until a sync
  marks the entry `Deleted` and removes its files. Another machine then backs its copy up and deletes
  it. Tombstones are never pruned: an id and a date are a few dozen bytes, and a pruned one would let an
  offline machine resurrect the level. A level folder that vanished WITHOUT a delete is restored.
- **Folder names are per device.** The cloud keeps the first name it saw unless another level holds
  it (`ProfileMergePlanner.FolderOf` then); a pull into a taken local folder takes the id's folder.
- **Over quota stays local**: a level larger than `QuotaRemainingBytes` (net of what it replaces) is
  skipped with one log line per session.
- **The open level is never replaced** under the editor; it waits for the next launch.
- **An unreadable `cloud.json` stops level sync** for the session rather than reading as empty: an
  empty index would turn every tombstone back into a level to restore.

## When it runs

- **Reconcile** - once, from `RootEntryPoint` after settings and statistics are loaded and after
  Steam is initialized (`InitializeSteam` is awaited there, nowhere earlier), over the screen that
  booted. Inside the busy slot (a busy slot defers it to the next tick, checked with `IsBusy` first so
  nothing beeps) and with `StatisticsService.SuspendWrites` held. Pulled settings go through
  `GameData.PullSettings`; changed statistics are reloaded (`DiscardPendingAsync`); changed levels
  clear `LevelsCache` and fetch `LevelsExplorer`; a changed library fetches every library.
- **Mirror** - every `StatisticsRules.FlushSeconds`, the names `FileLoaderService.DocumentWritten`
  reported (`Save`, `SaveBlocking`, `SaveAtomic`: settings and statistics). Only a name the cloud did
  not change in the meantime is pushed; anything else waits for the next reconcile. Nothing is
  pushed before the first reconcile - the record would be stale.
- **Final push** - `SteamRuntime.BeforeShutdown`, raised at the top of `Shutdown` while the client
  still answers, reaches the service as `ICloudStore.Closing`. It flushes statistics and the settings
  debounce, then `CloudSyncEngine.PushAll`: every file and every level changed here, pulling nothing.
  Level and library writes raise no `DocumentWritten`, so this is where they leave the machine. The
  `Application.quitting` flushes that run after it find nothing left to write.

`SteamRuntime` subscribes `Shutdown` to `Application.quitting` on `SubsystemRegistration`, so it runs
before every other quitting handler (`Docs/Architecture/APP_QUIT.md`); a push hung on
`Application.quitting` itself would find the client already down.

## Gates

- **Suppressed saves sync nothing, in either direction** (`GameSavesService.Suppressed`): a pull is a
  write too.
- **An unavailable store syncs nothing**: `CloudStoreState.Unavailable` (no client) or `Disabled` (the
  account's or the game's Steam Cloud checkbox is off).
- **Rule 11**: a cloud file whose envelope `g` is above `ModelGenerations.Current`
  (`CloudSyncEngine.PeekGeneration`, a streaming read) is neither pulled nor pushed over for the
  session, with one log line; the same for `cloud.json`, which stops level sync. A cloud copy that is
  merely unreadable is treated as absent and replaced by the local one.

## Steam's own limits

Measured on 2026-10-14 against the live client (`WIN_STEAM_Debug gv1.3.0`, the plan's step 0.2):

- **`/` in a name is accepted** and a `\` is stored as `/`. Names are case-insensitive: a file written
  as `Spike/MixedCase.JSON` reads back as `spike/mixedcase.json`, and is listed as written.
- **A zero-byte write is refused** (`FileWrite` returns false). An empty file never leaves the
  machine: the file pass skips it, a level folder syncs without it.
- **A name longer than `CloudPaths.MaxNameLength` is written and read back whole but listed cut
  short** (211 characters written, 199 listed), so it could never be matched again. Such a name does
  not sync; a level folder holding one stays local, reported like an over-quota level.
- **`FileTime` comes back as UTC (`DateTimeKind.Utc`), to the second.**
- **The game's own Steam Cloud checkbox can be off while the account's is on**
  (`IsCloudEnabledForApp` false): the Settings row then says off in Steam, and nothing syncs.

## Known limits

- **Two Steam accounts on one machine share `persistentDataPath`** and one record; switching accounts
  makes the next reconcile treat the other account's cloud as a change.
- **A level push that fails halfway** leaves part of its files in the cloud; the quota is checked
  first, so only a disk failure gets there.
- **Another machine's changes during a session** wait for the next launch: the mirror never pulls.
- **A collection syncs file by file**, unlike its all-or-nothing profile import.

## Steamworks

App Admin > Cloud: Steam Cloud on, byte and file-count quotas set, the Auto-Cloud root list EMPTY,
"developers only" OFF for release. Without a published configuration the client reports a zero quota
and every write fails.
