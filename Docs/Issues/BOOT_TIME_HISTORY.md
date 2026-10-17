# Boot time on a phone

> **Status:** CJK fallbacks moved out of the boot data, built 2026-10-17; measured on a device in a
> Debug build (menu 2.2 s sooner). The settings screen kept out of the first frame, 2026-10-17 (menu
> another 0.44 s sooner). Release numbers and the APK size are not recorded yet.

A phone took 10-15 s from launch to the menu. This file holds where that time goes, what was moved
out of it, and the two measured candidates nobody has touched yet. The plan that did the work is
`Docs/Plans/BOOT_CJK_FONTS_PLAN.md`; how the fonts load now is
`Docs/Architecture/CJK_FONTS.md`.

## Where the time goes

**Scope:** Xiaomi 2209116AG (Adreno 618, Android 13), `ANDROID_FREE_Debug` (Development, Autoconnect
Profiler, no `BH_USE_BURST`), `gv 1.2.0`, logcat timestamps from process start, 2026-10-17. One run.

| t, s | stage |
|---|---|
| 0 - 1.05 | Android / Java up to Unity |
| 1.66 - 4.21 | nothing logged until `InitializeScriptEngine OK` (IL2CPP start) |
| 4.44 - 5.74 | graphics device, PSO cache |
| 5.83 - 7.62 | loading `Game.unity` (ends at `UnloadTime`) |
| 7.62 - 10.82 | Awake/Start up to the first render (URP pipeline created at 10.82) |
| 10.82 - 12.23 | waiting for the panel, `RootScope.Build` |
| 12.23 - 12.9 | `RootEntryPoint` → `MenuScope` → `StartMenuView` |

## What the one scene dragged in

**Scope:** the `ANDROID_FREE_Release gv1.3.0 TEST` APK, unpacked 2026-10-17, before this change.

Nothing but localization was in Addressables, so everything `Game.unity` references transitively was
in `assets/bin/Data/data.unity3d` and read before the first frame:

- `data.unity3d`: 25.45 MB packed (LZ4HC), 44.71 MB unpacked; its `sharedassets0.assets` 36.17 MB.
- **~25.8 MB of that was embedded TrueType data** - the eight static Noto Sans SC/TC/JP/KR faces,
  reached by one chain: `Game.unity` → `PanelSettings.asset` → `PanelTextSettings.asset` (fallback
  list) → the four dynamic `-Regular SDF` assets (a dynamic `FontAsset` ships its imported `Font`) →
  each one's weight table → its `-Bold SDF`.
- UniText's level fonts were NOT in it: `UniTextFont.sourceFont` is editor-only and the payloads ship
  as `StreamingAssets/UniText/Fonts/*.ufontz` (5.15 MB in all), read on first use.
- The Addressables bundles held localization only (~1 MB).
- Native: `libil2cpp.so` 185 MB, `global-metadata.dat` 32 MB.

What changed: the eight faces are the `UI Fonts CJK` Addressables group and the asset's fallback list
is empty; `UiFallbackFontService` loads them before the first screen for a CJK reader and after it for
everyone else.

## Measurements

**Debug, before and after.** Scope: the same phone, `ANDROID_FREE_Debug`, English reader, one run each,
2026-10-17; seconds from the Zygote line.

| milestone | before | after | moved |
|---|---|---|---|
| `InitializeScriptEngine OK` | 4.21 | 3.46 | -0.75 |
| `PlayerInitEngineGraphics OK` | 5.74 | 4.75 | -0.99 |
| `UnloadTime` (end of `Game.unity`) | 7.62 | 5.54 | -2.08 |
| URP pipeline created (first render) | 10.82 | 8.64 | -2.18 |
| `Show StartMenuView` | 12.9 | 10.66 | -2.24 |
| `CJK fallbacks loaded` | - | 11.27 (458 ms, after the menu) | |

