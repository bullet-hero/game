# AGENTS.md - `Assets/Code/Services/Root`

Read the root `AGENTS.md` first - it carries the project-wide rules. This file only adds
folder-local context.

`Services.Root` (asmdef) is the **persistent root composition layer**: the `LifetimeScope` that
lives for the whole app session, app-wide singletons (resource/level loading, the frame-simulation
driver, logging, screen switching), the ONE UI panel, and the base classes every other `Services.*`
scope's "inframe" per-frame services derive from. Depends on `Core`, `GamePlayer`,
`Services.Shared`, `Shared`, plus `BH.SDK`.

**This layer's documentation is per-subfolder.** Read the relevant file below before editing a file in that folder.

## Folder index

| Folder | Owns | File |
|---|---|---|
| `Models/` | `PlayData` (the playback-state blob), `ErrorReport`, the two settings models | `Models/AGENTS.md` |
| `Services/` | the app-wide services: playback, screen swap, navigation, appliers, statistics, libraries | `Services/AGENTS.md` |
| `Utils/` | the inframe base classes, `ScreenPanel`, `RootChildLifetimeScope`, settings helpers | `Utils/AGENTS.md` |
| `Views/` | the shared Settings screen (Controls, Keybindings, Quick Setup) and the error window | `Views/AGENTS.md` |
| `ViewsUnmanaged/` | hints, tooltips, the stats overlay, the loading screen, Settings > Other | `ViewsUnmanaged/AGENTS.md` |

## Invariants

- **`RootScope` registers `ErrorReportService` FIRST** - its hooks must be wired before any other
  member's `Initialize`/`Start` can throw. The `BuildSpec` is resolved once
  (`BuildSpecResolver.Resolve`), never `RegisterInstance`d: it is the asset-exclusion mechanism.
  Full order and traps: `Docs/Architecture/COMPOSITION.md`.
- **Every service here is a singleton for the whole session** - it outlives every
  `ScopeManager.Load`/`Unload`. Fresh per-load state belongs in a screen scope or off
  `PlayerService.LevelStarted`/`LevelStopped`. Screen scopes inject the one `GameData`, never build one.
- **One `PanelRenderer` for the app**, built by `RootScope.Awake` from `Root.uxml`
  (`screen-host`, then `overlay-host`). `OverlayUIPanelService` is constructed BY HAND first, so the
  panel has a target texture before the component exists. A screen is a `ViewLayer` in
  `screen-host` (`RootChildLifetimeScope`, marked `safe-area-bleed`); what every screen shares is
  registered once in `RootScope.ConfigureSharedUI`. `Docs/Architecture/COMPOSITION.md`.
- **The UI renders into its own texture**, composited by `Shared`'s `OverlayUICompositeFeature` - no
  overlay-panel configuration survives URP post-processing. Depth-stencil, exactly screen-sized,
  clearing; `Dispose` restores every `PanelSettings` field. Camera bounds letterbox the LEVEL, never
  the UI. `Docs/Issues/UI_OVERLAY_HISTORY.md`.
- **No UI clipping sweep belongs here** (`PanelClipFix` is deleted, and the hint was never the cause).
  `Docs/Issues/UI_OVERLAY_HISTORY.md`.
- **`SafeAreaService` insets every screen with MARGINS, never padding** (a root padding is a silent
  no-op on absolute children); `safe-area-bleed` / `safe-area-ignore` steer the walk.
  `Docs/Architecture/UI_LAYOUT.md`.
- **`OrientationService` (`Services/OrientationService.cs`) gates every write on a change** (an
  Android configuration change and surface recreation otherwise); it locks an AXIS through
  `Screen.autorotateTo*`, never a side.
  `Docs/Architecture/SCREEN_ORIENTATION.md`.
- **`DisplayApplier` is the ONLY writer of the URP render scale**; `AudioApplier` MULTIPLIES Game volume
  into `LevelPlayer.GameVolume`, never overwrites it. `Docs/Architecture/ENGINE_SETTINGS.md`.
- **The CJK fallbacks are `UiFallbackFontService`'s, loaded from Addressables** (`PanelTextSettings.asset`'s
  list stays empty); a fallback `FontAsset` must come from an IMPORTED `Font`. `Docs/Architecture/CJK_FONTS.md`.
- **New inframe services in other assemblies subclass a `Utils/Base*InframeService`** rather than
  hand-rolling `IInitializable`/`ITickable`. `Docs/Architecture/INFRAME_SERVICES.md`.

## Docs

| Question | File |
|---|---|
| What does `RootScope` register, in what order, and how does a screen swap work? | `Docs/Architecture/COMPOSITION.md` |
| Why does the UI render into a texture, and what was ruled out? | `Docs/Issues/UI_OVERLAY_HISTORY.md` |
| Safe area, `covers-world`, corners | `Docs/Architecture/UI_LAYOUT.md` |
| Who locks the orientation, and how? | `Docs/Architecture/SCREEN_ORIENTATION.md` |
| Anti-aliasing, display, audio - how a setting reaches the engine | `Docs/Architecture/ENGINE_SETTINGS.md` |
| Window, vsync, F11 / low memory | `Docs/Architecture/WINDOW_AND_DISPLAY.md` / `Docs/Architecture/MEMORY_PRESSURE.md` |
| How are Chinese, Japanese and Korean drawn, and why every build carries them? | `Docs/Architecture/CJK_FONTS.md` |
| The inframe base classes, avatar and cursor services | `Docs/Architecture/INFRAME_SERVICES.md` |
| Where do the UI and Editor UI volumes go? | `Docs/Architecture/INTERFACE_SOUND.md` |
| What is a build allowed to contain? | `Docs/Architecture/BUILD_SPECIFICATIONS.md` |
