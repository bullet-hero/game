# CLAUDE.md — Assets/Code/Services/Root

This file is scoped to `Services.Root` (asmdef), the **persistent root composition layer**: the
`LifetimeScope` that lives for the whole app session, app-wide singletons (resource/level loading,
the frame-simulation driver, logging, screen switching), and the shared base classes every other
`Services.*` scope's "inframe" per-frame services derive from. It depends on `Core`, `GamePlayer`,
`Services.Shared`, `Shared`, plus `BulletHeroSDK` (`BH.SDK.*`) for serialization/level models.

Read root `CLAUDE.md` first for project-wide rules (code/text first, Unity assets only in small
reported edits, no `.asmdef` creation, English-only comments, UIToolkit `.uxml` and `.uss` both editable (placement decided by scope, root Rule 6),
empty keyframe collections are valid data, etc.) — this file only adds folder-local context.

## Composition root

- `RootScope.cs` — the actual persistent root `LifetimeScope` (not a `RootChildLifetimeScope` —
  this is the scope every child scope is created *from*). Registers `ErrorReportService` **first**,
  deliberately — its exception hooks must be wired before any other container member's
  `Initialize`/`Start` gets a chance to throw (see "Error reporting" below). After that, roughly in
  this order:
  - **the serialized asset refs**, `RegisterInstance`d for everything downstream to inject:
    `PlayData`, `SerializationSettings`, `ViewManagerConfig`, `Camera`, `Volume`, `PanelSettings`,
    `UserLoggerSettings`, `LevelPlayerSettings`, `ScopeManagerSettings`, `ResourceSettings`,
    `GameResources`, `AvatarSettings`, `ReflexBotSettings`, and the single `BuildSpec` — that last
    one is not a convenience, it is the whole asset-exclusion mechanism (root CLAUDE.md, "Build
    specifications"). `AvatarSettings` moved here from being registered per-scope in
    `Services.Game`, so every screen shares one instance.
  - **loading/serialization**: `SerializationService`, `LoadingScreenService`, `BusyGateService`
    (both `Services.Shared.Progress`), `FileLoaderService`/`LevelLoaderService`/`LevelStateBuilder`/
    `PrefabMaterializer`/`ResourceManager`/`RegistryManager`/`GameResourceMetaRegistry`/
    `FontCharacterCache` (all `BH.Core.Services`), `InframeObjectIdPool`/`InframeEffectIdPool`
    (`BH.Core.Services.Pools` — they replaced the old single `LevelStateInframePool`),
    `LocalizationService` (the LEVEL's own inline strings, not the UI's) and `BuildSpecService`.
  - **simulation and control**: `LevelPlayer`/`PlayerService`, `BotService` (`AsSelf()` only, see
    `Services/Bots/` below), `InframeAvatarService`, `ControlService` and `InframeCursorService`.
  - **content and browsing**: `LevelsCache`/`LevelsExplorer`, `LevelProtectionService`, and the
    device-wide libraries `ThemeLibraryService`/`EffectLibraryService`/`ShapeLibraryService`/
    `ColliderLibraryService`/`PrefabLibraryService` (see below).
  - **presentation and app state**: `ViewManager`/`UserLogger`, the single `GameData` instance
    (`RegisterInstance`, shared app-wide mutable state — namespace `BH.Services.Shared`),
    `OverlayUIPanelService`, `SafeAreaService`, `ScopeManager`, `CameraColorService`,
    `AntiAliasingApplier`, `LocalizationTextService`/`LocalizedBinder`, `SettingsApplier`,
    `HintService`, and `RootEntryPoint` last.
  - **a few `UserSettings` sub-objects are `RegisterInstance`d by reference** —
    `Settings.Graphics.Textures`, `Settings.General`, `Settings.GameEditor` — so a consumer reads
    the live group rather than a copy taken at boot.
- `RootEntryPoint.cs` — `IAsyncStartable`: on boot, loads `UserSettings` from disk (creating a
  default file if missing) into `GameData.PullSettings`, calls `PlayerService.InitGame()`, sets
  `GameData.RootEnabled = true`, then `ScopeManager.Boot()` to load the first screen. `Dispose`
  mirrors this in reverse (`RootEnabled = false`, `PlayerService.DisposeGame()`).
- **`RootScope.Awake` builds the app's ONE `PanelRenderer`**, from `Assets/UI Toolkit/UXML/Root.uxml`,
  and waits for its tree before calling `Build()` — which is why `RootEntryPoint` (and with it
  `ScopeManager.Boot`) starts a frame or two into the run. Order inside `Awake` is load-bearing:
  `OverlayUIPanelService` is constructed and initialized BY HAND first, because the panel must have a
  target texture before the component exists, and only then handed to the container as an instance
  (its `Initialize` is idempotent for exactly that second call). `Root.uxml` is two sibling hosts in a
  fixed order — `screen-host` (where a screen's subtree goes) and `overlay-host` after it (loading,
  error, hints, stats).
- **`RootScope.ConfigureSharedUI`** registers everything that is every screen's and no screen's:
  `KeybindingsService`, the nine `Controls*View` panels, `KeybindingsView`, `SettingsView`,
  `ErrorView`, `StatsOverlayView`, `LoadingScreenView`, the two hint surfaces and `HintRouter`. All of
  it used to be registered three times over, once per screen scope, against three copies of the same
  markup in `MenuRoot`/`GameRoot`/`EditorRoot.uxml`.
- `Utils/RootChildLifetimeScope.cs` — the abstract base every screen scope (`MenuScope`,
  `GameScope`, `EditorScope` in their own `Services.*` assemblies) derives from. It builds no panel
  any more: it creates a `SimpleUITK` `ViewLayer` — the screen's own `VisualTreeAsset` instantiated
  into `screen-host` — registers `RootChildService`, then hands off to the subclass's
  `ConfigureChild(builder, layer)`, which resolves its elements from `layer.Root`. The layer is marked
  `safe-area-bleed`, since the safe-area walk stops at the first element it insets and a layer taking
  the inset itself would move every screen inside it twice.
- `Services/OverlayUIPanelService.cs` — **the UI is not a screen-space overlay panel; it renders into a
  render texture this service owns**, and `Shared`'s `OverlayUICompositeFeature` composites that texture
  over the finished frame. Constructed and initialized in `RootScope.Awake` **before the panel exists**,
  then registered as an instance: the target must be there before the `PanelRenderer` is, or the panel
  spends its first frames rendering into nothing. Read the service's header for the reason
  it exists at all — UI Toolkit's rendering is broken in the presence of URP post-processing (Bloom most
  sharply) and *no* overlay-panel configuration survives it. Three things here are requirements, not
  choices: the texture carries a **depth-stencil** buffer (the stencil is what a `ScrollView` clips
  with), it is exactly screen-sized (so the screen-to-panel input mapping stays the identity and text
  stays crisp), and the panel is switched to **clearing** it (`clearColor` is off in
  `PanelSettings.asset`, correct for an overlay panel, but in a texture it would accumulate every past
  frame). `PanelSettings` is one shared asset, so `Dispose` restores every field this service touched.
