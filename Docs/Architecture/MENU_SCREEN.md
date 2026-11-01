# The main menu screen (`Services.Menu`)

Split out of `Assets/Code/Services/Menu/AGENTS.md`, which keeps the summary and links here.

`Services.Menu` (asmdef) is the VContainer scope + UI Toolkit screens for the **main menu / start
screen** (start menu, levels browser, level details, exit-game confirmation, animated background).
Depends on `Core`, `GamePlayer` (background rendering via `LevelPlayer`/`LevelStateBuilder`, camera
default transform), `Services.Shared`, `Services.Root`, `Shared`. Does NOT depend on
`GameEditor`/`Services.GameEditor` - this is the smallest of the three screen scopes.

What draws behind the buttons - the router, the arena, the shapes - is
`Docs/Issues/MENU_BACKGROUND_HISTORY.md`, §10 for the shipped services.

## Composition root

- `MenuScope.cs` - the `RootChildLifetimeScope` for this screen. Registers `GameCycleService`,
  `MenuAvatarService`, `MenuBackgroundService` and the two backgrounds it switches between,
  `MenuCameraService`, `MenuEntryPoint` as singletons, plus the settings ScriptableObjects
  (`BackgroundShapesService.Settings`, `ArenaSettings` (`Services.Shared.Arena`), `MenuSettings`) via
  `RegisterInstance`. **The two backgrounds are registered `AsSelf()` only** - registering their
  interfaces would let VContainer initialize and tick one the player did not pick.
  `ConfigureUI` wires **seven** managed views via `RegisterView` (visibility owned by `ViewManager`):
  `StartMenuView`, `ExitGameView`, `LevelsView`, `AchievementsView`, `LevelView` and the two credits
  modals, plus the
  two unmanaged ones, `DeviceToastView` and `UpdateReadyView`. `SettingsView` and `ErrorView` are not registered here - they
  live in `BH.Services.Root.Views` and are registered once, in `RootScope`.
