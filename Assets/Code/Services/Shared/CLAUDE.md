# CLAUDE.md — Assets/Code/Services/Shared

This file is scoped to `Services.Shared` (asmdef), the grab-bag of DI singletons, UI Toolkit views,
and static helpers used by **more than one** screen assembly (`Services.Game`, `Services.Menu`,
`Services.GameEditor`). It depends on `Core`, `GamePlayer` (`LevelPlayer`, `CollisionResult`), `Shared`
— it does NOT depend on `GameEditor`/`Services.GameEditor`/`Services.Game`/`Services.Menu`; nothing
here should reference a specific screen's domain logic.

Read root `CLAUDE.md` first for project-wide rules (code/text first, Unity assets only in small
reported edits, no `.asmdef` creation, English-only comments, UIToolkit `.uxml` yes/`.uss` no,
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
- `GameSettings` (the `ScriptableObject`) — each consuming `*Scope` declares its own
  `[SerializeField] GameSettings` and does `builder.RegisterInstance(_gameSettings)`; these are meant
  to point at the same underlying asset in the Editor, but that's an Editor-authoring convention, not
  something this assembly enforces in code.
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
- **`GameSettings.cs`** — tiny gameplay-tuning `ScriptableObject` (currently just `DamageTimeout`).
  Not to be confused with `GameData.Settings` (`UserSettings`, the persisted player-facing options) —
  this is designer-facing/build-time tuning, that is player-facing/save-file data.
- **`GameCycleService.cs`** — life/damage/death state machine for whichever screen owns gameplay
  simulation (`Services.Game` today). Subscribes to `LevelPlayer.OverlapDetectionProvider.IsCollided`;
  exposes `GameAlive`/`GameDamage`/`GameDeath` as UniRx `Subject`s (this one *does* follow the
  project's event convention). `DamageTimeout` is a debounce window (`GameSettings.DamageTimeout`)
  during which further collisions are ignored — check `DamageTimeout`/`LifeCount <= 0` before assuming
  every `IsCollided` tick produces a `GameDamage` emission.
- **`KeybindingsService.cs`** — thin wrapper around the generated Input System `InputActionAsset`
  (`InputSystem.actions.FindAction("...")`), one `InputAction` field per named action
  (Move/Look/Action/Interact/Space/Previous/Next/Shift/Control/Delete/Cancel, plus `Digit1Action`..
  `Digit7Action` bound to the bare `"1"`..`"7"` action names — the field name and the asset's action
  name deliberately differ there, since a C# identifier can't start with a digit) plus `SubscribeXxx`
  helpers that return an `IDisposable` unsubscribe handle. The digit actions are consumed by
  `Services.GameEditor`'s `GizmosModeKeybindingService` (gizmo mode 1..7); like every raw InputSystem
  binding they fire regardless of UI Toolkit focus, so a handler must guard with
  `UIFocusUtils.IsEditingText` or typing a digit into any number field also triggers it.
  The modifier composites are the other family here: `Copy`/`Paste`/`Duplicate` and `Search` are
  `OneModifier` (Ctrl + a letter that is otherwise a character an author types), and
  `SearchCommands` is the one `TwoModifiers` binding, Ctrl+Shift+P - the editor's two search
  surfaces, see `Services.GameEditor`'s "Search" section. Adding one means editing
  `Assets/Settings/InputSystem_Actions.inputactions` as well as this file.
  `MoveDirection`/`LookDirection` return the
  *normalized* `Vector2` read each call — don't cache these across frames if the stick could move.
  **Temporary virtual input layer** (`TODO` on the block): `VirtualMoveDirection` (a settable
  `Vector2` summed into `MoveDirection` before normalization) and `VirtualSpace`/`PressVirtualSpace`
  (a `Subject<Unit>` standing in for a Space press, consumed by `Services.Root`'s
  `BaseAvatarService`) exist so `Services.Game`'s on-screen phone controls (`TouchControlsView`) can
  feed input without any gameplay code knowing touch exists. It is a placeholder for a synthesized
  InputSystem device, which would need no seam here at all — don't grow it into a general
  "alternative input" API.
  Action names here must exactly match action map entries in the Input System asset; if you need a
  new bindable action, add it to the asset first, then add the matching field/`SubscribeXxx` pair here
  following the existing naming.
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
  not registered per-scope), `AvatarController` (pure C# per-frame physics/animation math — movement,
  dash, blink, squish, emote blending), `AvatarEmote`/`AvatarInitData`/`AvatarRunData`/
  `AvatarShowMask`/`AvatarSkinState` (the plain data models `AvatarController`/`AvatarData` operate
  on — one-time layout, per-frame pose, visibility flags, cosmetics). The generic per-frame lifecycle
  glue (`PlayerService` subscriptions, keybinding wiring) lives in `Services.Root`'s
  `BaseAvatarService`; the live-avatar dictionary lives in `Services.Root`'s `InframeAvatarService`.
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
- **`ViewsUnmanaged/PlayerLifeOptionsView.cs`** / **`PlayerSpeedOptionsView.cs`** — paired
  slider+preset-toggle-group controls for picking life count (0/1/3/5-or-custom) and playback speed
  (0.5/1.0/2.0/3.0-or-custom) before starting a level. Both follow the same shape: options group and
  slider are kept in sync in both directions (`OptionsChanged`/`SliderChanged`), and any value outside
  the fixed presets falls into a `default:`/custom bucket highlighted in the last toggle option. Only
  consumed by `Services.Menu`'s `LevelView` (level-detail screen) today; if `Services.GameEditor` or
  `Services.Game` ever need the same "choose lives/speed" control, reuse these rather than duplicating
  the sync logic.

## Conventions specific to this folder

- **This assembly has no `Tests/` directory yet.** Per root CLAUDE.md's Testing section, the
  non-Unity-touching pieces here worth testing first are `Utils/UIUtils.cs` (pure math) and
  `GameData`'s `Assert*`/`Set*`/`Clear*` triads — create `Assets/Code/Services/Shared/Tests/` and the
  test file even without a `Services.Shared.Tests.asmdef`, and ask the author to add that asmdef
  (Rule 5), rather than skipping the test.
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
