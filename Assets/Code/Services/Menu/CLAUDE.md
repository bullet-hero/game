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
  `BackgroundShapesService`, `MenuCameraService`, `MenuEntryPoint` as singletons, plus the settings
  ScriptableObjects (`BackgroundShapesService.Settings`, `MenuSettings`) via `RegisterInstance`.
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
- **`Views/LevelsView.cs`** — the level browser. Backed by `LevelsCache`/`LevelsExplorer` (both live
  in `Services.Root.Services`, shared/cached across scopes — this view only renders them, it doesn't
  own the fetch logic). Uses UI Toolkit `ListView` with `MenuSettings.LevelPreviewTemplate` as the
  per-row template. `_search` field's `SearchTextChanged` handler is currently a stub
  (`Debug.Log` only — not wired to actually filter `_listView`). Implements `ITickable` only to drive
  `LoadingImageView.Tick()` (a spinner) while visible.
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
- **`Services/BackgroundShapesService.cs`** — spawns `_settings.Total` random rotating shapes as
  decorative background (parented to `ObjectId.Camera` via `_builder.AddInframeShape`, so they
  render/move with the menu camera). They are drawn **bare and tinted**, picked at random out of
  `GameResources.ShapePresets`, and that is what makes this scene measure the right thing: the cost
  it exists to produce is fragment overdraw, and a textured quad's transparent padding is exactly
  what real geometry removed. A library that has not been generated yet resolves to
  `ShapeId.Null` — draws nothing, visible and harmless — rather than throwing, because the presets
  are generated output and a menu that cannot open is a bad way to learn that. The count is **split by render path**:
  `lengthOpaque` (700) shapes take the opaque path and `lengthTransparent` (300) the transparent
  one, **interleaved**, not split into two contiguous blocks: the layer is the loop index, so a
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