- `Services/OrientationService.cs` — the sibling of `SafeAreaService`, taking its roots the same way
  and marking the same element. It does two jobs deliberately kept apart: on a phone it WRITES the
  axis lock (`Screen.autorotateTo*` + `AutoRotation` — never a concrete member, which would pin a
  handedness), and everywhere it MEASURES the aspect and marks the panel root `.portrait` or
  `.landscape`, so a narrow desktop window gets the portrait layout with nothing actuated. Unlike its
  neighbour it gates every write on a change, because writing `Screen.orientation` on Android can
  force a configuration change and a surface recreation — the header says so, since the file beside
  it says the opposite for the opposite reason. Boot is the first tick rather than an
  `IInitializable`; `Capture`/`Restore` follow `AntiAliasingApplier` so an Editor session never leaves
  the device turned. Which context is live is pushed by `RootChildService`, exactly as
  `ShortcutContext` is.
- `Services/DisplayApplier.cs` — window mode, window resolution and render scale, applied and
  restored by `SettingsApplier` the way `AntiAliasingApplier` is. It is the ONLY writer of the URP
  asset's render scale: that job moved here whole rather than gaining a second owner, and
  `LevelPlayerSettings`' per-device value and the player's own COMPOSE by multiplication. Window mode
  and resolution get no restore — the render scale is a shared project asset that outlives Play mode,
  the window is the player's own.
- `Services/AudioApplier.cs` — the third of that shape, and it exists because **nothing read
  `UserSettings.Audio` at all**: the three sliders wrote `settings.json`, the file kept the value
  across sessions, and not one of them reached a decibel. Master goes to `AudioListener.volume`
  (captured and restored, since it survives exiting Play mode); Game goes to
  `LevelPlayer.GameVolume`, which MULTIPLIES into the per-track volume `BuildAudioJob` computes
  — a write there would discard the level's own authored `Volume` keyframes. **UI is deliberately
  not wired**: the game plays no interface sounds yet, so there is nothing for it to attenuate.
- `Services/SafeAreaService.cs` — insets **every** screen from `Screen.safeArea`, so a new screen
  cannot be written that lays out under a cutout. `RootViewsService` registers the one panel root
  once per session, which is why no screen scope mentions it. **Every inset is a margin, never a padding** — Yoga
  lays an absolutely positioned child out against the parent's border box and ignores its padding,
  and every direct child of a screen root here is absolute, so a root padding is a silent no-op. The
  service walks down from the root making one three-way decision per element: unmarked → inset by
  margin and stop; `safe-area-bleed` → do not inset, recurse into its children (a background, or a
  transparent `TemplateContainer` passing the inset through); `safe-area-ignore` → leave the subtree
  alone (a coordinate surface like `input-camera` or the context-menu backdrop). Re-applies every
  frame behind `ApplyEveryFrame`, and prints one diagnostic line per screen behind `LogFirstApply`.
  Every edge is floored at `SafeAreaInsets.MinInset` (12 panel points) as a MAXIMUM against the
  cutout, never a sum — which is what gives PC, where no cutout is ever reported, a base safe zone
  from the same code path. Math lives in `Services.Shared`'s `SafeAreaInsets`. See root `CLAUDE.md`,
  "Safe area".
- **UI clipping is not a UI-layer problem, and no sweep belongs here.** `Utils/PanelClipFix.cs` used to
  clear `UsageHints.GroupTransform` off every `ScrollView`, per screen and again per popup click; it is
  deleted along with `Shared`'s `ClearGroupTransform*` helpers. The hint was never the cause, and such a
  pass cannot win: the hint is re-applied by controls this project does not own, and a rounded corner
  picks the stencil path regardless of any hint — which is why the same dropdown worked or broke
  seemingly at random.
- `Services/RootChildService.cs` — `IInitializable`/`IDisposable` companion `RootChildLifetimeScope`
  always registers, and it now owns only what is genuinely per-screen: on `Initialize` it points
  `KeybindingsService` at this screen's `ShortcutContext` (before the views, so a view subscribing to
  its own shortcut finds the dispatcher already pointed here) and registers this screen's views
  through `ViewLayer.Register`; on `Dispose` it disposes the layer and puts the context back to
  `Global`. **`ViewLayer.Register` skips a view that already has a manager** — VContainer merges the
  parent container's collection into the child's, so the list a screen is handed includes every
  app-wide view registered before it.
- `Services/RootViewsService.cs` — the screen-INDEPENDENT half of the above, done once: it hands the
  panel root to `ControlService` and `SafeAreaService`, and registers the app-wide views with NO
  owner, which is what keeps `ViewLayer.Dispose` (`ClearOwner`) from taking Settings or the loading
  screen down with a screen. Its own `Dispose` is a full `ViewManager.Clear()`, correct because by
  then the app itself is going away.

## Hints (the `?` buttons)

A help affordance that reaches every screen, including the shared Settings screen. Three pieces,
split across two assemblies for one reason each:

- **`Services.Shared`'s `Elements/`** owns the two UXML controls, `HintTooltipButton` and
  `HintWindowButton` (`[UxmlElement]`, one `key` attribute holding the FULL localization key), the
  bubbling `HintRequestEvent` they raise, and `LongHoverGesture`. They live there rather than here
  because both this assembly and every screen's uxml must reach them, and `Services.Shared` is what
  everything already references - no new asmdef, no asmdef edit.
- **`Services/HintService.cs`** (registered in `RootScope`, app-wide) resolves a key to text.
- **`Services/HintRouter.cs`** + **`ViewsUnmanaged/HintTooltipView.cs`/`HintWindowView.cs`**
  (registered once in `RootScope`, in the panel's `overlay-host`) show it.

**The window navigates, and the body is selectable.** `HintWindowView` listens for
`PointerUpLinkTagEvent`, so a `<link="key">` inside a body opens that key - which is what makes the
author's guide (`Services.GameEditor`'s `GuideCatalog`) 26 cross-referenced articles rather than 26
dead ends. The open is deferred by one frame on purpose: the click arrives while the text element is
still laid out around the link that produced it. Selection is on because a hint is reference text and
has to be copyable, and the selection colour is `HintStyle.uss`' `--unity-selection-color`
(`--color-btn-background-focused` at a third of its strength) - UI Toolkit's stock blue swallows the
text under it on the first click. It used to be written from C# through
`ITextSelection.selectionColor`, which is deprecated in favour of exactly that property; what stays
in code is `isSelectable`, which has no USS property of its own.

