# CLAUDE.md — Assets/Code/Services/Menu

This file is scoped to `Services.Menu` (asmdef), the VContainer scope + UI Toolkit screens for the
**main menu / start screen** (start menu, levels browser, level details, exit-game confirmation,
animated background). Depends on `Core`, `GamePlayer` (background rendering via `LevelPlayer`/
`LevelStateBuilder`, camera default transform), `Services.Shared`, `Services.Root`, `Shared`. Does
NOT depend on `GameEditor`/`Services.GameEditor` — this is the smallest of the three screen scopes.

Read root `CLAUDE.md` first for project-wide rules (code/text first, Unity assets only in small
reported edits, no `.asmdef` creation, English-only comments, UIToolkit `.uxml` yes/`.uss` no,
empty keyframe collections are valid data, etc.) — this file only adds folder-local context.

## Composition root

- `MenuScope.cs` — the `RootChildLifetimeScope` for this screen. Registers `KeybindingsService`,
  `MenuBackgroundService` and the two backgrounds it switches between, `GameCycleService`,
  `MenuAvatarService`, `MenuCameraService`, `MenuEntryPoint` as singletons, plus the settings
  ScriptableObjects (`BackgroundShapesService.Settings`, `BackgroundBotService.Settings`,
  `MenuSettings`) via `RegisterInstance`. **The two backgrounds are registered
  `AsSelf()` only** — registering their interfaces would let VContainer initialize and tick one the
  player did not pick.
  `ConfigureUI` wires **six** views via `RegisterView` (all managed — visibility owned by
  `ViewManager`, there is no `ViewsUnmanaged` split like `Services.GameEditor` has, because this
  screen has no nested/tab UI): the four local views below, plus `SettingsView` and `ErrorView` —
  both types now live in `BH.Services.Root.Views`, not in this folder or `Services.Shared`.
- `MenuEntryPoint.cs` — `IStartable`. Applies `BH.Core.Utils.CameraMath.DefaultCameraTransform` to the
  scene camera, then shows `StartMenuView`. `MenuCameraService` (in `Services/`) does the exact same
  camera-transform reset and also runs on `Start()` — both exist because `LevelView`/`Game` playback
  can move the camera, so the reset needs to happen again whenever this scope is re-entered, not just
  once at entry-point start; don't remove either without checking the other still covers its case.

## Files (all of them — this folder is small)

- **`Views/StartMenuView.cs`** — the landing screen: Story/Levels/Multiplayer/Editor/Settings
  buttons. `Story`/`Multiplayer` click handlers are empty stubs (features not built yet). `Editor`
  calls `_scopeManager.Load("Editor")` directly (a scope swap, not a `Manager.Show`) since the
  in-game editor is a different `LifetimeScope`, not another view in this scope.
- **`Views/LevelsView.cs`** — the HOST of the level browser, not the browser. The browser itself is
  `Services.Shared`'s `LevelBrowserView` over the shared `LevelBrowser.uxml`, instanced identically
  by the editor's Open Level panel — the two screens used to be near-identical copies, down to both
  having a `search` field whose handler was a `Debug.Log`. Neither had ever filtered anything.
  What is left here is Back, the passphrase prompt, the spinner, and the one line that says what
  choosing a row MEANS here (open `LevelView`); the editor's host says "open it for editing"
  instead, and that is the whole difference between them - plus, now, what DELETING one means.
  A card's context menu (a hold, or a right click) offers Open and a red Delete; this host answers
  `SetDeletePolicy` with `LevelsExplorer.IsWritable` alone, where the editor's also refuses the
  level it currently has open. `DeleteRequested` is confirmed through `LevelDeleteView` - the same
  window the editor's Dangerous Zone opens, two toggles and all - and carried out by
  `LevelDeleteService`. No passphrase is asked for: being able to read what is inside a level is
  not what decides whether its owner may throw it away. Still backed by
  `LevelsCache`/`LevelsExplorer` (`Services.Root.Services`), which own the fetch. Implements
  `ITickable` only to drive `LoadingImageView.Tick()` while visible.
