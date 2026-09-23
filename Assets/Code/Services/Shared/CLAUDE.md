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

**This layer's documentation is per-subfolder.** Each file below loads only when you touch a file in
that folder.

## Folder index

| Folder | File | Size |
|---|---|---|
| `Audio/` | `Audio/CLAUDE.md` | 334 tok |
| `Avatars/` | `Avatars/CLAUDE.md` | 566 tok |
| `Build/` | `Build/CLAUDE.md` | 350 tok |
| `Controls/` | `Controls/CLAUDE.md` | 1544 tok |
| `Elements/` | `Elements/CLAUDE.md` | 477 tok |
| `Levels/` | `Levels/CLAUDE.md` | 1394 tok |
| `Progress/` | `Progress/CLAUDE.md` | 991 tok |
| `Search/` | `Search/CLAUDE.md` | 404 tok |
| `Statistics/` | `Statistics/CLAUDE.md` | 756 tok |
| `Steam/` | `Steam/CLAUDE.md` | 325 tok |
| `Storage/` | `Storage/CLAUDE.md` | 234 tok |
| `UI/` | `UI/CLAUDE.md` | 1068 tok |
| `Utils/` | `Utils/CLAUDE.md` | 894 tok |
| `ViewsUnmanaged/` | `ViewsUnmanaged/CLAUDE.md` | 631 tok |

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

## Files with no folder of their own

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
    through any more — Prefab Mode is a data editor over the template's own `Objects`, with no live
    preview tied to any specific placement (`PrefabTimelineView`'s own header comment).
    `PrefabModeService` still keeps its own local `ActivePlacement`/`ActivePrefab` for breadcrumb/
    UI-label purposes only.
  - **THIS PAIR IS WHAT "WHICH IDS" MEANS.** An `ObjectId` is unique only inside its own scope, and
    `Services.GameEditor`'s `SelectionService` holds ids of whatever `ActiveObjectScope` points at —
    the level's outside Prefab Mode, the open template's inside it. A surface resolving a selected id
    against `LevelState`/`LevelFrameState` therefore has to check `ActivePrefabId` first; one
    resolving through `ActiveObjectScope` never does. `SelectionService.Select` used to be a no-op
    while `ActivePrefabId` was set, which is what made multi-selection impossible in Prefab Mode.

- **`GameSavesService.cs`** — SuppressGameSaves: whether the game writes ITS OWN saves this session.
  **Gated, at three funnels and nowhere else**: `settings.json` (`FileLoaderService.Save`, the
  flag this service pushes down) and `Services.Root`'s `StatisticsStore.FlushAsync`/`FlushBlocking`
  (global and per-level statistics). **Deliberately not gated**: everything the player does with
  levels (save, save-as, export, library save/delete, copy, delete, import), the error report's Save,
  and the editor's autosave and backups, which keep their own switch. In-memory changes still apply;
  a setting changed while suppressed lasts the session. **Never persisted**: the mode answers "may
  this process write", and a switch stored in the file it stops being written could only ever be
  turned on. Every launch starts off; three reasons turn it on (`GameSavesSuppression` flags) -
  `--suppress-game-saves` (nothing lifts it), a newer `settings.json` or global statistics file
  (lifted only by "Overwrite data"), and the Settings → Other toggle. Leaving the mode - overwrite,
  discard of what was played meanwhile - is `Services.Root`'s `GameSavesFlow`, which can reach the
  statistics store this layer cannot.

- **`GameSettings` is GONE.** It was a `ScriptableObject` holding one number, `DamageTimeout`, which
  is now `BH.SDK.Rules.AvatarRules.DamageTimeout` — the same freeze the rest of the avatar's balance
  took, and for the same reason (root `CLAUDE.md`, "The avatar's movement"). Four scopes lost a
  `[SerializeField]` and a `RegisterInstance` with it. What remains under the name "settings" here is
  `GameData.Settings` — `UserSettings`, the persisted player-facing options, which was always a
  different thing and is easy to confuse with what this used to be.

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

- **Localization moved DOWN, to `Shared/Localization/`.** `ILocalizedText`, `EnumKeys`,
  `LocalizedBinder` and `LocalizedEnumDropdown<T>` used to live here; they are `BH.Shared.Localization`
  now, because the domain layer (`GameEditor`'s `Composites/Values/*ValueView`) has enum dropdowns a
  player reads and cannot reference this assembly. Nothing about the contract changed - only which
  asmdef owns it.

- **`Views/SettingsView.cs`** — the shared full-screen Settings UI, reused as-is by every screen (see
  registration pattern above). Wraps `Utils/SettingsValues` (below) for the actual field bindings;
  debounces any-field-changed via `AsyncRunner` (`BH.Shared.Async`) and persists through
  `FileLoaderService.DebounceSave` before calling `GameData.SettingsChanged()`. `Reset()` restores
  `GameData.Settings` defaults and re-pushes into the UI — if you add a new setting, make sure
  `UserSettings.Reset()` (SDK-side) covers it too, or Reset silently leaves it unchanged.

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