**Body text is written to `Assets/Addressables/TEXT-STYLE.md`**, which owns the five labelled
paragraph kinds, the eight colours and the measured list of rich-text tags that actually work.
`<font>` is not one of them.

**Two element types rather than one with a `kind` attribute**, because the two surfaces were asked
for as two things that never turn into each other. The split also makes which surface a `?` opens
readable in the UXML tag, and lets each type carry its own icon through its own USS class.

**The request BUBBLES; the service never queries the tree.** The editor is full of pooled and
per-opening-cloned subtrees (`RawFieldFactory` rows, `RawAddView`'s regenerated fields, every
`UXML/Utils/*Item.uxml` row, the timeline drawers' pools, `ContextMenuView`'s rented buttons, every
search cell). A one-shot `root.Query<...>()` at `Initialize` sees none of them, and re-querying per
rebind would push hint wiring into every view's bind path. A button registers one handler on ITSELF
in its own constructor, so it works the instant it exists; the event then reaches the panel root,
where ONE registration covers every screen and all 22+ modals, since they are all siblings there.

**`GetTableEntry`, never `GetLocalizedString`** - this is the project's first key-name-to-string
path in C# at all, every other UI string being bound in UXML by numeric entry id.
`LocalizedStringDatabase` substitutes its `NoTranslationFoundMessage` for a missing key and NEVER
returns null, so an `IsNullOrEmpty` check would ship "No translation found for '...'" as if it were
the hint. `result.Entry == null` is the only honest miss. `GetTableEntry` is synchronous and returns
a `TableEntryResult` rather than an `AsyncOperationHandle`, which is what keeps it compiling without
the `Unity.ResourceManager` reference this assembly deliberately lacks - the same constraint
`SettingsApplier.ApplyUnityLocale` documents. Missing keys warn once per key and show
`missing hint: <key>` rather than an empty surface.

**Nothing is cached.** A cache would need invalidating whenever `SettingsApplier` moves
`SelectedLocale`, and the language dropdown sits on the very screen a hint can be open over. The
visible consequence: change language with a hint window open and its text stays stale until it is
reopened.

**Registered once in `RootScope`, so the hint elements live in `Root.uxml` and every screen inherits
them** - which is what `StatsOverlayView` and the loading screen get from the same arrangement.
`UXML/Root/HintWindow.uxml` and `HintTooltip.uxml` are instanced in `Root.uxml`'s `overlay-host`
as `hint-window-container`/`hint-tooltip-container`. The containers are named `*-container`
on purpose: `<ui:Instance name="x">` names the TemplateContainer, and `Q("x")` would then hand each
view the container instead of the backdrop inside it, breaking every `evt.target == Root` dismissal
check. They sit above every screen and modal but BELOW `error-screen`.

**The tooltip's backdrop does not pick, and the window's does.** That is the whole difference between
a menu and a tooltip: a modal earns the right to swallow the press that closes it, a tooltip does
not - hovering a `?` on the way to a button must not cost that button its click. `HintRouter` watches
presses and pointer moves on the panel root instead, in TrickleDown, consuming nothing.

Placement is `Services.Shared`'s `AnchoredPopupLayoutMath` (moved out of `Services.GameEditor` when
this needed it, since Root sits below that assembly). It flips at a screen edge rather than sliding;
`HintTooltipView` then lifts a vertical flip by the anchor's own height, because the shared math
flips around a POINT and a tooltip is anchored to a RECT.