- **`Views/LevelView.cs`** — level details/play-setup screen (logo, name, description, seed with its
  own Randomize/Clear pair — field-only, nothing commits until Play; drawn via
  `SettingsGroup.GenerateSeed` so it can never hand back `LevelRules.NullSeed`, life-count/
  speed options, checkpoints/auto-level toggles). Reads/writes `GameData.MetaInfo`/`SetPlayerInfo`.
  `Play` commits the configured `LevelPlayerInfo` to `GameData` then calls
  `_scopeManager.Load("Game")` — this is the only path into gameplay from the menu.
  **The bot picker sits here**, beside lives and speed and for the same reason: a run is the unit a
  player compares in, so which bot plays is a per-RUN choice and lives nowhere else
  (`LevelPlayerInfo.Bot`, not serialized). It is a `LocalizedEnumDropdown<BotKind>` read back **by
  index** — never by parsing the visible string, which stops being an enum name the moment the
  language changes. The editor's Play tab carries the twin of this dropdown; the editor's PREVIEW
  player is a bool instead, see `Docs/Bots/README.md` §2.
  **The music line names the resource, not the level** (`music-container`, filled from `Core`'s
  `ResourceCreditUtils`). Competitors state the musician on the card and this screen only had the
  modal, which is a click rather than a glance. Which record it names is decided BY THE RECORD -
  `ResourceMeta.ResourceFeatured` - because which track is "the music" is a fact of `level.json`,
  and nothing on this screen may open that file. A level holding exactly one audio record gets the
  line without the flag, which is what makes every level authored before the flag benefit. The row
  **hides itself when the line is empty**, exactly as the cover does, and `HideImpl` shows it again
  so the next level starts from a known state. The full credits stay in `LevelLicensesView`.
  **The hero splits in half**: the cover and the two facts beside it (authors, age rating) take the
  top, the description takes the bottom, as two `flex-basis: 0` siblings rather than a percentage
  that stops being true when the window changes shape. The cover is sized by the height of ITS half
  and kept square, so it grows with the window and can never crowd out the facts - and a level with
  no cover has the `Image` hidden outright (`ShowImpl`), which is what keeps the facts at the top
  and leaves the description its half. Both labels this screen fills carry `runtime-text` and
  therefore NO colour of their own: `runtime-text` is a marker the localization audit reads, not a
  style, so `LevelViewStyle.uss` names their colour or they take the built-in theme's dark default.
- **`Views/LevelAuthorsView.cs`** — who made the LEVEL: `LevelMeta.LevelAuthors`
  (mapping/design/timing). Kept apart from the Licenses modal on purpose — that one is about
  licensed works and who owns them, this one about who built the thing being played, and merging
  them buries the level's own authors under a wall of third-party pack credits. **Every localized
  spelling of a name is shown**, not just the one matching the current language: a handle written
  differently per script is still the same person asking to be credited.
- **`Views/LevelLicensesView.cs`** — who made the things a level is built OUT OF, in two sections
  and this order: the level's own custom resources (`LevelMeta.ResourcesMeta`, the attribution its
  author owes), then everything shipped with the game (`GameResourceMetaRegistry`, the attribution
  the game owes), each grouped Textures → Audios → Fonts. **The game half lists EVERY licensing
  asset**, not the ones this level happens to use: narrowing it would mean opening `level.json`, and
  `metadata.json` exists precisely so a level's presentation costs nothing to show. A modal
  (`ManagedMode.View`) rather than part of `LevelView`.
- **`Views/CreditRowFactory.cs`** — the shared row/header/link vocabulary of those two modals.
  They show different data, people vs. licensed works, but the same shape: a title, a details line,
  an openable url. One place for the shape is what stops the two from drifting into looking like
  different products.