- `MenuEntryPoint.cs` - `IStartable`. Applies `BH.Core.Utils.CameraMath.DefaultCameraTransform` to
  the scene camera, then shows `StartMenuView`. `Services/MenuCameraService.cs` (`MenuCameraService`,
  a trivial one-shot camera reset) does the exact same camera-transform reset and also runs on
  `Start()` - both exist because `LevelView`/`Game` playback can move the camera, so the reset needs
  to happen again whenever this scope is re-entered, not just once at entry-point start; don't remove
  either without checking the other still covers its case.
  It also asks the one-time TUTORIAL OFFER (`Services.Shared`'s `TutorialOfferView`) while
  `UserSettings.TutorialCompleted` is unset and no launch argument chose a destination: a No sets
  the flag, a Yes opens the sandbox and leaves it unset, `GameData.TutorialOfferShown` keeps it to
  one ask a session.
- `MenuSettings.cs` - single-field `ScriptableObject` (`LevelPreviewTemplate` - the row template
  `LevelsView` instantiates per list item). Registered once in `MenuScope`.

## Views

### `Views/StartMenuView.cs`

The landing screen: Story/Levels/Multiplayer/Editor/Sandbox/Achievements/Settings buttons. `Story`/`Multiplayer` click
handlers are empty stubs (features not built yet). `Editor` calls `_scopeManager.Load("Editor")`
directly (a scope swap, not a `Manager.Show`) since the in-game editor is a different
`LifetimeScope`, not another view in this scope. `Sandbox` does the same with `Load("Sandbox")`
(`Services.Sandbox`).

### `Views/LevelsView.cs` - the host of the level browser

The HOST of the level browser, not the browser. The browser itself is `Services.Shared`'s
`LevelBrowserView` over the shared `LevelBrowser.uxml`, instanced identically by the editor's Open
Level panel (`Docs/Architecture/LEVEL_BROWSER.md`). The two screens were once near-identical copies,
down to both having a `search` field whose handler was a `Debug.Log` - neither had ever filtered
anything. What is here is Back, the passphrase prompt, the spinner, and the one line that says what
choosing a row MEANS here (open `LevelView`); the editor's host says "open it for editing" instead,
and that is the whole difference between them - plus what DELETING one means.

A card's context menu (a hold, or a right click) offers Open and a red Delete; this host answers
`SetDeletePolicy` with `LevelsExplorer.IsRemovable` alone, where the editor's also refuses the level it
currently has open. `DeleteRequested` is confirmed through `LevelDeleteView` - the same window the
editor's Dangerous Zone opens, two toggles and all - and carried out by `LevelDeleteService`. No
passphrase is asked for: being able to read what is inside a level is not what decides whether its
owner may throw it away. Still backed by `LevelsCache`/`LevelsExplorer` (`Services.Root.Services`),
which own the fetch. Implements `ITickable` only to drive `LoadingImageView.Tick()` while visible.

### `Views/LevelView.cs` - level details and play setup

Logo, name, description, seed with its own Randomize/Clear pair - field-only, nothing commits until
Play; drawn via `SettingsGroup.GenerateSeed` so it can never hand back `LevelRules.NullSeed`,
life-count/speed options, checkpoints/auto-level toggles. Reads/writes
`GameData.MetaInfo`/`SetPlayerInfo`. `Play` commits the configured `LevelPlayerInfo` to `GameData`
then calls `_scopeManager.Load("Game")` - this is the only path into gameplay from the menu.

- **The bot picker sits here**, beside lives and speed and for the same reason: a run is the unit a
  player compares in, so which bot plays is a per-RUN choice and lives nowhere else
  (`LevelPlayerInfo.Bot`, not serialized). It is a `LocalizedEnumDropdown<BotKind>` read back **by
  index** - never by parsing the visible string, which stops being an enum name the moment the
  language changes. The editor's Play tab carries the twin of this dropdown; the editor's PREVIEW
  player is a bool instead, see `Docs/Bots/README.md` §2.
- **The music line names the resource, not the level** (`music-container`, filled from `Core`'s
  `ResourceCreditUtils`). Competitors state the musician on the card, and a modal alone is a click
  rather than a glance. Which record it names is decided BY THE RECORD -
  `ResourceMeta.ResourceFeatured` - because which track is "the music" is a fact of `level.json`,
  and nothing on this screen may open that file. A level holding exactly one audio record gets the
  line without the flag, which is what makes every level authored before the flag benefit. The row **hides itself when the line is
  empty**, exactly as the cover does, and `HideImpl` shows it again so the next level starts from a
  known state. The full credits stay in `LevelLicensesView`.
- **Both credit lines are CLICKABLE and LARGE** (authors 30px, music 24px - the most important facts
  on the card). Each name carries a bare `<link>` tag when its record holds an http(s) address
  (`ResourceCreditUtils.Link`; the music title carries `ResourceUrl`), and `OpenCreditLink` opens it
  on `PointerUpLinkTagEvent`. The tags carry no colour on purpose - the author asked for the lines to
  keep their look. The AI line has its own `.level-ai-line` at 18px.
- **The hero splits in half**: the cover and the two facts beside it (authors, age rating) take the
  top, the description takes the bottom, as two `flex-basis: 0` siblings rather than a percentage
  that stops being true when the window changes shape. The cover is sized by the height of ITS half
  and kept square, so it grows with the window and can never crowd out the facts - and a level with
  no cover has the `Image` hidden outright (`ShowImpl`), which is what keeps the facts at the top
  and leaves the description its half.
- **Both labels this screen fills carry `runtime-text` and therefore NO colour of their own**:
  `runtime-text` is a marker the localization audit reads, not a style, so `LevelViewStyle.uss` names
  their colour or they take the built-in theme's dark default.

### The credits modals

- **`Views/LevelAuthorsView.cs`** - who made the LEVEL: `LevelMeta.LevelAuthors`
  (mapping/design/timing). Kept apart from the Licenses modal on purpose - that one is about
  licensed works and who owns them, this one about who built the thing being played, and merging
  them buries the level's own authors under a wall of third-party pack credits. **Every localized
  spelling of a name is shown**, not just the one matching the current language: a handle written
  differently per script is still the same person asking to be credited.
- **`Views/LevelLicensesView.cs`** - who made the things a level is built OUT OF, in two sections
  and this order: the level's own custom resources (`LevelMeta.ResourcesMeta`, the attribution its
  author owes), then everything shipped with the game (`GameResourceMetaRegistry`, the attribution
  the game owes), each grouped Textures → Audios → Fonts. **The game half lists EVERY licensing
  asset**, not the ones this level happens to use: narrowing it would mean opening `level.json`, and
  `metadata.json` exists precisely so a level's presentation costs nothing to show. A modal
  (`ManagedMode.View`) rather than part of `LevelView`.
