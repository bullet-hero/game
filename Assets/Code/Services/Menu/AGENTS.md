# AGENTS.md - `Assets/Code/Services/Menu`

Read root `AGENTS.md` first - it carries the project-wide rules. This file is folder-local:
`Services.Menu`, the scope and screens of the main menu (start menu, level browser host, level
details, credits, exit confirmation, the background). Never depends on `GameEditor`/
`Services.GameEditor`.

## Folder index

- `MenuScope.cs` / `MenuEntryPoint.cs` / `MenuSettings.cs` - composition root; the entry point resets
  the camera, shows the start menu and asks the one-time tutorial offer.
- `Views/` - start menu, `LevelsView` (browser host), `LevelView` (play setup), `AchievementsView`
  over `AchievementRowFactory`, the two credits modals over `CreditRowFactory`, `ExitGameView`, the
  unmanaged `DeviceToastView` and `UpdateReadyView`.
- `Services/` - the background router and its two backgrounds (arena, shapes), the menu avatar,
  `MenuCameraService`.

## Invariants and traps

- **The two backgrounds are registered `AsSelf()` only** - their interfaces would let VContainer
  initialize and tick the one the player did not pick. `MenuBackgroundService` swaps them on `Tick`
  (Settings is opened FROM the menu); a background is switched, never rebuilt.
- **`MenuEntryPoint` and `MenuCameraService` both reset the camera on purpose** - remove neither
  without checking the other still covers re-entry.
- **The tutorial offer**: a No sets `UserSettings.TutorialCompleted`, a Yes opens the sandbox and
  leaves it unset; `GameData.TutorialOfferShown` keeps it to one ask a session.
- **`LevelView.Play` is the only path into gameplay from the menu.** The bot picker lives here and
  nowhere else (`LevelPlayerInfo.Bot`, per run); every enum dropdown is read back **by index**.
- **`LevelView` labels carry `runtime-text`, which is a marker, not a style** - `LevelViewStyle.uss`
  names their colour or they take the theme's dark default.
- **The game half of `LevelLicensesView` lists EVERY licensing asset** - narrowing it would mean
  opening `level.json`, which nothing on these screens may do.
- **`ExitGameView` passes `ManagedMode.View` explicitly** and quits through
  `ApplicationUtils.QuitAsync()` - no local `DelayFrame` here.
- **`DeviceToastView` and `UpdateReadyView` are the only unmanaged views** - no navigation stack, a
  Back never reaches them.
- **The arena claims a synthetic `LevelMetaInfo` only when none is valid, and clears it only while it
  is still its own**; `MenuAvatarService.AllowInput` is false so a click never walks the avatar.
- **The menu's bot is REACTIVE** (inframe hazards have no future): `ReflexProfile.MenuArena` with
  `RingSlots = 1`; `ReflexProfileTests` pins that `ReflexProfile.Game` never moves.
- **`BackgroundShapesService` is the overdraw stress scene**: shapes interleaved, never two blocks;
  the prefab's opaque/transparent pair differs from the class defaults; it calls
  `LevelPlayer.EnsureCapacity` itself because the menu loads no level.
- **Navigation**: `Manager.Show<T>()`/`Back()`/`Hide()` inside the scope, `ScopeManager.Load(...)`
  across scopes. Cancel bindings live from `ShowImpl` to `HideImpl` only. `GameData` is the only
  menu -> game channel.

## Docs

- `Docs/Architecture/MENU_SCREEN.md` - the composition root, every view, the conventions in full.
- `Docs/Issues/MENU_BACKGROUND_HISTORY.md` - what the menu draws behind its buttons: the design
  record, and §10 for the router, the arena, the menu avatar and the shapes as shipped.
- `Docs/Architecture/LEVEL_BROWSER.md` - the browser `LevelsView` hosts.
- `Assets/Code/Services/Shared/Arena/AGENTS.md` - the attack presets and their numbers.