- **What the change bought is the scene load: 1.79-1.88 s down to 0.79 s.** Everything before it
  (process start, IL2CPP, graphics) reads no scene data, so the 0.75 s earlier `InitializeScriptEngine`
  is run-to-run variance (a warm page cache, most likely), not this change; one run each cannot
  separate the two.
- **Unchanged and now the largest stage**: 3.1 s from `UnloadTime` to the first render (5.54 → 8.64,
  of which 1.75 s logs nothing on the main thread), then 1.4 s to `SafeAreaService` /
  `RootEntryPoint` (`RootScope.Build`). Both were 3.2 s and 1.4 s before.

**Repeat launches.** Scope: the same phone and Debug build, three `force-stop` + `am start` runs,
2026-10-17 - the page cache stays warm, so these are faster than the first launch after an install
above. Menu at 7.05 / 7.30 / 7.20 s; the stages hold within 0.2 s: IL2CPP 1.85, graphics 2.57, scene
3.21, first render 5.25, `SafeAreaService` 6.53, menu 7.05 (run 1). `am start -W` `TotalTime`
(0.8-1.0 s) is the activity's first frame, the splash, and says nothing about the menu.

### Inside the first frame (atrace)

**Scope:** one traced repeat launch of the same build, English reader, 2026-10-17; times are traced
(about 1.3x the untraced ones). The first frame is ONE `PlayerLoop` of 4.44 s, and the URP pipeline
is created inside it, so "scene loaded → first render" is the part of that frame before
`FinishFrameRendering`:

| section | traced ms | what it is |
|---|---|---|
| `UIElements.UpdateRuntimeBindings` | 1366 | 361 `LocalizedString` bindings of `Root.uxml` (342 of them `SettingsScreen.uxml`, hidden but still attached in this frame). `Update Binding` 823 ms, but its median call is 0.06 ms: **9 calls of 61-110 ms, each 9-15k allocations, are 800 ms of it** - `Unity.Properties` building a `ReflectedPropertyBag` the first time a binding writes into an element TYPE (10 types under `Root.uxml`; every UI Toolkit element's bag is reflected). `Process Binding Requests` 535 ms: 254 ms two localization bundles loaded synchronously, the rest unmarked |
| `LayoutUpdater.PrepareShaping` | 561 | 230 ms `FontAsset.ReadFontAssetDefinition` ×195 + `LoadFontFace_From_File` ×195: UI Toolkit's OS fallback list, one `FontAsset` per Android system font |
| `UIElements.UpdateStyle` + rest of layout | 115 | |
| `UIElementsRepaintPanels` | 149 | |
| `FinishFrameRendering` | 288 | the first URP frame, pipeline creation included |
| `RootScope.Build` (`UniTaskLoopRunnerLastPostLateUpdate`, after the render) | 1803 | 406 ms the FIRST `AddComponent<UniText>` (`TextCharacterCache`'s pool - UniText's one-time init); 139 ms `SettingsView.Initialize`, 35 ms its `Hide`; 97 ms `Instantiate` ×92; ~0.9 s managed code with no markers (VContainer registration and construction) |

Before the frame: `UnityInitApplication` 2.54 s (`Initiliaze Il2cpp` 1.36 s, 1.13 s of it self;
`Loading Global Managers` 738 ms, of which 477 ms reading `globalgamemanagers` - 3.2 MB plus a
2.9 MB `.resS`); the scene wait 2.72 s, its loading thread in `Application.Preload Assets` 1.6 s.

### The settings screen out of the first frame

**Scope:** the same phone, `ANDROID_FREE_Debug` from one tree, a control build with
`ScreenPanel.DeferredUntilBuilt` empty against the real one, installed A, B, A, B; six launches each,
the first two after an install dropped, so 8 repeat launches per variant; 2026-10-17
(`Docs/Plans/BOOT_SETTINGS_DETACH_PLAN_COMPLETED.md`).

| median of 8, s | control | settings deferred | moved |
|---|---|---|---|
| `Show StartMenuView` | 7.20 | 6.76 | -0.44 |
| first render - scene loaded | 2.11 | 1.69 | -0.42 |
| menu - scene loaded | 3.94 | 3.65 | -0.29 |

Traced, one launch each: the first frame's panel update 1750 → 1129 ms, its `Update Binding` 361 → 19
calls (681 → 171 ms), `Process Binding Requests` without the bundles 248 → 197 ms, `UpdateStyle` 96 →
62 ms. The next frame grows 621 → 811 ms: the menu's own screens now build the bags of `Toggle`,
`DropdownField`, `IntegerField` and `TextField`, which settings used to build first. **The first
Settings open pays for the rest** (`Foldout`, `Slider`, `FloatField`, `Tab`, `HintTooltipButton`):
`--settings` launch, `Show` + that frame's panel update 41 + 161 → 60 + 499 ms traced, once.

### Release

| | `TotalTime` (`am start -W`) | Zygote → `Show StartMenuView` | `data.unity3d` |
|---|---|---|---|
| before, `ANDROID_FREE_Release` | no release baseline | no release baseline | 25.45 MB (gv 1.3.0 TEST APK) |
| after, `ANDROID_FREE_Release` | not measured yet | not measured yet | not measured yet |

Editor, Play mode, Addressables "Use Asset Database", English reader, 2026-10-17:
`CJK fallbacks loaded: 4/4 in 424 ms`, logged after `Show StartMenuView`. Says nothing about a phone.

## Hypotheses ruled out by measurement - do not re-test these

- The screen scopes held in `ScopeManagerSettings` (menu, game, editor, sandbox, avatar hub) as the
  boot's weight. Their dependency closure is ~2 MB of source files for all five, against ~25.8 MB of
  CJK TrueType. Scope: source-file sizes from a GUID walk of the project, 2026-10-17, not bytes
  measured in a build.
- The 195 OS fallback `FontAsset`s as a regression of the CJK change (no fallbacks at boot, so a
  missing glyph falls to the OS). With the four CJK faces put back in the list before Play mode,
  `TextSettings.m_FallbackOSFontAssetsInitialized` still turned true in frame 1. Scope: Editor Play
  mode, Windows (7 OS fonts), English, 2026-10-17 - the flag, not the cost, was measured.
- Building the bound element types' property bags on a worker thread during the scene load
  (`Docs/Plans/BOOT_PROPERTY_BAG_WARMUP_PLAN_FAILED.md`, reverted). It did take them out of the first
  frame - `Update Binding` 763 → 32 ms traced, 11 types in 625-713 ms, the main thread never waited -
  but the scene load grew by the same amount (traced wait 2200 → 2847 ms) and the menu did not move
  (8.48 / 6.70 / 6.49 → 8.61 / 6.50 / 6.84 s). Every app thread runs on CPUs 6 and 7 only, the
  worker inherits that, and it and `Loading.Preload` woke each other ~330 times each: there is no
  idle core and no lock-free window during the load. Scope: Debug, repeat launches, this one phone,
  2026-10-17 - a worker after the menu is up, or on other cores, was not tried.

## Open

- **The reflected property bags** - built once per element type, on the main thread, ~70-90 ms
  each traced. With settings deferred the boot still builds six (two in the first frame, four in the
  menu's), and the first Settings open five. A worker during the scene load buys nothing (ruled out
  above).
- Done: **`SettingsScreen.uxml` out of the first frame** - menu 0.44 s sooner (measured above).
- **The unmarked ~0.9 s of `RootScope.Build`** - needs markers before anything can be said.
- **UniText's one-time init (406 ms traced)** inside `RootScope.Build`, via `TextCharacterCache`.
- **The OS fallback list (195 `FontAsset`s)** - when UI Toolkit builds it is not yet known.
- **Lazy scopes** - loading each screen scope's prefab through Addressables. Not worth it on its own
  by the number above.
- **IL2CPP size** - the 2.55 s with nothing logged before `InitializeScriptEngine OK`. Candidate:
  `il2cppCodeGeneration = OptimizeSize` for Android. The stripping level is not a candidate
  (`Docs/Issues/MODDING_ANALYSIS.md`).
