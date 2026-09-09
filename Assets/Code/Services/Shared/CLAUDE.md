# CLAUDE.md — Assets/Code/Services/Shared

This file is scoped to `Services.Shared` (asmdef), the grab-bag of DI singletons, UI Toolkit views,
and static helpers used by **more than one** screen assembly (`Services.Game`, `Services.Menu`,
`Services.GameEditor`). It depends on `Core`, `GamePlayer` (`LevelPlayer`, `CollisionResult`), `Shared`
— it does NOT depend on `GameEditor`/`Services.GameEditor`/`Services.Game`/`Services.Menu`; nothing
here should reference a specific screen's domain logic.

Read root `CLAUDE.md` first for project-wide rules (code/text first, Unity assets only in small
reported edits, no `.asmdef` creation, English-only comments, UIToolkit `.uxml` and `.uss` both editable (placement decided by scope, root Rule 6),
empty keyframe collections are valid data, etc.) — this file only adds folder-local context.

This is a small, low-churn assembly. Its whole job is to hold the things that would otherwise be
copy-pasted across `Services.Game`/`Services.Menu`/`Services.GameEditor` — either genuinely shared
*state* (`GameData`) or shared *plumbing* (input actions, settings UI, small UI Toolkit wrapper
classes). Nothing here owns a `RootChildLifetimeScope` of its own — every type is consumed by another
screen's `*Scope.cs`.

## Registration pattern — most types here are per-scope, not root singletons

Unlike `Services.Root`'s types (true app-wide singletons registered once in `RootScope`), most classes
in this folder are registered **independently by each consuming screen's own scope** — each screen
gets its own instance:

- `KeybindingsService` and `GameCycleService` — registered via `builder.Register<T>(Lifetime.Singleton)`
  independently in `GameScope`, `MenuScope`, and `EditorScope`. There is no single shared instance
  across screens; each screen's copy resolves the same static `InputSystem.actions` global
  underneath, so behavior is consistent, but don't assume injecting
  `KeybindingsService`/`GameCycleService` in one screen gives you the same object instance another
  screen sees.