- **`Views/CreditRowFactory.cs`** - the shared row/header/link vocabulary of those two modals.
  They show different data, people vs. licensed works, but the same shape: a title, a details line,
  an openable url. One place for the shape is what stops the two from drifting into looking like
  different products.

### `Views/AchievementsView.cs` - the achievements of this build

Opened by the start menu's Achievements button, closed by Back like `LevelsView`. Reads
`Services.Root`'s `AchievementsService` and the root-registered `AchievementIconSet` only - it opens no
level and no statistics file. Rebuilt on every Show, and while shown on `AchievementsService.Changed`
and a language change; rows come from `AchievementRowFactory` (classes in `AchievementsStyle.uss`).
A secret entry stays secret until it unlocks. The subsystem: `Docs/Architecture/ACHIEVEMENTS.md`.

### `Views/ExitGameView.cs`

Quit confirmation modal, constructed with `ManagedMode.View` explicitly passed (not the default) -
check `View`'s base constructor if adding a similarly modal view elsewhere in this folder. `Quit`
calls `BH.Services.Shared.Utils.ApplicationUtils.QuitAsync()` - the `UniTask.DelayFrame(3)` Android
swapchain-update-bug workaround lives in that shared helper (also used by `Services.Game`'s
`GamePauseView` exit-game path); don't reintroduce a local delay here.

### `Views/DeviceToastView.cs`

The picture that flashes bottom right when the player switches control device, registered UNMANAGED
(`RegisterViewUnmanaged`) like `UpdateReadyView`: it belongs to no navigation
stack, nothing but its own timer shows it, and a Back press must never reach it. Its element lives
inside `StartMenuScreen.uxml`, which is what makes "the main menu and nowhere else" true with no
visibility rule - it appears and goes away with that screen. Which device is in use is
`Services.Root`'s `InterfaceDeviceService` (which also hides the mouse cursor while a pad leads); the
first answer of a session is never announced, so arriving with a mouse draws nothing.

### `Views/UpdateReadyView.cs`

The bottom-left bar of a store build saying an update is downloaded, with a button that restarts into
it. On every menu entry it awaits `Services.Shared`'s `StoreUpdates.Check` (null outside a store
build, which leaves it hidden); a first check may start the background download, a later entry finds
it waiting. Unmanaged for `DeviceToastView`'s reasons, and hidden by `display` rather than opacity
because a hidden button must not take a press. The store half is `SPECIFICS_LAYER.md`, "Google Play".

## Conventions specific to this screen

- **View → Manager navigation**: in-scope navigation between the four `View`s
  (`StartMenuView`/`LevelsView`/`LevelView`/`ExitGameView` plus the two credits modals) always goes
  through `Manager.Show<T>()`/`Manager.Back()`/`Hide()` - never construct or reference a sibling view
  directly. Cross-scope navigation (into the in-game editor or into gameplay) instead calls
  `ScopeManager.Load("Editor"|"Game")` (`Services.Root.Services`), bypassing `ViewManager` entirely
  since it's swapping the whole `LifetimeScope`, not a view within this one.
- **Cancel/Escape binding**: any view that should close on Cancel (`StartMenuView` opens
  `ExitGameView`, `LevelsView`/`ExitGameView` close themselves) subscribes
  `_keybindings.SubscribeCancelWindow(...)` in `ShowImpl` and disposes it in `HideImpl` - never
  subscribed for the view's whole lifetime, only while actually visible. Follow this pattern for any
  new cancel-sensitive view added here.
- **`GameData` is the only cross-screen state carrier** used in this folder - `LevelsView` sets
  `GameData.MetaInfo` on selection, `LevelView` reads it back and later calls
  `GameData.SetPlayerInfo(...)` before handing off to the `Game` scope. Don't invent a
  parallel channel for menu → game handoff data.