Keys follow `LocalizationKeyFormat` (`BH.Shared.Utils`): `<scope>_<domain>_<key>`, at least three
segments, single `_`, kebab-case inside one. A window derives `_header`/`_body` from its base key; a
tooltip is the key itself. `Services.Editor`'s `HintKeyValidator` (`Tools/Localization/Validate Hint
Keys`) checks every authored key and catches a key used as both kinds.

## Views/

New folder, `Assets/Code/Services/Root/Views/` — two screens shared by every `Services.*` scope,
moved here from `Services.Shared` (`SettingsView`) or introduced fresh (`ErrorView`):

- `Views/SettingsView.cs` — the shared full-screen Settings UI. **One instance for the session**,
  registered in `RootScope.ConfigureSharedUI` against `Root.uxml`'s own `settings-screen`, so the
  Settings the pause menu opens is the very same object the main menu opens; it used to be registered
  three times, once per screen scope. Its `UserSettings` field-binding logic
  (`Utils/SettingsValues.cs`) still lives in `Services.Shared`.
- `Views/ErrorView.cs` — crash/error overlay, shown via `ErrorReportService.OnError`; lets the player
  copy/save a report or open the reports folder. Registered the same way as `SettingsView`, in the
  panel's `overlay-host` so it draws above every screen.
- `Views/Keybindings/KeybindingsView.cs` — the Settings screen's Keybindings tab. Its rows are
  built in CODE from `ShortcutCatalog`, not laid out in `.uxml`, for the reason
  `ControlsPriorityView` builds its list the same way: the catalog decides how many there are, so a
  hand-written row per shortcut would be a second place to keep in step and would go stale the first
  time a shortcut is added. It derives from `View` rather than from `BaseControlsPanelView` even
  though the two want almost the same contract, and that is not cosmetic — the base hard-codes its
  settings to `GameData.Settings.Controls` and calls `ControlService.ResetSession()` inside every
  write, which a keybinding edit has no business doing.
- `Views/Controls/` — the Settings screen's Controls tab, **seven panels rather than one view**:
  `BaseControlsPanelView`/`BaseControlsDevicePanelView` plus `ControlsCommonView`,
  `ControlsPriorityView`, `ControlsActiveView`, the four device groups
  (`ControlsKeyboardMouseView`/`ControlsTouchscreenView`/`ControlsGamepadView`/
  `ControlsDeviceGyroView`), `ControlsUnsupportedView` and the `ControlsDeviceView` host. The split
  is not cosmetic: the settings tree really is that many independent groups, and one 800-line view
  binding all of them made the per-device parts impossible to find and impossible to show
  conditionally without a switch per field. Two rules every panel follows, each because breaking it
  produces a SILENT bug — **`Write()` ignores edits made while pushing** (dropdowns have no
  `SetValueWithoutNotify` for their string value, so a push would otherwise write the pushed value
  back into the model as if the player had typed it), and **`MarkChanged()` resets the control
  session** (recency, the cursor and every driver's gesture state are derived from these settings, so
  a changed mode has to start from a clean slate). Panels never save: they raise `OnAnyChanged` and
  `SettingsView` debounces the one write, the same contract `SettingsValues` has. All of them are
  registered once in `RootScope`, like `SettingsView` itself.

## ViewsUnmanaged/

- `ViewsUnmanaged/StatsOverlayView.cs` — the diagnostics readout (frame timings always, then
  per-frame buffer usage, level size and process memory each behind their own
  `UserSettings.Interface` switch) drawn over *every* screen. Registered **once, in `RootScope`**
  against `Root.uxml`'s `overlay-host` (`RegisterViewUnmanaged`, so it belongs to no navigation stack
  and a Back press can never reach it) — a diagnostics readout missing from the one screen being
  diagnosed is the worst place for it to be missing, and one panel means it cannot be. It is
  driven purely by `UserSettings.Interface` (`StatsActive` + the alignment pair) through
  `GameData.OnSettingsChanged`; `Core`'s `UIMath.AlignmentToUIAnchor` is what turns the level-space
  alignment into UI Toolkit's own Y-down space, and `Shared`'s `FrameTimeSampler` owns the rolling
  window. Three cadences on purpose: sample every tick, rebuild the text at 10 Hz, walk the level
  (`BH.SDK.Utils.LevelStatsUtils`) once a second — a per-frame text rebuild makes the overlay show up
  in the numbers it is measuring, and the level walk is O(objects).
- `ViewsUnmanaged/LoadingScreenView.cs` — registered once in `RootScope`, in the panel's
  `overlay-host`, and it is the reason the one-panel arrangement exists at all: it has to be up WHILE
  a screen is being swapped, so it can belong to neither screen. Not a managed `View` — nothing but
  the service shows or hides it, and a Back press must never reach it. It still reads
  `LoadingScreenService.IsActive` back on build rather than being pushed at, which is what covers the
  boot, before any screen exists.


## Gamepad and keyboard navigation

Everything outside the editor is playable with a pad or a keyboard alone. `Services/
UINavigationService.cs` is the whole of it, plus `Services.Shared`'s `NavigationScan` (which subtree
owns navigation, and what it should focus) and `NavigationGeometry` (which element lies in a
direction). Registered in `RootScope` beside `SafeAreaService`/`OrientationService`, and given the
same element they get - the PANEL root, since a modal in `overlay-host` is a navigation layer as
much as a screen is.

- **A LAYER IS A USS CLASS, `nav-layer`**, read with `ClassListContains` and matched by no
  stylesheet - the `safe-area-bleed` trick. The active layer is the LAST one in tree order that is
  displayed, re-resolved every frame: nine of the eleven overlays are registered unmanaged and never
  reach `ViewManager` at all, so there is no event to subscribe to. `nav-first` picks the element
  that takes the first focus, `nav-skip` excludes a subtree.
- **THE BOUNDARY IS A BOUNCE, NOT A FENCE.** `Focusable.excludeFromFocusRing`, `NavigateFocusRing`
  and `FocusController.focusRing` are all `internal`, so the engine's ring cannot be scoped by any
  supported API; focus that lands outside the active layer is pushed back to it. `SetEnabled(false)`
  on everything else was tried and reverted - Unity's default runtime theme carries fifteen
  `:disabled` rules, so every screen behind an overlay went visibly grey, and disabling
  `overlay-host` killed Settings and the loading screen outright.
- **A PAD'S SUBMIT IS NOT A CLICK.** `Button.OnNavigationSubmit` raises the `clicked` DELEGATE and
  nothing else, and this project has 361 `ClickEvent` handlers against 25 uses of `clicked` - so the
  service synthesises a `ClickEvent`, once, centrally. **It does so only when the focused element is
  inside the active layer**: a running level claims no layer, and South is both the dash and the
  device-abstract Submit, so without that gate a dash pressed whatever the engine's ring had
  wandered onto. `LogDeclinedSubmits` prints the ones it refuses.
- **THE MOVE IS ALWAYS CONSUMED**, and the direction resolved here rather than by the engine:
  `ScrollView.OnNavigationMove` page-scrolls whenever the ring finds nothing that way, which on a
  settings page is constantly. Geometry decides (`NavigationGeometry`, cross-axis weighted so a
  column stays a column); document order is the last resort, for the holes geometry cannot answer.
  Navigation stands aside entirely while a `.unity-base-dropdown` list is open - it brings its own.
- **`.nav-visible` on the panel root is this project's `focus-visible`** - set by a move or a
  submit, cleared by a mouse MOVEMENT. Whether the ring is DRAWN and whether the player is
  NAVIGATING are two facts: the second is never cleared by a mouse twitch, which is what lets a run
  finished on a pad open the result screen already focused.
- **`Services/InterfaceDeviceService.cs` is the "what is the player holding" half**, and is
  deliberately not `ControlDeviceResolver`: that one answers who steers the AVATAR and is gated by
  the player's own checkboxes, the platform and the hardware, all wrong for a menu. It samples
  edges and stick deflections (never `wasUpdatedThisFrame`, which a connected pad reports every
  frame), hides the mouse cursor while a pad leads - enforced per frame, then handed back ONCE so
  `KeyboardMouseDriver`'s own hide-while-steering keeps working - and reports every switch. What
  DRAWS that switch is `Services.Menu`'s `DeviceToastView`, bottom right of the main menu for a
  second, using the same `.controls-device-icon--*` picture Settings does - and it lives in that
  assembly rather than in the panel root beside the stats overlay because it belongs to ONE screen:
  it is an orientation aid for a session that has just started, and over a running level or the
  editor it would be a notification about something the player is not thinking about. The FIRST
  answer of a session is never announced (`Services.Shared`'s pure `InterfaceDeviceTracker`):
  arriving with a mouse is the case nothing needs to be said about.
- **The editor is not navigable and gains an exit instead** - `Services.GameEditor`'s
  `EditorEscapeService`, on Back and on the pad's Start.


## Central services (read these first)

- `Services/ErrorReportService.cs` — app-wide crash/error catcher, registered **first** in
  `RootScope` for eager exception-hook wiring (see Composition root above). Hooks three sources:
  `Application.logMessageReceived` (`LogType.Exception`), `AppDomain.CurrentDomain
  .UnhandledException` (marshalled onto the captured `SynchronizationContext` since it isn't
  guaranteed main-thread), and `UniTaskScheduler.UnobservedTaskException`. Keeps its own rolling
  `CircularBuffer<string>` of every log line since launch (capped by `UserLoggerSettings
  .MaxReportEntries`) — separate from `UserLogger`'s buffer, which only fills from explicit
  `Debug`/`Info`/`Warn`/... calls and stays empty outside `GameEditor`. Publishes `Models/
  ErrorReport.cs` (`ErrorSource` enum: Exception/UnhandledException/UnobservedTaskException, plus
  `Message`/`StackTrace`/`Time`/`FullText`) via `OnError` (UniRx `Subject`) for `ErrorView` to show.
- `Services/ThemeLibraryService.cs` / `EffectLibraryService.cs` / `ColliderLibraryService.cs` /
  `PrefabLibraryService.cs` — device-wide (not per-level) shared libraries of reusable Themes/
  Effects/Colliders/Prefabs, backed by `PersistentData/resources/<kind>/<Id>.json|bson`. Same shape
  as `LevelsCache`: `Fetch()` scans a folder, dedupes by id, appends to `List` incrementally (firing
  `EntriesUpdated` per entry so a bound `ListView` can grow via `RefreshItems()` without a full
  rebuild, and a large folder doesn't block a frame); plus `Save<X>` (throws on an existing id — no
  silent overwrite) / `Delete<X>`. `PrefabLibraryService`'s own doc comment notes prefabs have no
  game-defined preset tier (unlike Theme/Effect/Collider), so this is the only cross-level sharing
  mechanism for prefabs — consumed by `Services.GameEditor`'s `Level*Service`s'
  `AddFromLibrary`/`ExportToLibrary`.
- `Services/ShapeLibraryService.cs` — the same shape again for `CompositeShapes`
  (`PersistentData/resources/shapes/<ShapeId>.json|bson`), including the incremental
  `List`/`EntriesUpdated`-per-item design. Listed separately only because a shape is also a
  COLLIDER: one library feeds both of `ShapeObject`'s two ids.
- `Services/LocalizationTextService.cs` — **the one path from a key NAME to localized text in
  C#**. It lives here because this is the layer that already reaches `UnityEngine.Localization`
  (`SettingsApplier` mirrors the language into it), it outlives every screen swap, and all three
  screen assemblies reference the interface it implements. UXML binds by numeric entry id and needs
  nothing from here; everything a screen builds in CODE does — a generator's `NameKey`, an
  operation's `OperationNameKey`, a rule's message, an enum dropdown's choices. `HintService` was
  this path for hints alone and is now one caller among many. It consults `BuildSpecService` first
  and the string table second, which is how a build answers a key no other build may contain (root
  CLAUDE.md, "Build specifications").
- `Services/LevelProtectionService.cs` — the passphrase cache for protected levels, and it never
  touches a disk. A protected level would otherwise ask on every open: once for the menu and once
  more for the editor, and again every time autosave fires. **What is NOT here is the point** —
  nothing serializes it (no settings file, no save), nothing logs it (no bug report, no console),
  and it is a `char[]` rather than a `string` so it can be ZEROED. Session-lifetime only. See root
  CLAUDE.md, "Level packages".
- `Services/InframeCursorService.cs` — the cursor is **a real inframe object in world space**,
  exactly like the avatar, not a UI overlay: it is drawn by the same renderer as the level, so it
  letterboxes with the level, scales with the camera, sits at a layer relative to level content, and
  cannot drift away from the thing it is steering the moment the camera zooms. It exists only while
  the leading device is in a cursor mode — a `Direction`-mode device has no cursor by definition,
  and drawing one there would be a dot that never moves independently.
- `Services/CameraColorService.cs` — keeps the real `Camera`'s background in step with whichever
  screen is up, off `ScopeManager` + `GameResources`. `Services.Game`'s `GameCameraService` takes
  the same field over while a level plays; this is what answers for every screen that has no level.
- `Services/InframeAvatarService.cs` — `CreateAvatar()`/`DestroyAvatar(id)`/`GetAvatar(id)`/
  `SetAvatar(id, data)`, owns a `Dictionary<int, AvatarData>` keyed by an incrementing counter.
  **`AvatarData` is a struct, so `GetAvatar` returns a COPY and every mutation must be stored back
  with `SetAvatar`** — the avatar writes per-frame bookkeeping into itself (`_moveCurveScales`/
  `_dashCurveScales`, the "what did I last write the scale curves with" guard), and dropping that
  write made `SyncScaleCurves` rebuild the curves and bump the effect's `StateVersion` every single
  frame, which made `EffectsProvider` `Reinit` and replay the graph at frame rate — the avatar's move
  trail could never outlive one frame of simulation. A ref-returning getter would remove the round
  trip, but `CollectionsMarshal.GetValueRefOrNullRef` is not in Unity's .NET profile. each avatar's `AvatarData`
  (`Services.Shared.Avatars`) takes/returns ids from `InframeObjectIdPool`/`InframeEffectIdPool` and
  is added/removed against `GameData.LevelState` via `LevelStateBuilder`. Registered as a true
  app-wide singleton (unlike the old per-scope `Services.Game`-local `AvatarService`) so both
  `Services.Game` and `Services.GameEditor` can share it.
- `Services/PlayerService.cs` — the frame-simulation driver, `ITickable`. Two lifecycles layered on
  top of each other: **game** (`InitGame`/`DisposeGame`, once per app session — registers/unregisters
  game-defined resources, creates/disposes `GameData.LevelState`) and **level**
  (`InitLevel`/`DisposeLevel`, once per level load — loads level resources, adds/removes the level
  into `LevelState`, resets `PlayData` loop-range fields). Also owns level *playback* state machine
  (`Restart`/`Resume`/`Pause`/`Exit`/`Stop`, plus `RestartFrom(frame)`/`SeekFrame(frame)` - the two
  ways back to a checkpoint, and which one a caller wants is decided by whether the run ENDED:
  `RestartFrom` goes through `Stop`/`Resume` so everything rebuilt per run is rebuilt, `SeekFrame`
  moves the playhead of a run that is still going and fires nothing) and exposes it as UniRx `Subject`s
  (`LevelInitialized`/`LevelDisposed`/`LevelStarted`/`LevelStopped`/`LevelSimulated`/
  `LevelTimeSimulated`) that `BaseLevelInframeService` and screen-level code subscribe to instead of
  polling `IsInitialized`/`IsStarted`. `Tick()` always simulates the player every frame (even before
  a level is loaded, with an empty `FrameData`) so time-driven UI (menu background, etc.) keeps
  animating; loop-range wrapping/pausing (`ApplyLoop`) only applies once `_data.loopRangeActive` is
  set (only `GameEditor.EditorPanelsService` sets it — see that folder's CLAUDE.md).
  `InitLevel` also preallocates the player's per-frame buffers for the level being loaded
  (`LevelCapacityUtils.GetPeakUsage` + the level's own advisory `LevelHints.Limits` hint + an
  inframe reserve → `LevelPlayer.EnsureCapacity`), and `DisposeLevel` drops them back
  (`ResetCapacity`) — see `GamePlayer`'s CLAUDE.md "Frame capacities". This service is also what
  surfaces `LevelPlayer.CapacityLimitReached` to the player through `UserLogger`, since `GamePlayer`
  sits below it and can't reach that.
  `ResumeExistingLevel(LevelPlayerInfo)` is the Editor→Game round-trip fast path — skips
  `InitLevel`'s disk/registry reload when the level is already loaded, ties into
  `GameData.IsEditorRoundTrip` (`Services.Game`'s `GameEntryPoint` is the caller).
  **Both paths resolve the random seed**, and it is the one thing the fast path cannot skip:
  `InitLevel` passes `PlayerInfo.Seed` into `LevelStateBuilder.AddLevel` as the highest-priority
  override, `ResumeExistingLevel` re-resolves `LevelState.Settings.Seed` through
  `SettingsGroup.ResolveSeed` (the editor session already resolved a different one). See `Core`'s
  CLAUDE.md "Determinism" for the three tiers. `CurrentSeed`/`RegenerateSeed` expose that resolved
  value to UI (the editor's Core tab shows it read-only): `RegenerateSeed` ignores **both** authored
  tiers on purpose — it is "roll another one", which would do nothing on a seeded level otherwise —
  writes only `LevelState`, and is not undoable, since a runtime seed is playback state rather than
  level content.
- `Services/Bots/` — the bot layer. `IBotDriver` is the whole contract (`Invalidate` +
  `bool TryGetInput`), `BotService` is the dispatcher and the ONLY thing that knows there is more
  than one bot, `ReflexBotDriver` is Reflex Bot v1's host half, `WarmBotDriver` is a kind that
  declines. **`false` is a legal answer** — the player keeps their own device for that frame — which
  is what lets a kind ship before its implementation does. Registered `AsSelf()` only, deliberately:
  an interface sweep would construct it eagerly and a session that never autoplays must allocate no
  lookahead. `BotService` owns the per-frame cache (keyed on frame AND kind, since an Editor → Game
  round trip has two avatar services asking within one frame), every invalidation subscription, and
  the lazy per-kind construction; `CreateDriver` is static over a `BotDependencies` value so the
  mapping is checkable without a loaded level. `Docs/Bots/` is the record for all of it.
- `Services/ScopeManager.cs` — swaps the active child scope by string key, driven off
  `ScopeManagerSettings` (`BootKey` + `Key → LifetimeScope prefab` map). `Load(key)` always
  `Unload()`s first (only one child scope alive at a time), then
  `_rootScope.CreateChildFromPrefab(scopePrefab)`. This is the *only* way Menu/Game/Editor screens
  are switched — never instantiate a screen scope prefab directly.
  **A screen swap no longer touches the panel at all**, which is what closed the black frame between
  two screens: `Load` used to destroy the outgoing screen's `PanelRenderer` and wait frames for the
  incoming one's, and in that gap the loading indicator had nowhere to draw however loud the loading
  service was. One app-wide panel, and a screen is a `ViewLayer` inside it.
  **`Load` is asynchronous for a second reason**: it raises the loading screen on the OUTGOING screen
  and waits `FramesToPaintLoadingScreen` (2) for that frame to be drawn before unloading anything.
  Raising an element's `display` does not paint it - the next frame does - so tearing the screen down
  in the same call ran the whole swap behind a frame that still showed the old screen, and the
  indicator surfaced for the tail of it. A second `Load` while one is in flight is DROPPED rather than
  queued (the swap the player asked for is already running, under a screen that covers the button),
  and the wait is cancelled on quit so nothing is built into a container that is going away.
  **`Boot` bypasses all of it** and calls `Open` directly: there is no outgoing screen, so there is
  nothing to cover and no reason to spend the frames.
  **A load can now be ABANDONED** — `LoadToken`/`CancelLoad`/`LoadCancelled`, one
  `CancellationTokenSource` per swap, offered to the player through
  `LoadingScreenService.BeginScreenLoad(stage, cancel)`. Two things about it are decisions:
  **cancelling only cancels the token**, because where to go afterwards genuinely differs per caller
  (a game screen whose level never loaded has to leave; the editor abandoning an open stays where it
  is) — the one case this class answers itself is a cancel arriving during the two painting frames,
  where nothing has been torn down and staying on the live screen is free. And the source is
  **replaced rather than disposed** per load: a load's token outlives `Swap`, since the incoming
  entry point links to it for the whole of Reading/Resources/Building.
  **The active screen is still unloaded on `Application.quitting` as well as from `Dispose`, and both
  are correctness requirements rather than tidiness.** The visual tree belongs to that one
  `PanelRenderer` fed by the shared `PanelSettings`, and `OverlayUIPanelService.Dispose` clears the
  asset's `targetTexture`, which makes UI Toolkit release every element of the panel. VContainer
  disposes in reverse registration order, so `ScopeManager` goes first — either the screen unloads
  there, while the tree is alive, or its views are disposed against a released one ("You can't modify
  a VisualElement after its resources are released", thrown once per view whose teardown touches its
  own elements, e.g. `SourcesEditorView.ClearRows`).
  On the way OUT of the app, `Dispose` alone is too late for a different reason: it runs from
  `LifetimeScope.OnDestroy`, by which point Unity may already have destroyed the screen's own
  `PanelRenderer` object, so the ordering above has nothing left to order. `Application.quitting`
  fires before any `OnDisable`/`OnDestroy`, so the screen unloads against a live tree there;
  `Unload` is idempotent, so the `Dispose` that follows finds nothing to do.
  **It does NOT fire before `OnApplicationQuit` - that one runs FIRST**, which this file claimed the
  other way round until a build was instrumented and measured it (`OnApplicationQuit` at .122,
  `Application.quitting` at .126 of the same second). Nothing here depended on the wrong half, but
  something else did: `QuitProcessTerminator` was placed in `OnApplicationQuit` precisely to run
  after the disk writes and would have run before them. `Application.quitting` is the LAST hook
  before teardown, which is exactly why `StatisticsStore.FlushBlocking` belongs there. `ErrorView`
  additionally ignores a report whose panel is already gone — reports keep arriving from the log
  callback during teardown, and writing to a released element raised a second exception inside the
  handler for the first.
- `Services/UserLogger.cs` — in-game (player-facing) log ring buffer (`CircularBuffer<Entry>`,
  capacity from `UserLoggerSettings`), separate from `BH.Shared.Logging.BHLogger` (which is the
  dev/Editor-facing logger — `UserLogger.Entry.GetNotifyText` internally calls `BHLogger.Log` too,
  so logging through `UserLogger` still reaches the Editor console). `OnLogged` (UniRx `Subject`)
  drives toast/notification UI; `GetEnumerator(startLimit)` gives a reverse (newest-first)
  enumerator for a "recent log" panel. `Type` severities (Debug/Info/Warn/Error/Fatal/Trace) map to
  `_settings.Colors`/`_settings.Textures` by enum index — keep the two arrays in sync with the enum
  if it ever changes.
- `Services/StatisticsStore.cs` + `Services/StatisticsService.cs` — the player's own statistics,
  split the way `LevelBackupService` and `AutosaveService` are: one owns FILES, the other owns WHEN.
  Root-lifetime for `ControlService`'s reason — three of the things measured (time in the app, time
  per screen, which control device is leading) are precisely what no single screen can measure about
  itself. `RootEntryPoint` reads the device-wide file after the settings and before the first screen,
  since the menu draws level cards with progress on them.
  - **The flow of data is strictly upwards.** This assembly cannot see `Services.Game` or
    `Services.GameEditor`, so the screens call `Submit*`; what goes back down is
    `ILevelProgressSource` (`Services.Shared`), which the level browser reads without naming this
    type at all — and which the EDITOR is simply never handed, so it opens no statistics file.
  - **It does not use `FileLoaderService.DebounceSave`.** That method holds one process-wide
    `CancellationTokenSource` and cancels it before writing, reaching the token a DIFFERENT caller's
    write is already running under; with statistics writing every thirty seconds it would eventually
    truncate `settings.json` mid-write. Every write here goes through `SaveAtomic` (temp file plus
    `File.Replace`, since losing this file loses the player's whole history) on its own token.
  - **`FlushBlocking` on `Application.quitting` is not tidiness.** That event fires before any
    `OnDestroy`, and an awaited write started there never resumes — the editor tears the domain down
    and a build exits the process. It is the only moment a synchronous write is both possible and
    necessary, which is what `FileLoaderService.SaveBlocking` exists for.
- `Services/LevelDeleteService.cs` — deleting a level the player is NOT editing, which is a
  different operation from `EditorService.Delete`: there is no open level to dispose, only a row, a
  folder and whatever the player ticked to take with it. Busy slot, `LoadingStage.Deleting`, the
  folder FIRST (a process that dies midway then leaves orphans the Settings cleanup sweeps, rather
  than a level that plays and has silently lost its history), then the optional statistics and
  backups, then `LevelsCache.Clear()` **plus** `LevelsExplorer.Fetch` - `Fetch` only ADDS, so the
  row for a level that is gone would otherwise stay listed.
- `Services/LevelCacheCleanupService.cs` + `ViewsUnmanaged/CacheCleanupView.cs` — the four buttons
  on **Settings > Other**. Statistics and backups live outside the level folder on purpose, so they
  outlive it and nothing ever collected what was left behind. **The plan is resolved BEFORE the
  confirmation and applied after it**: the question names a count, and counting again on confirm
  would name a different moment. An orphan sweep rescans every source and REFUSES on an empty
  result (`Services.Shared`'s `LevelCacheOrphans`) - an empty scan means "the folder is not there
  yet" or "the walk was cancelled" at least as often as it means "this device owns no levels", and
  treated as an answer it deletes the whole history of the device. All four ask through
  `DangerousActionView`, the orphan sweeps included.
- **`StatisticsStore` and `LevelBackupService` gained the deletion half they never had**:
  `ListStoredLevels`/`ListBackedUpLevels` (a directory listing, which is what "one file per level"
  was for), `DeleteLevelAsync`/`DeleteBackups` and `ClearAllAsync`/`ClearAllBackups`. Dropping the
  in-memory cache is not tidiness there but the operation itself - `_levels` holds the second copy,
  `TryGetBadge` answers a browser out of it, and `FlushAsync` would write it straight back over the
  file that was just removed. `StatisticsService` wraps them only to announce `BadgeUpdated`, and
  `Global` is `Reset()`, never reassigned, for the reason `LoadAsync` already records.
- `Services/LevelsCache.cs` / `Services/LevelsExplorer.cs` — level browser data source pair.
  `LevelsExplorer.IsWritable(info)` is the one answer to "may this level be written to" - edited in
  place, or deleted - and it lives here because this is the type holding both halves of it: the
  source list, and (through the cache) which source each level came from. The rule itself is
  `Services.Shared`'s `LevelWritability`.
  `LevelsExplorer.Fetch` walks every registered `ILevelSource` and calls `LevelsCache.RegisterLoad`
  per entry - a folder for the player's own levels, an address for the ones the game ships.
  `LevelsCache` keys on the level's RESOLVED BASE (a folder's full path, or the URI a builtin level
  hangs off), caches `LevelMetaInfo` per level, and exposes `List` + `EntriesUpdated` (UniRx
  `Subject<Unit>`) for UI to rebuild off. **That key is also the dedup, and it did not work before**:
  one folder reached through two configured sources was loaded once and then LISTED TWICE, because a
  cache hit fell through to the same `_list.Add` a miss did. It returns early now, which also settles
  which source owns a shared folder - the FIRST that offered it, matching the order `RootScope`
  composes them in. `Clear(metaInfo)` is the special case used right after loading a level into the
  editor: it keeps only that one entry cached (so re-opening the level browser doesn't need to
  re-scan disk) while unloading every other cached entry's resources.
- `Services/SettingsApplier.cs` — the only consumer of `GameData.OnSettingsChanged` for
  engine-level (non-gameplay) settings: `GraphicsSettings`' target framerate (and forcing
  `vSyncCount = 0`, since framerate is controlled manually), the effect switches, the language, the
  authored render scale, and the anti-aliasing group through `AntiAliasingApplier` below. Add new
  engine-level settings reactions here, not by having UI code poke `Application`/`QualitySettings`
  directly. Two things it applies at **boot** as well as on change — the render scale and the
  anti-aliasing group — because settings are read from disk before this initializes and never raise
  `OnSettingsChanged` for them.
- `Services/AntiAliasingApplier.cs` — writes `GraphicsSettings.AntiAliasing` out to the three places
  it actually lands: the MSAA sample count and the HDR switch on the shared
  `UniversalRenderPipelineAsset` (through `GamePlayer`'s `AntiAliasingUtils`, same
  mutate-and-restore contract as `RenderScaleUtils`), and the method itself on the game camera.
  Registered as a plain singleton with **no** interfaces — `SettingsApplier` owns when it applies
  and restores, and a second `Initialize`/`Dispose` on top of that would fight it.
  **MSAA is the default** because every shape in this game is real geometry, so multisampling
  resolves exactly the edges that alias, at full sharpness, on every platform; FXAA is offered
  because its cost is one full-screen pass regardless of overdraw, which is the trade a weak phone
  running a 1000-shape menu faces. TAA/STP are deliberately absent — a bullet-hell's fast movement
  makes their ghosting a readability problem, not a look preference.
  The one non-obvious coupling: **FXAA rides in URP's post-processing pass**, which
  `PostProcessingProvider` mirrors off the level's own `Active` data every frame — so the applier
  also sets `LevelPlayer.PostProcessingCameraPassRequired`, which keeps that pass scheduled while
  the stack itself is off. Without it the player's anti-aliasing would vanish on exactly the levels
  and devices that turn post-processing off.

## Utils/ — base classes for other assemblies' per-frame services

These three abstract classes are **used from other `Services.*` assemblies** (e.g.
`Services.GameEditor`'s `InframeSelectionService`, `InframeCameraRectService`) to hook into
`GameData.LevelState`/`LevelPlayer.LevelFrameState` without each subclass reimplementing
create/dispose/tick plumbing. Picking the right one matters:

`Utils/` also holds **`ScreenPanel`** — the app's one `PanelRenderer` plus the root element of its
loaded tree, and the reason the container is handed that rather than the component: `PanelRenderer`
(which replaced the deprecated `UIDocument` in Unity 6.5) keeps `rootVisualElement` internal, so the
tree is reachable only through `RegisterUIReloadCallback`. `ScreenPanel` is what captures it once,
`RootScope.Awake` is its only builder, and its two `*HostName` constants name the halves of
`Root.uxml` that everything else addresses.

- `BaseInframeService` — `IInitializable, IDisposable, ITickable`. `Create` runs once at scope
  `Initialize`, `Update(ref levelState, ref levelFrameState)` runs every `Tick()` unconditionally,
  `Destroy` runs on scope `Dispose`. Use for overlays/visuals that must exist and update regardless
  of whether a level is currently playing (e.g. selection outlines, camera-bounds overlay in the
  editor — they need to render even while paused).
- `BaseInframeServiceNoTick` — same `Create`/`Destroy` lifecycle as above but no `Tick`/`Update` at
  all (`IInitializable, IDisposable` only). Use for inframe objects that are created once and never
  need per-frame updates.
- `BaseLevelInframeService` — `IInitializable, IDisposable, ITickable`, but `Create`/`Destroy` are
  wired to `PlayerService.LevelStarted`/`LevelStopped` (not scope `Initialize`/`Dispose`) via a
  `CompositeDisposable` (`Disposables`), and `Update` only runs from `Tick()` while
  `PlayerService.IsStarted`. Use for inframe objects that only make sense while a level is actually
  loaded/playing (they get destroyed and recreated across level loads, not just once per scope).
  Both `Menu`/`Game`/`Editor` scopes can use this — it doesn't assume the editor is active.
- `BaseAvatarService` — `IInitializable, IDisposable`, a 4th base class specifically for driving an
  in-frame player avatar. Wires `PlayerService.LevelStarted`/`LevelStopped`/`LevelSimulated` plus
  `Keybindings.SubscribeInteract`/`SubscribeSpace`/`SubscribeShift` (all gated behind
  `PlayerService.AllowInput`), and exposes `GetDirection()`/`ClampToCameraView(...)` helpers.
  It also subscribes `Keybindings.VirtualSpace` into the same gated `SpaceOnPerformed` (a `TODO`
  temporary line — see `Services.Shared`'s virtual input layer): an on-screen button has no
  `InputAction` behind it, so it passes `default` for the `CallbackContext` every implementation
  ignores anyway.
  `Services.Game`'s `GameAvatarService` and `Services.GameEditor`'s in-editor-preview avatar service
  both subclass this instead of duplicating the wiring.

All three read/write `ref GameData.LevelState` and `ref LevelPlayer.LevelFrameState` directly —
per root CLAUDE.md's note on empty keyframe collections, any `Update` override reading a keyframe
slice off `LevelState` must apply the same `defaults.xxx` fallback as `FrameMath` rather than
assuming a non-empty slice.

- `Utils/PlayerUtils.cs` — two `CreateData` overloads building a `FrameData` from `PlayData` +
  `TimeData` (+ optional `ref LevelState` for level-scoped framerate/settings lookup). Both clamp
  `playData.timeLevel` to `>= 0`. This is the only place `FrameData` gets constructed from
  `PlayData` — `PlayerService.Tick()` is the main caller.

## Models/

- `Models/PlayData.cs` — the single serialized mutable playback-state blob (`[Serializable]`, not a
  `ScriptableObject` — held as a field on `RootScope` and injected via `RegisterInstance`). Mixes
  freely-writable fields (`playLevel`, `timeLevel`, `speedModifier`, ...) with `[ReadOnly]`
  NaughtyAttributes-marked fields that are computed/owned by `PlayerService`
  (`frameLevel`, `levelInitialized`, `initialized`) or by `GameEditor.EditorPanelsService`
  (`loopRangeActive`/`loopWraps`/`loopStartFrame`/`loopEndFrame` — read the comment on
  `loopRangeActive` before touching loop fields; they're reset every `PlayerService.InitLevel()` so
  a stale Editor-session loop range can never leak into Menu/Game playback).
  **`GameData.PlayerTime` is the inframe clock's SNAPSHOT and a stopped clock reports a ZERO
  delta**: `PlayerService.ProcessTime` writes it on both branches of `playInframe`, not only while
  it runs. It used to be left untouched while paused, so it carried a frozen `Time` beside the
  `DeltaTime` of a frame that was no longer happening - and every consumer that tests a window
  against `Time` (the dash, the knockback) held it open forever while every `speed * DeltaTime`
  step went on moving. Pausing mid-dash slid the avatar across a level whose effects and both
  counters had stopped; see `Docs/Issues/MOVEMENT_HISTORY.md` §12.
- `Models/ScopeManagerSettings.cs` — `ScriptableObject`, `BootKey` (string) + `Bindings`
  (`ScopeBinding[]` of `Key ↔ LifetimeScope` prefab pairs) consumed by `ScopeManager`.
- `Models/UserLoggerSettings.cs` — `ScriptableObject`, ring-buffer `Capacity` + per-`UserLogger.Type`
  `Colors`/`Textures` arrays (index-aligned to the `Type` enum, see `UserLogger` above), plus
  `MaxReportEntries` (default 200) — caps how many retained log lines `ErrorReportService` embeds in
  a crash report.
- `Models/ErrorReport.cs` — `ErrorSource` enum + `ErrorReport` readonly struct, see
  `ErrorReportService` above.

## Conventions specific to this folder

- Every top-level service registered in `RootScope` is a **true singleton for the whole app
  session** — it outlives every `ScopeManager.Load`/`Unload` screen swap. Don't assume a
  `Services.Root` service gets reset between screens; if a screen needs fresh per-load state, that
  belongs in the screen's own scope or is driven off `PlayerService`'s `LevelStarted`/`LevelStopped`
  events (see `BaseLevelInframeService`).
- `GameData` (registered here, `BH.Services.Shared`) is the one piece of app-wide mutable state
  everything else reads/writes through — screen scopes never construct their own; they inject the
  instance `RootScope` created.
- New per-frame inframe services in *other* `Services.*` assemblies should subclass one of the three
  `Utils/Base*InframeService` classes above rather than hand-rolling `IInitializable`/`ITickable` —
  pick based on whether the service needs to exist without a loaded level (`BaseInframeService`/
  `BaseInframeServiceNoTick`) or only while a level is playing (`BaseLevelInframeService`).
