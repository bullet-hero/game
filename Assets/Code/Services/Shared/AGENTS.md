# AGENTS.md - `Assets/Code/Services/Shared`

Read root `AGENTS.md` first for project-wide rules - this file only adds folder-local context.

`Services.Shared` (asmdef) holds the DI singletons, UI Toolkit views and static helpers used by **more
than one** screen assembly (`Services.Game`, `Services.Menu`, `Services.GameEditor`). It depends on
`Core`, `GamePlayer` (`LevelPlayer`, `CollisionResult`) and `Shared`, and NOT on `GameEditor`/
`Services.GameEditor`/`Services.Game`/`Services.Menu` - nothing here references a specific screen's
domain logic. Its whole job is what would otherwise be copy-pasted across screens: shared *state*
(`GameData`) or shared *plumbing*. Nothing here owns a `RootChildLifetimeScope`; every type is
consumed by another screen's `*Scope.cs`.

**This layer's documentation is per-subfolder.** Read the relevant file below before editing a file in that folder.

## Folder index

| Folder | Owns | Read |
|---|---|---|
| `Achievements/` | the catalog, the pure derivation and the platform seam | `Achievements/AGENTS.md` |
| `Agent/` | the game's half of the MCP bridge | `Agent/AGENTS.md` |
| `Arena/` | inframe levels played for real - the menu background, the sandbox | `Arena/AGENTS.md` |
| `Audio/` | every sound that is not a level's own | `Audio/AGENTS.md` |
| `Avatars/` | the avatar's body, rings and eyes | `Avatars/AGENTS.md` |
| `Build/` | which build this is, and what it carries | `Build/AGENTS.md` |
| `Cloud/` | the cloud-save seam, path mapping, sync record and decision table | `Docs/Architecture/CLOUD_SAVES.md` |
| `Controls/` | the control core: devices, drivers, resolver, cursor | `Controls/AGENTS.md` |
| `Elements/` | custom controls and the press gestures | `Elements/AGENTS.md` |
| `Keybindings/` | the pure half of `KeybindingsService` | `Docs/Architecture/KEYBINDINGS.md` |
| `Launch/` | launch-argument parsing | `Docs/LAUNCH-ARGUMENTS.md` |
| `Levels/` | the one level browser and its filter | `Levels/AGENTS.md` |
| `Performance/` | the level demand analyzer, the device profile, the score's words | `Docs/Architecture/PERFORMANCE_RATING.md` |
| `Profiling/` | profiling hooks | `Docs/PROFILING.md` |
| `Progress/` | the single busy slot and the loading screen | `Progress/AGENTS.md` |
| `Search/` | the query engine every search surface shares | `Search/AGENTS.md` |
| `ShapeMesh/` | the mesh vertex editor: graph, canvas, preview, style - the level editor's and the Avatar Hub's | `ShapeMesh/AGENTS.md` |
| `Statistics/` | the pure half of statistics | `Statistics/AGENTS.md` |
| `Steam/` | the seams `Specifics.Steam` installs into | `Steam/AGENTS.md` |
| `Storage/` | the native-storage seam | `Storage/AGENTS.md` |
| `Store/` | the store seams: rating prompt, in-app update | `Docs/Architecture/SPECIFICS_LAYER.md` |
| `Tutorial/` | the sandbox tutorial's pure steps | `Assets/Code/Services/Sandbox/AGENTS.md` |
| `UI/` | wrappers, faces over bound fields, safe-area math | `UI/AGENTS.md` |
| `Utils/` | settings binding, scope extensions, pure helpers | `Utils/AGENTS.md` |
| `ViewsUnmanaged/` | the app-wide modals | `ViewsUnmanaged/AGENTS.md` |

## Registration - shared code, per-screen instance

- **Most types are registered by each consuming scope**, not once: `GameCycleService` is a
  `Lifetime.Singleton` in `GameScope`, `MenuScope`, `EditorScope` and `SandboxScope` separately - never
  assume two screens see one instance.
- **Registered once in `RootScope`**: `GameData` (`new GameData()`, the actual cross-screen state),
  `KeybindingsService`, `ControlService`, `AvatarSettings` and the unmanaged views. `SettingsView`/
  `ErrorView` live in `Services.Root.Views`, not here. Full list: `Docs/Architecture/COMPOSITION.md`.

## Invariants

- **`ActiveObjectScope`/`ActivePrefabId` on `GameData` IS what "which ids" means** - resolving a
  selected id against `LevelState`/`LevelFrameState` checks `ActivePrefabId` first; `PrefabModeService`
  is the only writer. Assert a `GameData` field (`Assert*`) before reading it, never null-check ad hoc.
- **`GameCycleService`'s damage window is a DEADLINE, not a flag**; `BlockDamage` never shortens one;
  `Start()` may run more than once per level (a respawn).
- **`GameSavesService` gates exactly three funnels and is NEVER persisted** - a switch stored in the
  file it stops being written could only ever be turned on.
- **`KeybindingsService` streams are UniRx (`On`)**, never a hand-rolled `Subscribe*`. Back has two
  subscriber kinds (`SubscribeCancelWindow`: only the topmost runs; `SubscribeCancel`: always runs).
  Renaming a `ShortcutId` silently breaks every `settings.json` carrying it.
- **A root-registered unmanaged view implements `IInitializable` and is never also `AddChild`ed** - the
  adopter disposes it on its own teardown; its `DisposeImpl` must `Clear()`, never `Dispose()`.
- **A new setting must also be covered by `UserSettings.Reset()`**, or Reset silently skips it.

## Conventions

- **`GameData.OnSettingsChanged` is a plain C# `event`**, the one deliberate exception to UniRx here;
  never "fix" it as a drive-by. View-local helpers are `new`'d by their parent `View`, not resolved.
- **`SettingsValues`' flat one-field-per-line style is intentional** - match it in anything touching
  `UserSettings` fields. "Settings" here means `GameData.Settings`; `GameSettings` is gone (its one
  number is `AvatarRules.DamageTimeout`).
- **Localization is `Shared/Localization/` (`BH.Shared.Localization`)** - the domain layer
  (`GameEditor`'s `Composites/Values/*ValueView`) cannot reference this assembly.
- **Unit-test the pure part** - `Utils/UIUtils.cs`, `GameData`'s triads; running: `Docs/TESTING.md`.
- **`Tests/` also holds the project's localization locks** (`LocalizationCoverageTests`,
  `LocalizationTableTests`, which CALL the Editor tools) - `Docs/Issues/LOCALIZATION_HISTORY.md` §14.

## Docs

- `Docs/Architecture/GAME_STATE.md` - `GameData`, the round trip, active scope, damage cycle, saves.
- `Docs/Architecture/KEYBINDINGS.md` - the shortcut service, dispatch, catalog, key tables.
- `Docs/Architecture/COMPOSITION.md` - per-scope vs. root registration, `RegisterView`.
- `Docs/Architecture/SHARED_UI.md` - `UI/`, `Elements/`, `ViewsUnmanaged/`, `Utils/`, `SettingsView`.
- `Docs/Architecture/LEVEL_BROWSER.md`, `CONTROLS.md`, `AVATAR_RENDERING.md` - the big subfolders.
