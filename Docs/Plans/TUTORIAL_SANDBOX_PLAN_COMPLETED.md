# Tutorial sandbox + tutorial level

**Goal.** A new Sandbox screen, where the player learns the controls interactively and can then
experiment freely, plus a builtin `tutorial` level, plus a one-time offer of the tutorial on every
platform and build.

**Executed 2026-09-28.** All steps landed. At the author's word ("create everything yourself") the
session also made the pieces the plan reserved for the author: `Services.Sandbox.asmdef` (Menu's
references), the `Services.Sandbox` AssemblyBuilder asset and its `_AllAssemblies` entry,
`Assets/Settings/Sandbox/SandboxScope.prefab`, the `"Sandbox"` binding in `ScopeManagerSettings`, and
the `tutorial` entry in `BuiltinLevelsSettingsScriptable` (builtin id `cf371660-…`, source id
`5b0e7c2a-…`, which does not exist yet - run the baker's Restore for that entry, or copy the folder,
to start authoring it).

Deviations absorbed while executing:

- **Step 2 is shared.** Two other sessions changed `UserSettings` in the same window; all of it rides
  on the ONE generation 2 (`ModelGenerations.Tutorial`) and the one `UserSettingsV1ToV2` - the
  controls also lose `cursor_return` there. Four SDK tests assumed `Current` is every domain's
  generation or that every snapshot is at `Test`; they now read the domain's own latest
  (`VersionedTypeRegistry.GetLatestAttribute`). New: `UserSettingsMigrationTests`.
- **Step 3 moved more than the attacks.** The hazard pool and its Burst job lived inside
  `BackgroundBotService`; they are `Services.Shared/Arena/ArenaHazardField` now, next to
  `ArenaSettings` (was `BackgroundBotService.Settings`, same field names so `MenuScope.prefab` kept
  its values) and `ArenaAttacks`/`ArenaAttackKind` (the preset table). `PanelSwipeMathTests` stayed in
  `Services.GameEditor.Tests` - it loads `EditorSettings.asset`; only `PanelSwipeStateTests` moved.
- **Step 4.3's "Dash through" fires a ClosingRing, not a Sweep** - the ring is the one preset whose
  only exit is a dash through its rim, so it is the one that actually teaches the dash.
  `TutorialProgress` (pure, `Services.Shared/Tutorial`) is written and tested.
- **Step 4 also moved `OnScreenControlsView`** from `Services.Game` to `Services.Shared/Controls` - the
  sandbox draws the same stick and dash button for touch. The Controls tab writes the mode of
  `ControlService.ActiveDevice()`; the full settings are one button away (`SettingsView`, Controls tab).
  Attack speed scales hazards and the director only, never `PlayerTime`.
- **Step 5: a Yes does NOT set the flag**, only a No or finishing does; the sandbox opens on its
  Tutorial tab while the flag is unset. `GameData.TutorialOfferShown` keeps it to one ask a session.

## Context

- Playtest feedback: the controls are not obvious. A player has to be shown how to steer (move a
  finger or the mouse) and how to dash, and has to be able to pick a control mode. The shipped
  defaults stay exactly as they are.
- The author chose:
  - **C + A**: an interactive sandbox, followed by a simple level.
  - **The sandbox is its own screen, `Sandbox`**: an arena where the player can do a lot in real
    time. It has a collapsible side panel, like the Dota sandbox, with four sections: Tutorial,
    Controls live, Spawn attacks and Game mode.
  - **"Tutorial completed" is stored in `UserSettings`.** This accepts the first post-release model
    bump. The author also warned that other people are editing `UserSettings` right now.
  - **The tutorial level starts as a placeholder** with no music track. It sits next to
    `new-zero-demo`, and the author will author it later.

Most of what the sandbox needs already exists:

| What | Where | What it gives the sandbox |
|---|---|---|
| Menu background arena | `Services/Menu/Services/BackgroundBotService.cs` | Builds an empty `Level` in code and runs the full `PlayerService` / `GameCycleService` pipeline. This is the pattern to copy. |
| Attack patterns | `Services/Menu/Services/Attacks/*` + `Services/Menu/Models/MenuHazard.cs` | Code-spawned hazards moved by one Burst job. They depend only on Core, GamePlayer, SDK, Root and Shared, plus `MenuHazard`, so they can move down a layer. |
| Collapsible side panel | `Services/GameEditor/Utils/PanelSwipeHandle.cs`, `PanelSwipeMath.cs`, `PanelSwipeState.cs` | Pure code: no GameEditor dependencies (only `UnityEngine`, `UIElements`, `Mathematics`). Its tests are `PanelSwipeMathTests` and `PanelSwipeStateTests`. Design record: `Docs/Editor/PANELS.md`. |
| Tutorial progress signals | `AvatarController.DashCount`, `DistanceMoved` (`Services/Shared/Avatars/AvatarController.cs:251-254`) | Enough to tell when a tutorial step is done. |
| No-damage / lives | `LevelPlayerInfo.LifeCount == 0` (immortal); `GameCycleService.RestoreLives()` and `BlockDamage()` | The immortality and lives options. |
| Controls settings | `GameData.Settings.Controls.*`; `Services/Root/Views/Controls/*` show how the settings screen writes them | How the sandbox changes the control mode live. |
| Yes / no modal | `Services/Shared/ViewsUnmanaged/StorageConsentView.cs` (`AskAsync` → `UniTask<bool>`) | Shape for the tutorial offer. |
| Where the offer can hook in | `Services/Menu/MenuEntryPoint.cs` `Start()` | First place the menu runs. |
| Screen swapping | `ScopeManager.Load(key)` plus `ScopeManagerSettings` (a key → prefab map) | How the Sandbox screen is registered and opened. |
| Builtin levels | `levels/index.json` + a folder per level; `"level":"json"` is allowed | Where the tutorial level goes. **The baker's Sync rewrites `index.json`**, so the tutorial also needs an entry in `BuiltinLevelsSettingsScriptable`. |

## Decisions made here

The author can overturn any of these at approval.

- **The flag means "offered", not only "completed".** Finishing the tutorial and declining the offer
  both set it. Otherwise the offer would nag on every launch. The sandbox stays reachable from the
  main menu at all times.
- **The flag is a root member of `UserSettings`**, key `tutorial_completed`, rather than a member of
  `GeneralSettings`.
  - A root member needs only a `UserSettingsV1` snapshot.
  - A `GeneralSettings` member would need a `GeneralSettingsV1` leaf snapshot as well.
- **The tutorial steps' logic is pure and lives in `Services.Shared/Tutorial/`.** It is tested in
  `Services.Shared.Tests`, which avoids needing a new test assembly.
- **The arena's attacks and the swipe panel move down into `Services.Shared`**, renamed `Menu*` →
  `Arena*`. Menu and Sandbox both use them.
- **`LaunchSource.Sandbox = 4`** is added to the GamePlayer enum. It never reaches a file, so it
  needs no bump.

## Files

**New**
- `Assets/Code/Services/Sandbox/` — `SandboxScope.cs`, `SandboxEntryPoint.cs`,
  `Services/SandboxArenaService.cs`, `Services/SandboxAvatarService.cs`, `Views/SandboxPanelView.cs`
  and one view per tab: `SandboxTutorialView`, `SandboxControlsView`, `SandboxAttacksView`,
  `SandboxModeView`.
- `Assets/Code/Services/Shared/Arena/` — the attacks and hazard, moved from Menu.
- `Assets/Code/Services/Shared/Utils/PanelSwipe*.cs` — moved from GameEditor; their tests move to
  `Services.Shared.Tests`.
- `Assets/Code/Services/Shared/Tutorial/` — `TutorialStep`, `TutorialProgress` (pure) and
  `TutorialOfferView` (unmanaged, shaped like `StorageConsentView`).
- `Assets/UI Toolkit/UXML/Sandbox/SandboxScreen.uxml` and `SandboxStyle.uss`, placed according to
  `.claude/rules/ui-toolkit.md`.
- `Assets/Plugins/BH.SDK/Versions/V1/UserSettingsV1.cs` and
  `Versions/V1/Migrations/UserSettingsV1ToV2.cs`.
- `Assets/StreamingAssets/levels/tutorial/` — `level.json`, `metadata.json` and `logo.jpg`.
- `DocsPublic/{en,ru}/docs/1_game/13_sandbox.md`.

**Changed**
- `BH.SDK/Models/UserSettings.cs`, `Models/Names.cs`, `Versions/ModelGenerations.cs`.
- `Services/Menu/*` — uses `Services.Shared/Arena`; adds a Sandbox button to `StartMenuView` and the
  offer in `MenuEntryPoint`.
- `Services/GameEditor/Services/EditorPanelsService.cs` — only its usings change.
- `GamePlayer/Models/LevelPlayerInfo.cs` (the `LaunchSource` enum).
- `Assets/StreamingAssets/levels/index.json`.
- `DocsPublic/{en,ru}/game/*.yaml` (strings), `DocsPublic/{en,ru}/docs/1_game/3_controls.md`.