- **`Views/ExitGameView.cs`** — quit confirmation modal, constructed with `ManagedMode.View`
  explicitly passed (not the default) — check `View`'s base constructor if adding a similarly modal
  view elsewhere in this folder. `Quit` now just calls `BH.Services.Shared.Utils.ApplicationUtils
  .QuitAsync()` — the `UniTask.DelayFrame(3)` Android swapchain-update-bug workaround moved into
  that shared helper (also used by `Services.Game`'s `GamePauseView` exit-game path), don't
  reintroduce a local delay here.
- **`Services/MenuCameraService.cs`** — see MenuEntryPoint note above; trivial, one-shot camera reset.

### The background is a choice, and the default plays itself

`GamePlayer.Tests`' `ReflexProfileTests` pins that `ReflexProfile.Game` did not move when
`MenuArena` was added — the menu's tuning must never reach a real run.

`UserSettings.Interface.MenuBackground` (SDK `MenuBackgroundKind`: `None`/`Shapes`/`Bot`, default
**`Bot`**) picks what draws behind the buttons. The design record is
`Docs/Issues/MENU_BACKGROUND_HISTORY.md`; read it before changing any of this.

- **`Services/MenuBackgroundService.cs`** — the router. Compares the setting against what is live
  **every `Tick`** and swaps, which is needed rather than tidy: Settings is opened FROM the menu, so
  a mode picked in the dropdown has to land while the dropdown is still on screen. Same shape
  `SafeAreaService` uses. A background is **switched**, never rebuilt — `IMenuBackground` is
  `Activate`/`Deactivate`/`Tick`, and whatever an implementation allocated for itself is taken once
  and kept for the session.
- **`Services/BackgroundBotService.cs`** — the arena, and the project's demo of an **inframe level**:
  hazards are inframe objects carrying a real `ColliderId`, emitted while the player watches, with no
  file and no authored content anywhere. It loads an EMPTY level all the same, and only for the
  avatar — `PlayerService.AllowInput` (without which `BaseAvatarService` never asks the bot for a
  frame), `LevelSimulated`, an advancing clock, and `AddLevel`'s `AddCompositeShapes`, which is what
  registers every shape preset's triangles and therefore what makes a preset `ShapeId` usable as a
  hitbox. All four come from `_data.levelInitialized`, and `InitLevel` is the only thing that sets it.
  **No loop range**: a wrap moves the playhead backwards, and a monotonic clock at 60 fps takes hours
  to reach `MaxFrameDuration`. It also owns the hazard pool, the one Burst motion job and the
  `IHazardSpawner` the attacks call. **Two rules about `GameData`**: it claims a synthetic
  `LevelMetaInfo` only when none is valid, and clears one only when the live meta is still its own —
  `LevelView.Close` records what forgetting that costs.
- **`Services/MenuAvatarService.cs`** — `GameAvatarService` minus checkpoints and respawn.
  `ActiveBot` is the constant `BotKind.Reflex` (the arena is not a launch and offers no choice) and
  `AllowInput` is **false**, which is what stops the click that opens Settings from also walking the
  avatar. It needs no gate of its own: the only level the menu ever loads is the arena's, so with any
  other background selected `PlayerService` raises none of the events it subscribes to.
- **`Services/Attacks/`** — one spawn pattern per file (`Volley`, `Rain`, `Aimed`, `Bloom`, `Sweep`,
  `ClosingRing` — the last is the only one with **no walking answer**: it grows past the screen edge,
  so the rim sweeps every point and the sole exit is a dash INWARD through it, on the dash's own
  invulnerability),
  `MenuAttackTuning` (the numbers they share), `MenuAttackDirector` (pacing — pure, no `UnityEngine`,
  and the one piece covered by tests). **An attack owns no motion at all**: every hazard is the same
  `Models/MenuHazard` entry — velocity, angular velocity, a size ramp, a lifetime, a colour — so one
  job moves all of them and the per-frame cost is independent of how many kinds exist.
- **Speed is per preset and ABSOLUTE (world units a second), never a shared "seconds to cross".**
  That was tried and is wrong: it makes a crossing take the same TIME whatever the distance, so an
  aimed shot travelled as fast as a volley crossing the whole arena. What bounds a speed is the
  DIRECTION of the escape — a volley and rain are left sideways and may outpace the avatar's 10 a
  second, while an aimed shot and both rings are races against the hazard itself and stay well under
  it.
- **A hazard fades in and out over 0.1 s; its hitbox does not.** Only the alpha moves — a collider
  that appeared a tenth of a second before it could be seen is the unfair moment the arena is tuned
  against. The fade is what `Core`'s `ShapeInstancesGroup.SetInframeColor` exists for: an inframe
  object holds one keyframe per field, so anything that changes over time is written from outside
  every frame, exactly like its transform.
- **The bot in the menu is REACTIVE, not predictive, and every number above is tuned around it.** An
  inframe object holds one keyframe per field, so it stands in the same place in every built future
  frame and the reflex ring sees K identical snapshots. That is why the menu runs
  `ReflexProfile.MenuArena` (`RingSlots = 1`, so no future frame is ever built), why hazards are slow
  and sparse, why the concurrency cap is hard, why `Aimed` is the slowest preset, and why `Bloom`
  exists at all — a ring growing from a point is the one hazard that needs no lead time to leave.
  A hit is decorative: `LifeCount` is 0 (`Immortality`) and nothing subscribes to `GameDeath`.
- **`Services/BackgroundShapesService.cs`** — spawns `_settings.Total` random rotating shapes as
  decorative background (parented to `ObjectId.Camera` via `_builder.AddInframeShape`, so they
  render/move with the menu camera). They are drawn **bare and tinted**, picked at random out of
  `GameResources.ShapePresets`, and that is what makes this scene measure the right thing: the cost
  it exists to produce is fragment overdraw, and a textured quad's transparent padding is exactly
  what real geometry removed. A library that has not been generated yet resolves to
  `ShapeId.Null` — draws nothing, visible and harmless — rather than throwing, because the presets
  are generated output and a menu that cannot open is a bad way to learn that. It is **no longer the
  default** — `MenuBackgroundKind.Bot` is — and stays reachable through the dropdown because it is
  the project's standing overdraw stress scene. The count is **split by render path**:
  `lengthOpaque` and `lengthTransparent` take the opaque and transparent paths; the class defaults
  are 700/300 but the shipped `MenuScope.prefab` currently carries **0/1000**, so read the prefab
  before quoting a ratio. They are **interleaved**, not split into two contiguous blocks: the layer is the loop index, so a
  contiguous split would draw every opaque shape in front of every transparent one — the most
  favourable order early-Z can possibly get, and nothing a real level reproduces. The interleave
  is Knuth's selection sampling (`_random.NextFloat() * remainingTotal < remainingOpaque`), which
  still lands on exactly `lengthOpaque` opaque shapes. This is the project's standing
  overdraw stress scene, which is why the ratio is a dialable pair here rather than one number —
  see `GamePlayer`'s CLAUDE.md, "The opaque/transparent split". The opaque half is generated at
  **alpha 1** on purpose: an opaque material does not blend, so a lower authored alpha would be
  ignored at draw time and the stored colour would be a lie. Pool sizing is its own job here: the
  menu loads no level, so `PlayerService`'s preallocation never runs, and `Create` therefore calls
  `LevelPlayer.EnsureCapacity` itself with the counts it is about to spawn — without that the pools
  discovered the background one frame after it existed, costing a reallocation plus a "grown
  mid-playback" warning on every entry into the menu. Subclasses `BaseInframeService`
  (`Services.Root.Utils`) — same base class `Services.GameEditor`'s selection/camera-bounds overlays
  use — implements `Create`/`Update`/`Destroy` against `LevelState`/`LevelFrameState`, with the
  actual per-shape rotation done in a Burst `IJobParallelFor`. `Transform`/rotation math here follows
  the same `defaults.xxx`-fallback convention documented in root CLAUDE.md, even though every shape
  here always sets an explicit transform (no empty-keyframe case in practice, but the type still
  flows through `RectTransform2D`/`FrameMath`-adjacent code).
- **`MenuSettings.cs`** — single-field `ScriptableObject` (`LevelPreviewTemplate` — the row template
  `LevelsView` instantiates per list item). Registered once in `MenuScope`.
- **`Views/DeviceToastView.cs`** — the picture that flashes bottom right when the player switches
  control device, and the only thing in this folder that is registered UNMANAGED
  (`RegisterViewUnmanaged`): it belongs to no navigation stack, nothing but its own timer shows it,
  and a Back press must never reach it. Its element lives inside `StartMenuScreen.uxml`, which is
  what makes "the main menu and nowhere else" true with no visibility rule — it appears and goes
  away with that screen. Which device is in use is `Services.Root`'s `InterfaceDeviceService`
  (which also hides the mouse cursor while a pad leads); the first answer of a session is never
  announced, so arriving with a mouse draws nothing.
- **`MenuEntryPoint.cs`** — see Composition root above.
- **`MenuScope.cs`** — see Composition root above.

## Conventions specific to this folder

- **View → Manager navigation**: in-scope navigation between the four `View`s
  (`StartMenuView`/`LevelsView`/`LevelView`/`ExitGameView` plus the two credits modals) always goes through
  `Manager.Show<T>()`/`Manager.Back()`/`Hide()` — never construct or reference a sibling view
  directly. Cross-scope navigation (into the in-game editor or into gameplay) instead calls
  `ScopeManager.Load("Editor"|"Game")` (`Services.Root.Services`), bypassing `ViewManager` entirely
  since it's swapping the whole `LifetimeScope`, not a view within this one.
- **Cancel/Escape binding**: any view that should close on Cancel (`StartMenuView` opens
  `ExitGameView`, `LevelsView`/`ExitGameView` close themselves) subscribes
  `_keybindings.SubscribeCancel(...)` in `ShowImpl` and disposes it in `HideImpl` — never subscribed
  for the view's whole lifetime, only while actually visible. Follow this pattern for any new
  cancel-sensitive view added here.
- **`GameData` is the only cross-screen state carrier** used in this folder — `LevelsView` sets
  `GameData.MetaInfo` on selection, `LevelView` reads it back and later calls
  `GameData.SetPlayerInfo(...)` before handing off to the `Game` scope. Don't invent a
  parallel channel for menu → game handoff data.