- `SettingsView` (and `ErrorView`) — **now live in `Services.Root.Views`, not this folder** —
  registered via `builder.RegisterView<T>(root, "...")` in every screen that has one (`Game`, `Menu`,
  `GameEditor` all register their own `SettingsView`/`ErrorView` pair). Left as a pointer here since
  `Utils/SettingsValues.cs` (this folder's actual `UserSettings` field-binding logic, see below) is
  still what `SettingsView` wraps.
- **`GameData` is the one true exception** — constructed once (`new GameData()`) and registered as a
  singleton instance in `RootScope` (`Assets/Code/Services/Root/RootScope.cs`), then injected
  everywhere via VContainer's parent-scope resolution. Treat `GameData` as the actual cross-screen
  shared state; treat everything else in this folder as "shared *code*, per-screen *instance*."

## Files (grouped by what they do)

- **`GameData.cs`** — the root aggregate for "what level/settings/player state is currently loaded":
  `Settings` (`UserSettings`, pulled/pushed via `PullSettings`/`SettingsChanged` +
  `OnSettingsChanged` event — note this is a plain C# `event`, not a UniRx `Subject`, unlike the rest
  of the codebase's convention), `MetaInfo`/`ResourceContext` (which level's resources are active),
  `PlayerInfo` (life count/speed/immortality/`LaunchSource` for the level about to play), `Level`/
  `LevelState` (the loaded SDK level + its runtime state). Each concern has its own
  `Assert*`/`Set*`/`Clear*` triad — call `AssertX()` before reading a field you expect to already be
  populated, rather than null-checking ad hoc. `AssertAll`/`ClearAll` only cover Level/PlayerInfo/Meta,
  not `Settings` or `LevelState` (those are never "unset"). `SetLevel`/`ClearLevel` also call
  `ResetActiveScope()` (see next).
  - **Prefab Mode surface** (`GameEditor`'s `PrefabModeService` is the only writer, but the fields
    live here since `LevelEditorOperation`/`EditorExtensions` need them regardless of screen):
    `IsEditorRoundTrip` (bool — a Game session launched from the in-editor Play button, read by
    `Services.Game`'s `GameEntryPoint` to skip a redundant disk/registry reload), `ActiveObjectScope`/
    `ActivePrefabId` + `SetActiveScope(Prefab)`/`ResetActiveScope()` (which `IObjectScope`/
    `IObjectIdCounter` operations currently target — `level.Game`, or a `Prefab` template while in
    Prefab Mode; see `GameEditor`'s CLAUDE.md "Prefab Mode / `TargetScope`" section). `GameData`
    deliberately does NOT track which specific `PrefabObject` placement Prefab Mode was entered
    through any more — Prefab Mode is a self-contained data editor over the template's own `Objects`,
    never sharing selection with the rest of the editor (`Services.GameEditor`'s
    `SelectionService.Select` is a no-op while `ActivePrefabId` is set) and with no live preview tied
    to any specific placement (`PrefabTimelineView`'s own header comment). `PrefabModeService` still
    keeps its own local `ActivePlacement`/`ActivePrefab` for breadcrumb/UI-label purposes only.
- **`GameSettings` is GONE.** It was a `ScriptableObject` holding one number, `DamageTimeout`, which
  is now `BH.SDK.Rules.AvatarRules.DamageTimeout` — the same freeze the rest of the avatar's balance
  took, and for the same reason (root `CLAUDE.md`, "The avatar's movement"). Four scopes lost a
  `[SerializeField]` and a `RegisterInstance` with it. What remains under the name "settings" here is
  `GameData.Settings` — `UserSettings`, the persisted player-facing options, which was always a
  different thing and is easy to confuse with what this used to be.
- **`Build/`** — WHICH build this is and what that build carries: `GamePlatform`/
  `GameDistributionChannel` (the two axes of `BUILD_CLIENT.md`), `BuildSpecifications` (the one `#if`
  block reading the `BH_BUILD_*` symbols a Build Profile sets), `BuildSpec` (one asset per
  platform-channel pair, in `Assets/Settings/Build Specs/`), its `BuildSpecText`/`BuildSpecAssetEntry`
  rows, `LevelSourceAsset`/`LevelSourceKind` (extra read-only places this build reads levels from),
  `CommunityLinkAsset`/`CommunityKeys`, and `BuildSpecService`. The service is one of the FEW
  types here registered in `RootScope` rather than per screen — a build has exactly one spec, and two
  screens disagreeing about it would be a defect. It VALIDATES rather than resolves: which spec ships
  is decided before the game runs, since `RootScope` holds a single reference that
  `Services.Editor`'s `BuildSpecSceneProcessor` rewrites at build time — that single reference IS how
  the other eleven specs stay out of the build. Its second constructor takes the pair explicitly and
  exists for the tests alone: a scripting symbol cannot be varied inside a test run. See root
  CLAUDE.md, "Build specifications".
- **`Steam/` HOLDS ONE FILE NOW** — `SteamWorkshopSourceProvider`, the
  `Func<string, uint, GeneralSettings, ILevelSource>` that `Specifics.Steam` installs into on
  startup. **It is the SEAM and cannot move**: `Services/Root/RootScope.cs` reads it while building
  the container, and `Specifics` sits ABOVE `Services`, so this is the one channel by which that
  layer answers downwards. It hands back an `ILevelSource` rather than a path because Steam answers
  per item and answers asynchronously; a string would have forced the caller to invent a root Steam
  never named. Same shape as `BuildSpecResolver.EditorResolver`.
  **The pure half moved UP, to `Specifics.Shared/Steam/`** — `SteamWorkshopPath`,
  `SteamInstallLocations`, `SteamLibraryFolders` and `SteamWorkshopMerge`, with their three test
  fixtures. They are still pure and still tested; they simply stopped being this assembly's
  business. `BuildSpec.NoSteamAppId` is what stayed behind when they went: a serialized field's own
  default cannot be owned by a layer above the field. See `Assets/Code/Specifics/CLAUDE.md`.

- **`Storage/`** — the second seam, and the same shape as the first: `INativeStorage` (what a
  platform offers beyond `System.IO` — pickers, grants, a store and two streams, all spoken in
  `string`/`Stream`/`IContentStore` and nothing about Android), `NativeStorageProvider` (the field
  `Specifics.Android` installs into), `PickedLocation` (is this string a path or a uri — a REAL
  scheme test, since `C:\Levels` carries a colon where a scheme's would be) and
  `PickedLocationStores` (**the only thing allowed to open a picked location**, which is what lets
  `FileSystemService` keep returning a bare `string` at all). Covered by `Tests/PickedLocationTests`.
  See root CLAUDE.md, "Reaching the file system on Android".
- **`GameCycleService.cs`** — life/damage/death state machine for whichever screen owns gameplay
  simulation (`Services.Game` today). Subscribes to `LevelPlayer.OverlapDetectionProvider.IsCollided`;
  exposes `GameAlive`/`GameDamage`/`GameDeath` as UniRx `Subject`s (this one *does* follow the
  project's event convention). `DamageTimeout` is a debounce window (`AvatarRules.DamageTimeout`)
  during which further collisions are ignored — check `DamageTimeout`/`LifeCount <= 0` before assuming
  every `IsCollided` tick produces a `GameDamage` emission. It is a **deadline, not a flag**, and
  `BlockDamage(seconds)` opens one without a hit behind it: a checkpoint respawn grants itself a
  grace window (`Services.Game`'s `CheckpointService`), and with a bool the shorter of two
  overlapping windows cleared the longer one early. `BlockDamage` never shortens what is already
  open. `Start()` is likewise callable more than once per level — a respawn calls it to put the life
  count and `IsAlive` back without the level having stopped.
- **`KeybindingsService.cs` + `Keybindings/`** — every keyboard shortcut in the game, resolved from
  `UserSettings.Keybindings` on top of `Keybindings/ShortcutCatalog`'s shipped defaults and matched
  against `Keyboard.current` directly. It replaced a wrapper over the project-wide
  `InputActionAsset`, and the reason is a hard limit rather than taste: `ApplyBindingOverride` can
  change a binding's path but **cannot** turn a single binding into a `OneModifier`/`TwoModifiers`
  composite, so "let the player put a modifier on Beat Tap" is impossible for as long as a shortcut
  is an `InputAction`.
  - **API**: `On(shortcutId)` (a UniRx stream — never write a hand-rolled `Subscribe*` here again,
    see below), `IsHeld(shortcutId)` for modifier shortcuts a wheel or a click qualifies against,
    `Matches(KeyDownEvent, shortcutId)` for the focus-scoped handlers that must stay on
    `KeyDownEvent` (the timelines'/hierarchy's arrows), `GetBindings`/`GetDisplay`, `Rebuild()`, and
    `BeginCapture`/`EndCapture`/`Captured` for the settings screen.
  - **`Press` compares modifiers EXACTLY, `Hold` as a SUBSET.** Ctrl+Shift+P must not also fire what
    sits on Ctrl+P and a bare T must not fire under Ctrl — exactness is what removes any need for a
    longest-match tie-break. A held modifier refines a gesture already in progress (Ctrl+wheel pans
    whether or not Shift is down), so it compares loosely. Consequence worth knowing: **Ctrl+T no
    longer taps the beat**, which it used to.
  - **UniRx, not hand-rolled subscribe methods.** The service this replaced returned a disposable
    that removed the handler from an internal `CompositeDisposable` and never detached it, so every
    `Show()` of a modal added another live Escape handler and `Hide()`'s `Dispose()` did nothing. A
    `Subject`'s `Subscribe` returns a real unsubscribe by construction.
  - **Two things stay `InputAction`s** because `Keyboard.current` cannot express them, and neither is
    in the rebindable catalog: `Cancel` (bound to the `*/{Cancel}` USAGE, so it resolves per device —
    Esc, a pad's East button, an XR menu button) and `Interact` (gameplay input belonging to the
    avatar, see `ControlService`'s device tree).
  - **CANCEL HAS TWO KINDS OF SUBSCRIBER, and collapsing them was a real defect.** A WINDOW
    (`SubscribeCancelWindow`) is something Back CLOSES — a screen, a modal, a tool window, the
    context menu — and only the TOPMOST one runs: the level screen and the credits modal drawn over
    it were both subscribed, so one press closed the modal and the screen underneath it.
    `ManagedMode.Window` had been hiding that everywhere else, since a window-mode view hides the
    screen below and that screen's `HideImpl` disposes its subscription; only `View`-mode modals
    showed it. An OBSERVER (`SubscribeCancel`) merely watches the press go by and always runs —
    `UiSoundRouter`, `MultiSelectModeService`, `EditorEscapeService`, which asks `HasCancelWindow`
    before deciding the press was meant for it. Observers run first, then the topmost window.
  - **The focus guard is asked ONCE per press**, in that one dispatch, and that too is a fix: each
    subscription used to ask it, so the first handler released the focused field and returned while
    the second found nothing focused and closed the screen anyway.
  - **Registered in `RootScope`, app-wide** — one panel, one dispatcher. Which screen is live is
    STATE it is told (`SetContext`, pushed by each screen's `RootChildService` and put back to
    `Global` on unload), not a constructor argument. It is `ITickable`, and
    `.AsImplementedInterfaces()` already picks that up.
  - `Keybindings/` holds the pure half: `ShortcutBinding`/`ShortcutId`/`ShortcutContext`/
    `ShortcutKind`, `ShortcutCatalog` (the shipped defaults — **code, not an asset**, for the same
    reason `InputPlatformRules` is), `ShortcutResolver`, `ShortcutConflictFinder`,
    `ShortcutFormatter`, `ShortcutKeyNames`/`ShortcutKeyCodes` (both GENERATED from the engine's own
    enums, so no hand-maintained key table exists), and `ShortcutKeyBindingMaskBridge` — the one,
    lossy, one-way contact point with the gameplay side's `KeyBindingMask`. Adding a shortcut means
    adding a `ShortcutId` const and a `ShortcutCatalog` row; the `.inputactions` asset is not
    involved any more. **Renaming an existing id is breaking** — every `settings.json` carrying it
    silently stops applying, so treat them like the SDK treats `Names`.
- **`Controls/`** — the control core: `ControlService` plus four drivers, the device resolver,
  the pointer guard and the cursor math. It is the biggest thing in this assembly and has its own
  section below. Note the lifetime exception: `ControlService` is registered in `RootScope`, not per
  screen, because "which device is leading" and a gyro's calibration must survive a screen swap.
- **Localization moved DOWN, to `Shared/Localization/`.** `ILocalizedText`, `EnumKeys`,
  `LocalizedBinder` and `LocalizedEnumDropdown<T>` used to live here; they are `BH.Shared.Localization`
  now, because the domain layer (`GameEditor`'s `Composites/Values/*ValueView`) has enum dropdowns a
  player reads and cannot reference this assembly. Nothing about the contract changed - only which
  asmdef owns it.
- **`Utils/UIFocusUtils.cs`** — moved here from `Services.GameEditor` when the shortcut service did,
  since a service in this assembly cannot reach up into that one. `IsEditingText(root)` is what every
  polled shortcut handler guards on.
- **`Views/SettingsView.cs`** — the shared full-screen Settings UI, reused as-is by every screen (see
  registration pattern above). Wraps `Utils/SettingsValues` (below) for the actual field bindings;
  debounces any-field-changed via `AsyncRunner` (`BH.Shared.Async`) and persists through
  `FileLoaderService.DebounceSave` before calling `GameData.SettingsChanged()`. `Reset()` restores
  `GameData.Settings` defaults and re-pushes into the UI — if you add a new setting, make sure
  `UserSettings.Reset()` (SDK-side) covers it too, or Reset silently leaves it unchanged.
- **`Utils/SettingsValues.cs`** — the field-by-field UI↔`GameData.Settings` binding for
  `SettingsView`, one `<Category>_<Field>` pair (queried by matching `kebab-case` element name) per
  setting, each with a matching `_Changed` handler and a line in both `Push()` (data→UI) and `Pull()`
  (UI→data, currently unused by `SettingsView` itself but kept for completeness/other callers).
  **This file is 100% boilerplate-by-design** — when `UserSettings` gains a new field, add the
  matching triad (field declaration + `Q<T>("kebab-case-name")` + `_Changed` handler +
  `Register()`/`Push()`/`Pull()` lines) rather than trying to generalize/reflect over it; the flat
  repetition is what keeps each setting's UI wiring greppable and independently debuggable.
- **`Utils/UIUtils.cs`** — static math ported from Unity's own drag-field internals (int/float drag
  sensitivity curves, `NiceDelta` axis-locking for click-drag, decimal rounding/clamping helpers).
  Only consumed today by `Services.GameEditor`'s `FrameLabelField`/`SpeedLabelField` (custom
  `IValueField<T>` drag-to-scrub labels) — kept here instead of in `GameEditor` because it's
  screen-agnostic and could be reused by any future drag-numeric-field control.
- **`Avatars/`** — the player-avatar rendering subsystem, moved here from `Services.Game` so both
  `Services.Game` and `Services.GameEditor` (in-editor preview) can share it: `AvatarData` (struct
  holding ~25 `ObjectId`/`EffectId` fields for the avatar's body/eyes/hands/texts;
  `TakeIds`/`ReturnIds`/`Add`/`Remove`/`SetInitData`/`SetSkin`/`SetRun` build/mutate it against
  `LevelStateBuilder`/`LevelState` — the only type here that touches `ObjectId`s/`LevelState`
  directly), `AvatarSettings` (`ScriptableObject`: `InitData`, `FallbackSkin`, `ControllerSettings`,
  `FallbackEmote`, `DefaultRunData` — now a single `RootScope`-level instance shared across screens,
  not registered per-scope), `AvatarController` (pure C# per-frame animation math — blink, squish,
  eyes, hands, emote blending; **the movement itself is the SDK's `AvatarMovement`**, one value this
  class holds and reassigns, and the balance behind it is `AvatarRules` constants rather than fields
  on the settings asset), `AvatarEmote`/`AvatarInitData`/`AvatarRunData`/
  `AvatarShowMask`/`AvatarSkinState` (the plain data models `AvatarController`/`AvatarData` operate
  on — one-time layout, per-frame pose, visibility flags, cosmetics). The generic per-frame lifecycle
  glue (`PlayerService` subscriptions, keybinding wiring) lives in `Services.Root`'s
  `BaseAvatarService`; the live-avatar dictionary lives in `Services.Root`'s `InframeAvatarService`.
  **`AvatarInput` is the whole vocabulary the avatar is steered in**, and it has two shapes, not
  three: either there is a cursor to chase (every `Absolute` and `Relative` mode, on every device) or
  there is a bare direction (every `Direction` mode). The avatar never learns which device is
  driving it, which is what keeps four devices x three modes from arriving at `AvatarController` as
  twelve cases. The chase is deliberate and not a snap — the avatar drives towards `Target` at its
  own move speed and lags behind a fast mouse. It is also **the only thing a bot may produce** (see
  root CLAUDE.md, "Bots").
- **`Utils/ApplicationUtils.cs`** — `QuitAsync()`, the Android swapchain-update-bug
  `UniTask.DelayFrame(3)`-before-quit workaround, extracted here so both `Services.Menu`'s
  `ExitGameView` and `Services.Game`'s `GamePauseView`/`GameResultView` "exit game" paths share one
  implementation instead of duplicating the delay.
- **`Utils/InputSystemExtensions.cs`** — `SubscribeStarted`/`SubscribeCanceled`/`SubscribePerformed`
  extension methods on `InputAction`, each returning an `IDisposable` that unhooks the handler
  (`Disposable.Create`). `KeybindingsService.SubscribeImpl` is built on `SubscribePerformed`; reach for
  the `Started`/`Canceled` variants directly when you need press/release edges instead of the
  "performed" event.
- **`Utils/ScopeExtensions.cs`** — `RegisterView`/`RegisterViewUnmanaged` VContainer extensions (query
  `root.Q(name)`, throw `ArgumentNullException` if the UXML element is missing, then register the view
  type with that element as a constructor parameter). This is the mechanism every `*Scope.cs` in the
  project uses to wire a UI Toolkit view class to its root element — see root CLAUDE.md's Composition
  root section for the managed (`RegisterView`) vs. unmanaged (`RegisterViewUnmanaged`) distinction.
  Throwing on a missing element name is intentional/desired: it turns a silent null-ref later into an
  immediate, readable startup failure pointing at the wrong UXML name.
- **`UI/SafeAreaInsets.cs`** — the device-cutout math: converts `Screen.safeArea` into panel-space
  insets for a root of a given layout size, plus a `Normalize` that returns it as a fraction of the
  screen. Pure math, no state, no Unity object — which is why it sits here rather than beside
  `Services.Root`'s `SafeAreaService`, the only current caller: the camera framing and HUD work that
  will want the same numbers lives in other `Services.*` assemblies. It resolves in FRACTIONS on
  purpose, so the panel's `ScaleWithScreenSize` mode never has to be reimplemented, and it is the one
  place the Y axis is flipped (`Screen` is bottom-up, every UI Toolkit inset is top-down). It also
  owns `MinInset` (12 panel points), the floor every edge takes when the device reports no cutout —
  a `Mathf.Max` against the resolved cutout, never a term added to it, which is the whole of the PC
  story. What the insets are then written to is always a MARGIN, never a padding — see root
  CLAUDE.md, "Safe area".
- **`Elements/` also holds the two PRESS gestures** — `LongPressGesture` (hold) and
  `SecondaryPressGesture` (right click), moved down from `Services.GameEditor` when the level
  browser needed the same pair its hierarchy already had. Neither decides who OWNS a press: that is
  still the editor's `EditorInputRoles` table, and what crosses down here is only "one happened".
  `LongPressGesture`'s header carries the rule that makes a hold work on touch at all — `PointerLeave`
  is never a cancel, since an ancestor taking pointer capture makes a perfectly still finger produce
  one. It also does NOT consume the press, so a surface that must not act twice swallows the click
  itself (see `LevelBrowserView`).
- **`Elements/`** — the project's UXML custom controls, and currently only the hint system's:
  `HintTooltipButton`/`HintWindowButton` (`[UxmlElement]`, one `key` attribute carrying the FULL
  localization key), `IHintButton`/`HintKind`, the bubbling `HintRequestEvent` they raise, and
  `LongHoverGesture`. They sit in this assembly rather than in `Services.Root` (which owns the
  service and both surfaces) because every screen's `.uxml` must be able to instantiate them and
  `Services.Root` must be able to see them — this is the assembly both sides already reference, so
  no asmdef changes. `LongHoverGesture` is the hover twin of `Services.GameEditor`'s
  `LongPressGesture` and a separate type on purpose: the rules INVERT (there `PointerLeave` is
  deliberately not a cancel, here it IS the cancel; there `PointerDown` arms, here it cancels), and
  touch refuses to arm at all since a finger has no hover. Read `Services.Root`'s CLAUDE.md,
  "Hints", for the whole design.
- **`UI/ContextMenuItem.cs` + `UI/ContextMenuAnchor.cs` and `ViewsUnmanaged/ContextMenuView.cs`** —
  the game's ONE context menu, moved down from `Services.GameEditor` when the level browser needed
  one. Its element lives in `Root.uxml`'s `overlay-host`, which is the only place above every screen
  AND above the modals a screen draws over itself — the editor's copy was declared in
  `EditorScreen.uxml` and therefore rendered UNDER `EditorSettingsScreen.uxml`, where its own
  browser lives. `ContextMenuItem.Destructive` is a ROLE, not a colour: the view writes
  `btn1`/`btn-dangerous1` per opening, because a pooled button outlives the row that set it.
  Building a row out of an `EditorCommand` stayed behind as `Services.GameEditor`'s
  `EditorContextMenuItems` — the registry cannot follow the item type down here.
- **`ViewsUnmanaged/DangerousActionView.cs`** — the generic "are you sure", moved down with it and
  for the same reason: from `EditorScreen.uxml` it was unreachable from the two settings screens
  drawn over that one, which is why `LevelBackupsView` and the Raw tab each grew a confirm of their
  own. **`ViewsUnmanaged/LevelDeleteView.cs`** is the one that is NOT generic — deleting a level
  comes back with three facts (confirmed, take the statistics, take the backups), so it takes
  `CopyLevelView`'s `AskAsync` shape instead. It is the only delete window in the game: both
  browsers and the editor's Dangerous Zone open it.
- **Both of those, and every other root-registered unmanaged view, implement `IInitializable`.**
  `RegisterViewUnmanaged` does not register a view AS a `View`, so `RootViewsService` never sees it
  and nothing runs `InitializeImpl` — the view opens with every button inert. **Nothing may ALSO
  `AddChild` one**, and the cost is not the double `InitializeImpl` it looks like: `ViewParent
  .DisposeImpl` calls `ClearChildren`, so the adopting screen DISPOSES an app-wide view on its own
  teardown, and VContainer dispatches `Initialize` only once per session. `EditorView` adopted
  `ContextMenuView` and `DangerousActionView` this way — the second visit to the editor re-ran
  `InitializeImpl` against already-disposed `CompositeDisposable`s, which swallow every subscription
  added to them, so the menu opened with a dead backdrop and dead item clicks and no press could
  close it. Both `DisposeImpl`s `Clear()` rather than `Dispose()` now, so a re-initialize works at
  all; the adoption is gone.
- **`Utils/AnchoredPopupLayoutMath.cs`** — where a popup of a known size may sit so all of it stays
  on screen; it FLIPS at an edge rather than sliding, so no item lands under the cursor that opened
  it. Pure `float2` math, covered by `Tests/AnchoredPopupLayoutMathTests`. It used to be
  `Services.GameEditor`'s `ContextMenuLayoutMath` and moved here when a second caller appeared —
  `Services.Root`'s hint tooltip, which that assembly could never have lent it downwards.
- **`UI/ToggleImageButtonWrapper.cs`** — wraps a `Button` + two `Texture2D`s (enabled/disabled) into a
  boolean toggle: `Value` is a `ReactiveProperty<bool>`, clicking flips it, `SetValue` swaps
  `backgroundImage` and the `:checked` pseudo-state. Used standalone (`new`, not DI) wherever a screen
  needs one image-swap toggle button (e.g. `EditorView`'s play/pause button) — not registered in any
  scope.
- **`UI/ButtonMaskGroupWrapper.cs`** — the multi-button "which of these N buttons are currently
  active" state holder, backed by `BH.Shared.Collections.BitMask64` (so it can track well beyond the
  8-ish buttons a naive bool array would comfortably manage). `Add(...)` has three overloads: bind to
  a `View`'s `Show`/`Hide`, bind to a same-named sibling `VisualElement` by name, or bind with no
  auto-behavior (caller supplies `onEnable`/`onDisable`). Diffs old vs. new mask via
  `BitMask64.GetEnableMask`/`GetDisableMask` on every click so only the buttons whose state actually
  flipped get their `Enable()`/`Disable()` called — currently only consumed by `Services.GameEditor`
  (`EditorCreateLevelView`'s preset picker, `EditorSettingsView`/`LevelSettingsView`'s tab groups) but
  lives here as screen-agnostic UI plumbing, same reasoning as `UIUtils`.
- **`ViewsUnmanaged/LoadingImageView.cs`** — the three-dot pulsing loading indicator (`ITickable`,
  drives per-circle `opacity` via `BHMath.PingPong01` with a phase offset per dot). Used by both
  `Services.Menu` (`LevelsView`) and `Services.GameEditor` (`EditorLevelsView`) — any future level-list
  screen that needs a loading state should reuse this rather than re-implementing the pulse.
- **`Audio/`** — every sound the game makes that is NOT a level's own audio, which is the interface
  plus the editor's audio-resource previews. `AppAudioService` is the pool and the one thing that
  plays (registered in `RootScope`, not per screen — a pool owned by a screen cuts off the sound of
  leaving that screen); `UiSound` is the closed list of roles, `UiSoundCatalog` maps each to one of
  the game's own audio presets, `UiSoundClassifier` answers which role an element's USS class means,
  `UiSoundThrottle` keeps a comb of identical clips from adding up in phase, `UiSoundScale` is which
  screen is live and `UiSoundPolicy` is what that screen is allowed to say. **The policy is asked
  inside `PlayUi`**, not in the router that is its loudest caller, because the shared modals,
  `BusyGateService` and the editor's delete all reach the service directly. Volume is PULLED as a
  sound starts rather than pushed by `AudioApplier`, since a one-shot has no state to keep. The
  router itself is `Services.Root`'s `UiSoundRouter` — it needs the panel root, which lives up
  there. See root CLAUDE.md, "Interface sound".
- **`Progress/BusyGateService.cs`** — ONE SLOT, and refusing is the feature. Every write path
  into a level (Save, SaveLevelAs, SaveMetaAs, Delete, LoadLevelAsync, CreateLevelAsync) used to be
  an `async void` with no re-entrancy guard, so two Ctrl+S in a row started two concurrent
  `File.WriteAllBytesAsync` calls against one path. `TryEnter` returning false is what the second
  caller gets. It is still DROPPED — the author pressed the same button twice, they did not ask
  for a second save — but it is no longer **silent**: it sounds `UiSound.Error`, because no save
  and no answer is indistinguishable from a button that does not work. Its `AppAudioService`
  parameter is optional purely because ten fixtures construct this gate directly.
  The gate has to sit in the SERVICE and not only on the
  buttons: a disabled button says nothing to `ShortcutId.EditorSave` or to the command palette. It
  also ticks every spinner from one angle, so no two can drift apart on screen.
  **EVERY write takes the slot, not only the six that go through `EditorService`** — and that was
  the hole, in exactly the paths a VIEW does its own file IO from: `LevelDangerousView`'s package
  export, `BaseLevelResourceView`'s resource reimport, the four `Level*View` exports into the device
  library and `LevelMetadataView`'s logo pair all wrote while the gate stood open. A `BusyButtonView`
  over such a path greys nothing at all, since the flag it follows IS the slot.
  **`BH.Shared.Async`'s `AsyncRunner` is not a second gate and must not be read as one.** Its
  `CallAsync` CANCELS the run in flight and starts another — the right shape for the debounced
  refresh it was written for, the wrong one for a write, where a second press abandons a file
  half-written and the cancelled body runs to its end anyway (nothing links the token to the awaits
  inside it). A button wired to a runner therefore checks `IsBusy` in FRONT of it as well, since the
  runner cancels before the body's own `TryEnter` ever gets to refuse. `Shared.Tests`'
  `AsyncRunnerTests` pins those semantics; `BusyGateServiceTests` pins the composition every fixed
  write button now has — slot taken synchronously before the first await, second press dropped
  whole, the run in flight neither cancelled nor doubled.
- **`Progress/LoadingScreenService.cs`** — app-wide on purpose, and that IS the mechanism: a level
  load spans a screen swap, with the outgoing screen's whole container disposed in the middle of it,
  so no view can hold the state across it. Every `LoadingScreenView` reads it back on build, which is
  what makes the indicator survive a swap with nobody pushing it there. Sessions **nest by counting,
  not by replacing** — one player-visible operation is several nested ones in code, and replacing
  would end the screen at the first inner `Dispose`. It also TIMES what it names, since it is the only
  place that sees every transition of every load. **`BeginScreenLoad` opens on `LoadingStage
  .Unloading`**, before the outgoing screen is torn down: that teardown is the slowest part of leaving
  a run, and opening after it (as this used to) both hid the wait and left it out of every number
  reported. It is not called on boot at all — there is nothing being left there.
  **`BeginScreenLoad` also carries the CANCEL for a whole load**, and that follows from the nesting:
  the stages inside a swap (`Reading`, `Resources`, `Building`) each open a nested session and none
  brings an offer of its own, and a nested session that offers nothing leaves the outer one standing
  (`SetCancel`'s header). So the button appears once, when the swap starts, and covers everything
  until the incoming screen lowers the screen — one offer instead of one per stage.
- **`UI/BusyButtonView.cs`** — the visible half of that single slot: disables a button and lays a
  turning spinner over it. It is only ever an affordance; nothing may rely on it to keep two saves
  from overlapping. The spinner element is created here rather than authored into nine `.uxml`s
  across four screens; the look is `Style.uss`' `.busy-spinner`.
- **`UI/AlignmentPresetGridWrapper.cs`** — a 3x3 alignment picker built out of nine already-
  authored buttons found by a shared name prefix. A near-twin of `Services.GameEditor`'s
  `AlignmentPresetsView` and deliberately not a reuse of it (that assembly is not referenceable from
  here, and its four shape-centroid presets mean nothing outside level content); what the two share
  is the convention — both take their nine points from `BH.Shared.alignment`. It **emits** the
  picked point and owns no value, which is what lets one grid drive a model field, a pair of numeric
  fields, or both.
- **`ViewsUnmanaged/LevelPassphraseView.cs`** — one prompt, two screens, constructed by hand for
  the reason `LoadingImageView` is (both level browsers live in different assemblies with different
  scopes). **It is raised BEFORE the scope switch**, which is the whole design: the passphrase is
  cached first, so by the time the game or the editor loads, nothing downstream knows the level was
  protected. The level card stays visible behind it — `metadata.json` is never encrypted, so
  blacking the level out would hide information the screen already has.
- **`ViewsUnmanaged/PlayerLifeOptionsView.cs`** / **`PlayerSpeedOptionsView.cs`** — paired
  slider+preset-toggle-group controls for picking life count (0/1/3/5-or-custom) and playback speed
  (0.5/1.0/2.0/3.0-or-custom) before starting a level. Both follow the same shape: options group and
  slider are kept in sync in both directions (`OptionsChanged`/`SliderChanged`), and any value outside
  the fixed presets falls into a `default:`/custom bucket highlighted in the last toggle option. Only
  consumed by `Services.Menu`'s `LevelView` (level-detail screen) today; if `Services.GameEditor` or
  `Services.Game` ever need the same "choose lives/speed" control, reuse these rather than duplicating
  the sync logic.

## The control core (`Controls/`)

Everything that turns hardware into avatar movement. `ControlService` is the front door —
everything above it (the avatar services, the on-screen controls, the settings screen) asks that one
type, and everything below it (four drivers, the resolver, the cursor math) is reached from nowhere
else. This is the subsystem the bot substitutes into (`Docs/Bots/README.md` §3), so its shape
matters to more than the settings screen.

- **`ControlService` is a ROOT-lifetime singleton**, unlike almost everything else in this folder,
  and for two pieces of state that have to survive a screen swap: which device was used most
  recently (a pad used in the menu must still be leading when the level starts) and a gyro's
  calibration (recalibrating per screen would put the neutral point wherever the phone was during a
  loading screen).
- **Every active driver is sampled every frame; exactly one of them steers.** Sampling all of them
  is what makes hot switching work with no menu; steering with one is what stops two modes from
  fighting over one avatar — `Absolute` and `Direction` are not values that can be summed.
- **`ControlDeviceResolver` keeps priority and recency apart**, and that is what stops the priority
  list from being decorative: PRIORITY decides the first frame and every tie, RECENCY decides every
  hot switch after that. A switch lands on the frame a device reports real input, measured on
  `ControlSample.HasInput` — an untouched pad reporting zeroes never counts as used, so there is
  nothing left for a debounce to protect. Three gates, all required: **Active** (the player's own
  checkbox), **Permitted** (this platform, `Core`'s `InputPlatformRules`) and **Present** (the
  hardware right now, `IControlDriver.IsPresent`, asked every frame since a pad is unplugged
  mid-level).
- **`IControlDriver` is deliberately tiny**: read hardware, report a normalized `ControlSample`. It
  decides nothing about who is in charge, owns no cursor, and never touches the avatar. Four of
  them, one per `ControlDevice` — `KeyboardMouseDriver`, `TouchscreenDriver`, `GamepadDriver`,
  `DeviceGyroDriver` (the SDK's own enum records why a gamepad is ONE device and not three).
- **A driver reads `ControlContextData` and nothing else** — no `GameData`, no `LevelPlayer`, no
  scope-local service. That is what lets the same four drivers serve the game screen and the
  editor's preview avatar without either knowing about the other, and what makes a driver testable
  by handing it a struct.
- **`ControlSample` leaves the fields its mode does not use at ZERO** rather than filling them with
  a plausible conversion: a driver in `Direction` mode has no cursor, and inventing one would make
  "is there a cursor" answerable two different ways.
- **`ControlInputMath` is the one place screen pixels become camera coordinates.** Two conventions
  meet: the Input System reports pointers in SCREEN pixels with y up, while the camera occupies only
  `camera.rect` of that screen (`GameCameraService` letterboxes to the level's authored aspect every
  frame). A driver that skips either step is off by the bars, upside down, or both.
- **`ControlPointerGuard` is an ALLOW-LIST, not a deny-list.** A press that lands on the UI belongs
  to the UI, and nothing in the input stack says so on its own — a driver reads the mouse one
  layer below UI Toolkit, so the click opening the pause menu would also walk the avatar onto the
  button. A deny-list has to name what counts as interactive and is wrong somewhere (the editor's
  timelines take drags without being focusable); an allow-list is told once per screen where the
  game is, and everything laid on top blocks by being on top. The surface is marked in UXML.
- **`CursorDamageGate` answers all three damage stages** (see `AvatarController`'s header), because
  the one thing a player cannot do during the knockback is steer, and a cursor left drawn there is a
  target the avatar is visibly refusing to chase. A cursor the player is HOLDING is left alone; one
  they are not is hidden and comes back **under the avatar** wherever the knockback carried it; and
  grabbing the cursor at any point ends the suppression at once — an explicit gesture outranks a
  state this type inferred. Pointer devices only.
- **`OnScreenLayout` is shared by the touch driver and the view that draws the controls**, on
  purpose: two copies of that arithmetic means a button a player can see but not press, or the
  reverse, and neither is visible in a screenshot. Sizes are a fraction of screen HEIGHT, so a
  thumb-sized control stays thumb-sized from 4:3 to 21:9.
- **`InterfaceDeviceTracker` is in this folder but is NOT part of the control core.** It answers
  which device is driving the INTERFACE - a pad switched off for steering still moves a menu, and in
  the menu the avatar is driven by a bot - and it is pure: `Services.Root`'s `InterfaceDeviceService`
  samples the devices and this decides which switches are worth announcing. The first answer of a
  session never is (`Tests/InterfaceDeviceTrackerTests`).
- **`ControlBindings` reads the SDK's masks by POSITION, not by symbol** — South, not Cross or A
  — so a player switching pad brands keeps the binding and only the glyph changes. Edges use
  `WasPressedThisFrame`: a dash is an edge, and reading the level would re-fire it every held frame.
- The player-facing surface is `Services.Root`'s `Controls*View` set (eight views, registered by all
  three screen scopes); the authored model is the SDK's `ControlsSettings`.


## Levels

`Levels/LevelBrowserView.cs` is THE level browser - one of them, hosted by both the menu's
`LevelsView` and the editor's `EditorLevelsView` over one `LevelBrowser.uxml`. The two screens
were near-identical copies before, down to both having a `search` field whose handler was a
`Debug.Log`; neither had ever filtered anything.

- **What the hosts keep is what actually differed**: what choosing a row means (play it, or open
  it for editing), and the editor's busy gate and unsaved-changes guard.
- **It reuses the search stack's VOCABULARY, not its pipeline.** `SearchCell` draws the rows,
  `SearchMatcher` ranks them, `SearchHighlight` marks the matched characters - so a level row
  looks and sorts like a shape row. It does NOT go through `SearchService`/`SearchIndexService`:
  that index is built around the CONTENTS of one level being edited, and registering levels as a
  twelfth domain would put every level on disk into the editor's command palette.
- **Source chips are built from the sources that exist**, not from an enum - which of them a
  build has is its `BuildSpec`'s decision (`Core`'s `ILevelSource`), so a closed set would have to
  name every store this game ever ships to. The row hides itself below two sources, and the last
  live chip refuses to switch off, since a browser showing nothing reads as broken rather than as
  filtered.
- **The grid/list toggle is the one control the editor's search does not have**, and levels are
  the one domain that earns it: a cover is worth seeing and so is a description, and no single
  cell shape shows both. Orientation picks the default (grid in portrait, list in landscape); the
  player can override it.
- **The layout classes go on the element carrying `.browser`, never on the TemplateContainer.**
  Both hosts reach the browser through `<ui:Instance>`, so what `root.Q(name)` returns is the
  container and the browser proper is its child. Writing `browser--grid` onto the container left
  the inner element's authored `browser--list` in place, both matched the content-container rule
  at the same specificity, the LATER rule in the sheet won, and the grid laid out as a column -
  the toggle looked like it did nothing at all. That is a trap for any shared template whose
  behaviour is a class on its own root.
- **A cell gets its ground from the HOST surface, not from `SearchCell`.** In the editor the
  browser sits inside a `bg1` modal; on the menu it is laid straight over the live background, so
  `LevelBrowserStyle.uss` gives `.browser .search-cell` a plate and scales the cell up (the
  picture doubles, the type grows by half). Every one of those rules is scoped under `.browser`
  on purpose: the same element draws thirty-row pickers in the editor and must stay compact there.
- **`browser-leading` is an empty slot at the head of the search row**, for whatever the host
  wants beside the field - the menu moves its own Back button into it, so the two share one line
  instead of Back owning a row. Back stays authored in the SCREEN's markup, because it belongs to
  the screen: the editor's copy of the browser has no Back at all.
- **A card carries a CONTEXT MENU, opened by a hold or by a right click**, and both gestures are
  registered once per POOLED cell in `EnsureCells` beside the click - a cell is rebound on every
  keystroke, so anything added per bind piles up on it for the session. The rows are built by
  `Levels/LevelCardMenuItems`, a static over plain values, because UI Toolkit dispatches nothing
  outside a live panel and what this decides is which row deletes files
  (`Tests/LevelCardMenuItemsTests`).
- **The hold has to SWALLOW the click that follows it.** `LongPressGesture` deliberately does not
  consume the press - in the hierarchy that is the point - so without the guard a hold would open
  the menu *and* open the level behind it. A fresh pointer-down clears the mark, which is what keeps
  a hold that wandered off the card from eating an unrelated click later. The click handler also
  takes button 0 only, since the secondary press has a gesture of its own.
- **The menu belongs to the PANEL, not to this view.** It is `Services.Shared`'s `ContextMenuView`
  in the panel's `overlay-host`, so it survives a screen swap - hence `CloseMenu()`, which every
  host calls when it hides, and the `Hide()` in `Dispose`.
- **Which level may be deleted is the HOST's answer** (`SetDeletePolicy`), because it is not the
  same question in the two of them: the menu asks only `LevelsExplorer.IsWritable`, the editor also
  refuses the level it currently has open - that one is deleted through `EditorService.Delete`,
  which disposes it. Absent, nothing is deletable. `DeleteRequested` is the browser's whole part in
  it; confirming and carrying it out is the host's, exactly as opening a row is.
- **`Levels/LevelWritability`** is the rule behind that first half, lifted out of the editor's own
  browser host once the menu's browser needed the same answer (`Tests/LevelWritabilityTests`).
  **`Levels/LevelCacheOrphans`** is the other pure piece: which kept files belong to levels no
  source lists any more, and it REFUSES on an empty known set - a scan comes back empty for reasons
  that are not "this device owns no levels", and treated as an answer that deletes the whole
  history of the device (`Tests/LevelCacheOrphansTests`).

## Statistics (the pure half)

`Statistics/` holds everything about a run that can be decided without Unity: `RunAccumulator`
(one run, accumulated), `RunSnapshot` (what it amounted to), `RunOutcome`, `StatisticsMath` (the
arithmetic and the merge rules), plus `LevelProgressBadge`/`ILevelProgressSource` for the browser.

- **It is here rather than in the SDK for one reason**: `StatisticsMath.ProfileOf` reads a
  `LevelPlayerInfo`, which belongs to `GamePlayer`. Everything else would have been at home there.
- **It is here rather than in `Services.Game` for a better one**: that assembly's only test project
  is the PlayMode bot corpus, where every case is `5_extreme`. Anything left in the collector is
  effectively untested; anything moved here runs in the ordinary EditMode lane
  (`Tests/RunAccumulatorTests`, `Tests/StatisticsMathTests`).
- **The accumulator owns no clock and no engine call.** Time, frames and the avatar's running
  counters are all handed in, which is what makes the three lifecycle traps it is built around
  reproducible in a test - a rewind that must not lower progress, a death that does not end the run,
  a restart that must not become a clear.
- **`ILevelProgressSource` is how the browser gets progress without looking upwards.** The level
  browser lives in this assembly and the statistics service lives in `Services.Root`, above it; one
  read-only interface implemented up there and handed down inverts that with no asmdef change - the
  same shape `ISearchLimits` already uses for one number. The menu hands it over and the editor does
  not, which is the whole of "the editor lists levels without loading anything about them".

## Search

`Search/` is the query engine, and it is here rather than in the editor because **two hosts share
it**: the editor's command palette and resource pickers, and the menu's level browser. It arrived
from `Services.GameEditor` whole - `SearchService`, `SearchIndexService`, `SearchSourceRegistry`,
the `ISearchSource`/`ISearchProvider` contracts, the value types under `Models/`, and the shared
`SearchCell`/`SearchFilterBar` under `Views/`.

- **The index does not know who invalidates it**, and that is what let it move. It used to
  subscribe to `LevelEditor.AnyApplied` and `PlayerService.LevelInitialized` itself; it is now a
  passive store with `InvalidateAll`/`Invalidate(mask)`/`QueuePatch`, and whoever owns the content
  calls them - `Services.GameEditor`'s `EditorSearchInvalidator` for a level being edited. The same
  inversion `KeybindingsService` makes about which screen is live.
- **`ISearchLimits` is one number behind an interface** for the same reason: `SearchService` used
  to take `EditorSettings` whole to read `Search.MaxResults` off a ScriptableObject a host with no
  editor does not have.
- **A provider stays with its host.** The eleven that read a level being edited are still in
  `Services.GameEditor`, and so is `SearchInvalidation`, which is the only thing that understands
  a `LevelEditorOperation`. What crosses the boundary is a domain mask and a list of ids.

## Conventions specific to this folder

- **`Tests/` here is also where the project's LOCALIZATION LOCKS live**, which is unusual enough to
  say out loud: two of them are not about this assembly at all, they are about the whole project's
  text, and they sit here because `Services.Shared.Tests` is the only `includePlatforms: ["Editor"]`
  test assembly that could be given the references they need.
  - `LocalizationCoverageTests` reads FILES ONLY — authored `text`/`label`/`title`/`tooltip`/
    `placeholder-text` with no binding, and key literals in this project's source that break the
    grammar. It needs no reference to anything.
  - `LocalizationTableTests` needs the TABLE, and therefore the `Unity.Localization` +
    `Unity.Localization.Editor` + `Services.Editor` references this asmdef now carries. It asserts
    "every key declared in code has an entry" and "every hint key in markup is valid and of one
    kind" by CALLING the Editor tools (`LocalizationKeyAudit`, `HintKeyValidator`) rather than
    rescanning: those own the rules about which literals count, which paths are skipped and which
    keys are derived at runtime, and a second copy here would drift from the tool the author runs.
  - Those references went in through the AssemblyBuilder asset
    (`Assets/Code/Architecture/Services/Tests/Services.Shared.Tests.asset`), per the project
    convention — never by hand-editing the asmdef's GUID list.
  - Deliberately NOT asserted: orphan entries and retired term spellings. An entry can legitimately
    be used from somewhere no scanner looks, and a wording call is not a defect; both stay reports
    (`Audit Orphan Entries`, `Audit Terms`).
- Per root CLAUDE.md's Testing section, the non-Unity-touching pieces here still worth covering are
  `Utils/UIUtils.cs` (pure math) and `GameData`'s `Assert*`/`Set*`/`Clear*` triads.
- **UniRx `Subject` vs. plain C# `event`**: `GameCycleService` follows the project-wide UniRx
  convention; `GameData.OnSettingsChanged` is a plain `event Action<UserSettings>` and is the one
  deliberate exception in this folder — match whichever pattern the file you're editing already uses,
  don't silently "fix" `GameData` to UniRx as a drive-by change.
- **Manually-`new`'d helpers vs. DI-registered services**: `ToggleImageButtonWrapper`,
  `ButtonMaskGroupWrapper`, `PlayerLifeOptionsView`, `PlayerSpeedOptionsView`, `LoadingImageView` are
  all constructed directly (`new X(...)`) by the parent `View` that owns them, not resolved through
  VContainer — they're view-local UI composition helpers, not services. Only `SettingsView` (and the
  handful of files in `Services/Root`) are registered through a `*Scope.cs`.
- **`SettingsValues`' flat one-field-per-line style is intentional** (see above) — resist the urge to
  collapse it into a reflection-driven or dictionary-driven loop; every other file in this folder that
  touches `UserSettings` fields (`SettingsView`, any future settings-adjacent view) should match this
  same explicit style rather than introducing a second pattern for the same job.