**Needs the author's hand or permission** (Rule 5, `unity-assets.md`)
- `Services.Sandbox.asmdef`: the author creates it; see the `add-test-assembly` / `dependencies.md`
  flow. It references Core, GamePlayer, Shared, Services.Shared and Services.Root.
- The AssemblyBuilder asset `Architecture/Services/Sandbox.asset`.
- The scope prefab `SandboxScope.prefab`, plus the `"Sandbox"` entry in the `ScopeManagerSettings`
  asset.
- A `tutorial` entry in `BuiltinLevelsSettingsScriptable`. Without it, the next Sync silently drops
  the tutorial from `index.json`.

## Steps

### 0. Check for concurrent work

- Re-read `ModelGenerations.Current` and `git status` over `BH.SDK/Models/UserSettings.cs`,
  `SettingGroups/` and `Versions/`.
- **If another uncommitted change is already bumping `UserSettings`, STOP and ask the author.**
  Either the two changes share one generation, or this one waits. Generations are never reused, so
  two parallel bumps would collide.

### 1. Tutorial level (A)

**Done 2026-09-28 (1.1-1.3):** `levels/tutorial/` exists - an empty `Level` (60 fps, 600 frames)
written by the SDK serializer, `metadata.json` with `level_id` `cf371660-1266-4ef6-978b-b45465e036c1`
and no resources, the placeholder logo; both files round-trip through `SerializationService`. Only
1.4 is left.

1. Create `levels/tutorial/`:
   - `metadata.json`, copied in shape from `new-zero-demo/metadata.json`:
     - a new `level_id` GUID;
     - name "Tutorial" / "Обучение";
     - an empty `resources_meta`, i.e. no track;
     - `logo.jpg` copied as a placeholder.
   - `level.json`: an empty `Level` with a Settings fps and a short `FrameDuration`.
2. **Generate both files through the SDK serializer, not by hand.** Use a scratch console project
   in the scratchpad that references the `BH.SDK.csproj` build (as in the "SDK tests run headless"
   memory). This guarantees a valid envelope. The files are written at the generation current
   BEFORE step 2's bump; that is fine, because they migrate.
3. Add `{"slug":"tutorial","meta":"json","level":"json"}` to `index.json`.
4. Ask the author to add the matching entry to `BuiltinLevelsSettingsScriptable`, or to do it
   through MCP with permission.

### 2. The flag (Rule 11, `Docs/VERSION-BUMP.md` "After release")

1. `Names.TutorialCompleted` = `Tutorial + _ + Completed`, reusing existing fragments if they
   exist; see `Docs/NAMING.md`.
2. Freeze `UserSettingsV1`, with literal keys, `[ModelGeneration(ModelDomains.UserSettings, Release)]`
   and `[GenerateModel]`. Its group properties stay typed as the current classes.
3. Add a new constant `= Current + 1` and move `Current` onto it.
4. Add `UserSettings.TutorialCompleted` (bool), **declared last**, default `false`, and include it
   in the all-members constructor. Raise the attribute to the new constant.
5. The migrator `UserSettingsV1ToV2` copies every group and sets `TutorialCompleted = false`. An
   existing player therefore gets the offer once after updating, which is the intent.
6. Run the `roslyn-rebuild` skill only if a generator output looks stale. Record the `mg` axis
   through the `version-bump` skill.

### 3. Move the shared pieces down

1. Move `Services/Menu/Services/Attacks/*` and `Models/MenuHazard.cs` to `Services.Shared/Arena/`
   (namespace `BH.Services.Shared.Arena`) and rename `Menu*` → `Arena*`.
   - Move with `git mv` so the `.meta` GUIDs survive.
   - Update `BackgroundBotService` and `MenuScope` registrations.
2. Move `PanelSwipeHandle` / `Math` / `State` to `Services.Shared/Utils/`, and their two test files
   to `Services.Shared.Tests`. Update `EditorPanelsService`.
3. Add the `Arena*` and `PanelSwipe*` sections to `Services/Shared/CLAUDE.md`. Remove the moved
   sections from the GameEditor and Menu `CLAUDE.md` files and leave a one-line pointer.

### 4. Sandbox screen (after the author has created the asmdef and the prefab)

1. **`SandboxArenaService`**: same as `BackgroundBotService.ActivateAsync`.
   - Builds an empty level with a synthetic meta and `LevelPlayerInfo(false, None, lives, speed, 0,
     LaunchSource.Sandbox)`.
   - `EnsureCapacity` for the hazards, then `GameCycleService.Start()`.
   - Exposes `Spawn(ArenaAttackKind)`, `Clear()`, `AutoDirector` (on/off plus density),
     `TimeScale`, `Lives` and `Immortal`.
