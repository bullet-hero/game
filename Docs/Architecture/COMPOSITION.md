# Composition root (VContainer)

How the game is assembled and how a screen swap works. Genuinely cross-assembly: `Services.Root`
owns the machinery, and every screen assembly plugs into it, so no single folder's `CLAUDE.md` can
be the record. Each scope's own `## Composition root` section describes what that scope registers.

## `RootScope` is the persistent root `LifetimeScope`

`Services/Root/RootScope.cs`. It registers the app-wide singletons: resource and level loading
(`ResourceManager`, `FileLoaderService`, `LevelLoaderService`, `LevelStateBuilder`, `LevelPlayer`),
`ScopeManager`, `UserLogger`, `RootEntryPoint`.

## There is exactly ONE `PanelRenderer` in the game, and it belongs to `RootScope`

Each screen used to build its own from its own `VisualTreeAsset`, which meant `ScopeManager.Load`
destroyed the outgoing panel and waited frames for the incoming one - and in that gap there was no
panel for the loading screen to draw into, so a screen swap flashed black no matter what the loading
service said.

`RootScope` builds the panel from `Assets/UI Toolkit/UXML/Root.uxml` once per session, waiting for
the tree exactly as every screen used to: `PanelRenderer` - which replaced the deprecated
`UIDocument` in Unity 6.5 - keeps `rootVisualElement` internal, and only a `RegisterUIReloadCallback`
reaches it. `ScreenPanel` is what captures it.

`Root.uxml` is two sibling hosts in a fixed order:

- **`screen-host`** - where a screen's subtree goes.
- **`overlay-host`**, after it - what must stay above every screen: the loading indicator, the error
  window, the hint surfaces, the stats overlay.

## A screen is a `ViewLayer`, not a panel

`SimpleUITK`'s `ViewLayer` instantiates a screen's `.uxml` into `screen-host`, registers that
screen's views in the app-wide `ViewManager` **under itself as owner**, and on `Dispose` unregisters
exactly those (`ClearOwner`) before detaching the subtree - in that order, because a view releases
what it claimed by touching its own elements.

`Services/Root/Utils/RootChildLifetimeScope.cs` is the abstract base that builds one per screen,
registers `RootChildService`, then delegates to `ConfigureChild(builder, layer)`. A screen resolves
its elements from `layer.Root` exactly as it used to from the panel root.

## A screen swap is asynchronous, and the wait is the point

`ScopeManager.Load` raises the loading screen on the screen being **LEFT**, waits two frames for it
to be painted, and only then tears that screen down and builds the next one.

Raising it after the teardown - as it did while each screen owned a panel - ran the whole swap (on
the way out of a run, a whole level being disposed) inside a frame that had not drawn the indicator
yet, so it appeared for the 40-50 ms left at the end. The clock starts there too, which is what makes
the reported total cover the teardown; `LoadingStage.Unloading` names it, so a level's disposal is no
longer charged to `Reading`.

**Boot is the one transition with no loading screen**: nothing is being left, and the indicator would
only stand in for the menu that is about to appear.

## What every screen shares is registered once, in `RootScope.ConfigureSharedUI`

Settings (with all seven Controls panels, the Keybindings tab and the Other tab's storage cleanup),
the error window, the loading screen, the hint surfaces, the stats overlay, and the game's ONE
context menu plus its two confirmation windows - `ContextMenuView`, `DangerousActionView`,
`LevelDeleteView`.

Those last three moved up from the editor when the level browser needed them: declared in
`EditorScreen.uxml` they rendered UNDER the settings screens drawn over it, and `Services.Menu`
cannot see `Services.GameEditor` at all.

**Every unmanaged view registered here implements `IInitializable`** - `RegisterViewUnmanaged` does
not register one AS a `View`, so nothing else runs its `InitializeImpl`, and nothing may `AddChild`
it as well. They were previously registered three times over against three copies of the same markup.

`KeybindingsService` moved with them and is app-wide now: which screen is live is state it is told
(`SetContext`, pushed by each screen's `RootChildService` and reset to `Global` on unload), not a
constructor argument.

## The four screens

Each derives from `RootChildLifetimeScope` and is its own asmdef: `Services/Menu/MenuScope.cs`,
`Services/Game/GameScope.cs`, `Services/GameEditor/EditorScope.cs`, `Services/Sandbox/SandboxScope.cs`. Each registers its own services
and UI Toolkit views via `builder.RegisterView<T>(root, "element-name")` /
`RegisterViewUnmanaged<T>(...)`, from the vendored `SimpleUITK` plugin.

`Services/Root/Services/ScopeManager.cs` swaps the active child scope at runtime by key, using prefab
bindings defined on a `ScopeManagerSettings` asset (`BootKey` plus a `Key -> LifetimeScope prefab`
map). This is how the game transitions between Menu / Game / in-game Editor / Sandbox.

## Where shared code lives

- `Services/Shared` - cross-screen singletons and views used by more than one scope: `GameData`,
  `GameCycleService`, `KeybindingsService`. The shared `SettingsView` lives in `Services/Root`.
- `Services/Editor` - genuine **Unity Editor** tooling (`StyleGenerator`, `PlayerPrefsViewer`,
  `ThemeMatrixPresetScriptableEditor`, `HintKeyValidator`, and the whole `Localization/` folder),
  unrelated to the in-game level editor. Its own `Services.Editor.asmdef` is
  `includePlatforms: ["Editor"]`, which is what lets it reference `Unity.Localization.Editor` and
  open the string table; read `Assets/Addressables/CLAUDE.md` before touching anything under
  `Localization/`. Two of its checks are also asserted by `Services.Shared.Tests` (`Audit Keys`,
  `Validate Hint Keys`) - the tests CALL these tools rather than restating their rules.

The one exception to "Editor tooling lives in `Services/Editor`" is `Assets/Code/Core/Editor`
(`Shapes/ShapePresetGenerator` + `ShapeIdCodeEmitter` + the settings asset that drives them), which
needs `Core`'s own types and therefore has a real `Core.Editor.asmdef`.

## New features

Register in the relevant `*Scope.cs` rather than resolving services manually. New asmdef reference
changes go through the AssemblyBuilder assets in `Assets/Code/Architecture/` (a Unity Editor menu
tool) rather than hand-editing generated `.asmdef` GUID lists, to keep the two in sync.