2. **`SandboxAvatarService : BaseAvatarService`**:
   - Input is ON. `ActiveBot` is switchable (None / Reflex).
   - On death: `RestoreLives` and keep going, like the editor preview. **No result screen.**
3. **`SandboxPanelView`**: a left swipe panel (`PanelSwipeHandle`) with four tabs. It starts open
   on the Tutorial tab when opened from the offer, otherwise on Attacks.
   - **Tutorial**: a list of `TutorialStep`s with a check mark per step. The current step's text is
     chosen per `InterfaceDeviceTracker` (touch / mouse / pad). Steps:
     1. Move: `DistanceMoved` grows by N units.
     2. Dash: `DashCount` grows by 1.
     3. Dodge: survive a Volley for T seconds without damage.
     4. Dash through: a Sweep passes while `DashCount` grows and no damage is taken.
     5. Choose a mode: the Controls tab is shown inline; any confirm counts, and the default stays
        preselected.
     6. Done: sets `TutorialCompleted = true`, saves the settings, and offers "Play the tutorial
        level", which launches `tutorial` via `GameData.SetPlayerInfo` + `Load("Game")`,
        `LaunchSource.Menu`.
   - **Controls**: the mode per active device (Absolute / Relative / Direction). Gyro on/off appears
     only if `IsPresent`, and sensitivity is there too. Writes go to `GameData.Settings.Controls`
     and are saved the same way the settings screen saves them. The effect is immediate, because
     `ControlService` re-reads the settings.
   - **Attacks**: one button per pattern, a density slider, an auto toggle and Clear.
   - **Game mode**: immortal / lives 1-5, a time-scale slider (it scales hazards and the level clock
     through `speedModifier`), a hitbox toggle and a bot toggle.
   - **Exit**: back to Menu. The pause key does the same.
4. **The tutorial logic is pure**: `TutorialProgress.Advance(in TutorialSample)` returns the new
   step, where `TutorialSample` holds distance, dash count, damage flag, elapsed time and the attack
   in flight. It has no Unity types.

### 5. Offer and menu entry

1. In `MenuEntryPoint.Start()`: if `!Settings.TutorialCompleted` and this is not a launch-argument
   or editor round trip, show `TutorialOfferView.AskAsync()`.
   - Yes: `Load("Sandbox")` with the Tutorial tab.
   - No: set the flag, save, stay in the menu.
2. Add a "Sandbox" button to `StartMenuView`, next to the editor button.

### 6. Strings and docs

1. Keys `sandbox_*`, `menu_tutorial-offer_*` and `hint_sandbox_*` go into
   `DocsPublic/{en,ru}/game/*.yaml` per `Assets/Addressables/CLAUDE.md` (read it first). Then run
   the `localization-sync` skill.
2. Write `DocsPublic/{en,ru}/docs/1_game/13_sandbox.md` and add a tutorial / sandbox line to
   `3_controls.md`, following `DocsPublic/CLAUDE.md`.

## Verification

- **Pinpoint EditMode**:
  - new `TutorialProgressTests`;
  - moved `PanelSwipeMathTests` / `PanelSwipeStateTests` (the count must NOT drop; see the "test
    count moved the wrong way" memory);
  - `BH.SDK.Tests.ModelGenerationsTests`, `VersionedTypeRegistryTests`, `EnvelopeShapeTests`;
  - a new envelope test: a V1 `settings.json` migrates to `TutorialCompleted == false`.
- **Headless**: `dotnet test` on `BH.SDK.csproj`.
- **Pinpoint assemblies**: Services.Shared.Tests, Services.GameEditor.Tests, BH.SDK.Tests.
- **By hand**:
  1. Delete `settings.json`, or restore a 1.0.0 one. The menu shows the offer; "No" → a restart
     does not show it again.
  2. Reset the flag, "Yes" → the Sandbox opens on the Tutorial tab. Go through all 6 steps with the
     mouse; on an Android build, with touch.
  3. The Controls tab: switch Relative → Absolute; the avatar reacts without leaving the screen.
  4. Attacks: every pattern spawns; Clear empties the arena; immortal / lives and time scale work.
  5. Step 6 → the tutorial level loads, and exiting it returns to the Menu.
  6. The menu background arena looks and behaves exactly as before the move.
  7. The editor's side panels swipe exactly as before.

## Out of scope

- Authoring the actual content and track of the tutorial level (the author).
- An in-format trigger system (option D).
- Changing any control defaults.
- A changelog entry (it comes at release time).
