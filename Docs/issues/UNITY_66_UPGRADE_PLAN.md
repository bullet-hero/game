# Unity 6.6 upgrade

The project is on **6000.6.0f1**. This file is the record of that move: what it cost, what turned
out to be nothing, and what 6.6 offers that has not been taken yet. Sources: the 6.6
[What's New](https://docs.unity3d.com/6000.6/Documentation/Manual/WhatsNewUnity66.html) and
[Upgrade Guide](https://docs.unity3d.com/6000.6/Documentation/Manual/UpgradeGuideUnity66.html). 6.6
is the current *supported* release (docs.unity3d.com/Manual resolves to 6000.6), so this was an
ordinary minor step inside Unity 6, not a major version jump.

**THE UPGRADE IS CLOSED**, on an Android build running on device: it loads fast, holds its target
framerate, and the two defects the first build surfaced are both fixed (below). What was never run
is listed at the end - the close is a decision that the remaining checks are not worth blocking on,
not a claim that they passed.

**The UI Toolkit / URP regression check passed**: with post-processing and Bloom on, clipping,
placement and the letterbox bars all behave exactly as they did on 6.5. The overlay architecture
needed no change, and none of the five rejected alternatives in `OverlayUICompositeFeature`'s header
became viable.

## What the first device build found

Two defects, neither of them a 6.6 regression - both were latent and this was simply the first build
ever to ship with `BH_USE_BURST` actually defined (it used to be a hand-flipped rename in
`ProjectSettings` that was always forgotten, so every previous release went out Burst-off).

1. **A crash loading a level while another was playing.** `PlayerService.DisposeLevel` calls
   `LevelPlayer.ResetCapacity`, whose first line frees the frame-state buffers - while
   `RenderShapeInstancesChunkJob`, the one job in the project that is scheduled and never
   `.Complete()`d, may still be reading them by value. Nothing anywhere called
   `CompleteAllTrackedJobs`. In the Editor `ENABLE_UNITY_COLLECTIONS_CHECKS` either threw or forced
   the sync; a player has neither. Fixed by `ShapesProvider.CompleteRenderJobs` (this system's
   `Dependency` only), called first in both of `LevelPlayer`'s capacity paths. See `GamePlayer`'s
   CLAUDE.md - the by-value cache now has four ends, not three.
2. **Effects saturating the GPU.** Fixed by lowering the two VFX graphs' `capacity` from 32 768 to
   1024, with `EffectRules.Core.ParticleCount_Max` moved to match. The whole diagnosis, the counter
   capture behind it, and the reason a line in `EFFECTS_HISTORY.md` §5 nearly vetoed the fix are in
   that file's §5a.

## Packages

Bumped with the Editor: `com.unity.entities`/`.graphics` 6.5.0 → **6.6.0**, `com.unity
.render-pipelines.universal` 17.5.0 → **17.6.0**, `com.unity.visualeffectgraph` 17.5.0 → **17.6.0**,
`com.unity.inputsystem` 1.19.0 → **1.20.0**, `com.unity.test-framework` 1.7.0 → **1.8.0**,
`com.unity.project-auditor` 1.0.2 → **2.0.0**, `com.unity.2d.psdimporter` 14.0.3 → **15.0.0**,
`com.unity.recorder` 5.1.6 → **5.1.7**, `com.unity.addressables` 2.9.1 → 2.11.2 → **4.0.1**.

Burst and Collections are **built-in modules** now and left `manifest.json` (Burst was only ever
transitive through Entities); `com.unity.serialization` dropped out with them and
`com.unity.modules.tetgen` appeared. `BH_USE_BURST` is untouched — it is deliberately absent from
Player Settings so the Editor and Play mode stay unburst-compiled, and the `*_Release` Build
Profiles are what define it. Verified after the upgrade: all twelve Release profiles still carry it.

`com.unity.localization` stayed at **1.5.12** because there is nothing else to move to — under 6.6
its `latestCompatible` and `recommended` are both 1.5.12.

`UniversalRenderPipelineGlobalSettings.asset` was rewritten by 6.6 on first open (`m_AssetVersion`
10 → 11): new resource entries, `m_StripUnusedPostProcessingVariants` renamed to
`…VariantsAndResources`, `ScreenSpaceAmbientOcclusion*Resources` renamed, and — the one worth
knowing about — `m_UIBackdropFilterCompositePS`, the engine half of `backdrop-filter`.

## Addressables 4.0, and why content directories were declined

4.0 ships the [content directory](https://docs.unity3d.com/6000.6/Documentation/Manual/content-directories.html)
build system, and on paper this project is its ideal case: every group is local, there is no remote
content (`m_BuildRemoteCatalog: 0`, both remote catalog paths empty), no content updates, and Unity's
own guidance is "for new projects that don't need to serve content remotely, use the content
directory system".

**It was declined anyway, and the reason is the level format rather than the package.** A level is a
folder of files a player can zip, send, unzip and play — that portability is the whole point of the
open format, and a build system whose output is a hashed content directory is the opposite of it.
The question only ever mattered for levels; for everything else there is nothing to migrate.

The measurement that says so: `Default Local Group` holds **0 entries**. The only Addressable assets
in the project are 5 entries across four **read-only** Localization groups. `ResourceUriType
.Addressable` exists in the SDK, but no game asset uses it — every level resource goes through
`FileLoaderService`/`ResourceManager` and always did.

So: bumped to 4.0.1, all five groups kept on `BundledAssetGroupSchema`, `Convert schema(s) to
Content Directory` never run. Localization declares `com.unity.addressables >= 1.25.0` and 4.0.1
satisfies it; `Services.Shared.Tests` passes whole (261/261), including `LocalizationCoverageTests`
and `LocalizationTableTests`, which open the string table and call `Services.Editor`'s own audits.
The rollback point, if this ever bites, is 2.11.2 in `manifest.json` + `packages-lock.json`.

## What the upgrade actually cost in code

**One `#if` branch.** `DEVELOPMENT_BUILD` and `UNITY_64` are deprecated. `UNITY_64` was used
nowhere; `DEVELOPMENT_BUILD` had exactly one use, `Shared/Utils/DebugUtils.cs`, now
`UNITY_INCLUDE_INSTRUMENTATION`. The replacement is a pair of separate meanings —
`UNITY_ENABLE_CHECKS` (safety checks and assertions) and `UNITY_INCLUDE_INSTRUMENTATION` (profiling
and diagnostic logging) — and the split is the point: profiling without diagnostics is now
expressible. The file's `UNITY_ASSERTIONS` branch above already covers the first half, so only the
second needed a name. Both are always defined in the Editor.

**Managed Code Variant** (Player > Other Settings) is `Release` on Standalone, Android and iOS, and
stays there. It is deliberately NOT a third axis on `BuildProfileVariant`: that type moves exactly
two things, `BH_USE_BURST` and the Development Build flag, and `Debug.isDebugBuild` answers
everything else.

Nothing else compiled differently. Verified against this repository before the upgrade and confirmed
by the build after it: the project was already on `[UxmlElement]`/`[UxmlAttribute]` with no UXML
factories or traits anywhere (`Plugins/SimpleUITK/Elements/GridListView.cs` included);
`DefaultEventSystem.LegacyInputProcessor` and `UIToolkitInputConfiguration.SetRuntimeInputBackend`
are not referenced; the legacy Rendering Debugger types (`DebugState`, `DebugState<T>`,
`DebugUIDrawer`), now `[Obsolete(…, true)]`, are not referenced, URPGlitch included; and none of the
deprecated managed Entities components (class-based `IComponentData`, managed `ISharedComponentData`,
`AddComponentObject`, `SystemAPI.ManagedAPI`) are used.

## Settings 6.6 changed underneath the project

- **Dynamic batching removed** — `ProjectSettings.asset` already had `m_DynamicBatching: 0`.
- **Android minimum OpenGL ES is 3.1** and `PlayerSettings.openGLRequireES31` is deprecated. The
  Android graphics API list is **Vulkan only** (`m_APIs: 15000000`, `m_Automatic: 0`), so this cannot
  bite. `openGLRequireES31: 0` in the YAML is a no-op property now — do not "fix" it.
- **Android Legacy and Round icons are removed**, only Adaptive survives. **Nothing to do here, and
  the reason is measured**: in `m_BuildTargetPlatformIcons`, every Android Legacy (`m_Kind: 0`) and
  Round (`m_Kind: 1`) slot is `m_Textures: []`. The only Android icon that exists is Adaptive
  (`m_Kind: 2`, 432×432, two layers). There are no assets to delete.
- **`Library/Artifacts` is `Library/DataStore` in new projects.** Nothing to do either: `.gitignore`
  ignores `/[Ll]ibrary/` whole, and no `.cs` names the old path.
- **Domain reload on entering Play mode is off by default.** The project already had
  `m_EnterPlayModeOptionsEnabled: 1` / `m_EnterPlayModeOptions: 1`. Project Auditor 2.0's new
  auto-statics analyzer (`UAL` warnings, Domain Reload issues page) is a static-state audit the
  project has never had and is still worth a pass; `AutoStaticsCleanup`/`NoAutoStaticsCleanup` are
  the fix.
- **YAML word wrapping is forced off and `Reduce Version Control Noise` is gone**
  (`serializeInlineMappingsOnOneLine` is a no-op setter returning true;
  `m_SerializeInlineMappingsOnOneLine: 1` is still sitting in `EditorSettings.asset` and means
  nothing). Every asset Unity touches from now on gets a noisy diff, and the obvious fix — one
  `AssetDatabase.ForceReserializeAssets` pass to absorb the churn at once — **must not be run on
  6000.6.0f1. It corrupts data.** See below.
- **Meshes are no longer made readable at build time** for Particle System Shape modules, Terrain
  detail meshes and Mesh Colliders — a build now FAILS instead. The project bakes its own shape
  meshes and uses its own collision, so this should be nothing; a first Android build is the proof.

## `ForceReserializeAssets` corrupts embedded binary blobs on 6000.6.0f1

It was run once, deliberately, on a clean tree, and it **damaged the project**. Reverted whole; do
not repeat it on this Editor version.

`AssetDatabase.ForceReserializeAssets()` finished in 25.5 s and rewrote 2127 files. Two tests caught
it — `ShapePresetLibraryAssetTests.EveryEntry_HasGeometry` ("Square: no triangles") and
`AnchoredColliderChildTests.AnchoredChild_RingCollider_HitsAPlayerStandingOnTheBand`, the second
being downstream of the first. The cause is in the YAML writer, and it is visible in the diff:

```
-  m_IndexBuffer: ...0018001f002000
+  m_IndexBuffer: ...0018001f002000y     <- a stray character appended to the hex blob
-  m_KeepVertices: 1        -  m_KeepIndices: 1
+  m_KeepVertices: 0        +  m_KeepIndices: 0
```

**1018 corrupted blob lines**, across the baked shape library
(`Settings/Root/ShapePresetLibraryScriptable.asset`), every font preset under
`Art/Fonts/Presets/`, the UniText dictionaries and font assets, `Settings/Graphics/Renderer.asset`
and `Renderer2D.asset`, and the test scenes. The mesh flags flipping to 0 is the half that makes
`mesh.triangles` read empty, which is why the shape catalog lost its collision geometry.

**What was NOT damaged, checked explicitly**, because a bulk rewrite of localization data is the
failure this project has been bitten by before: `Strings_en.asset` and `Strings_ru.asset` held
**2170 entries each before and after**, and the shape library kept all 17138 list items. The huge
line-count deletions in those files are the word-unwrapping and nothing else. The three submodules
(`BulletHeroSDK`, `UnityIntervalTree`, `UnityCollisionDetection2D`) contain **no** serialized assets
at all, so only their `.meta` files were touched and the blast radius stayed in this repo.

**REVERTING THE FILES IS NOT ENOUGH, and this is the half that actually cost something.** After the
`git checkout` the working tree was clean and the whole suite passed — but Unity still held the
CORRUPTED objects in memory, and the next `AssetDatabase.SaveAssets()` (`BuildProfileGenerator
.Generate` calls one) wrote them back over the restored files, from where the shape library was
committed. Recovering it a second time took restoring the asset from the last good commit **and**
`AssetDatabase.ImportAsset(..., ForceUpdate | ForceSynchronousImport)` to make the Editor drop its
copy. Anything that reverts a serialized asset behind Unity's back has to reimport it in the same
breath, or the next save undoes the revert silently.

`ShapePresetLibraryScriptable` has a second reason to be reimported rather than merely restored:
`ShapePresetEntry.Triangles` is a LAZY CACHE materialized from `_vertices`/`_indices` and guarded by
`if (_trianglesCache != null) return _trianglesCache;`. Built once while the data was broken, it
stays empty for the lifetime of the loaded object, so the asset reads correct on disk and empty in
the Editor — which is exactly what `EveryEntry_HasGeometry` reported while the file was already
fixed.

So the diff noise from the wrapping change is simply lived with, per-asset, as Unity touches things.
Revisit only on a later 6.6 patch, and only by running the pass and then grepping the diff for
`[0-9a-f]{32,}[g-z]` before believing it.

## Build profiles: macOS exists now, and it is Apple silicon only

The macOS Editor module is installed on the author's machine, which it was not when
`BuildProfileGenerator`'s platform table was first written — so three specs (`Spec_MACOS_APPSTORE`,
`Spec_MACOS_FREE`, `Spec_MACOS_STEAM`) were being skipped and six profiles did not exist. The
platform id is `0d2129357eac403d8b359c2dcbf82502`, taken from `Audit`'s own module list, and the
generator now writes all 24 profiles: **6 created, 18 updated, 0 skipped**, every one reporting `ok`
with no strays.

**The macOS profiles are written `ARM64`, and that is a decision rather than a default.** Unity
creates a macOS profile as a Universal build; 6.6 deprecates Intel (x86_64) macOS for the Editor and
standalone Players alike, plus the x86_64 and Universal iOS/tvOS Simulator architectures. Apple
silicon is unaffected. A Universal profile therefore ships a doubled binary whose second half is
already scheduled for removal, so `BuildProfileGenerator.WriteMacArchitecture` pins it — for macOS
alone, since which architecture a Windows build targets is the author's call exactly like
compression and the Android keystore. `Audit` reports architecture drift, and
`BuildProfileAuditTests.MacProfiles_AreAppleSiliconOnly` fails on it, because the failure is
otherwise invisible: the profile builds, runs, and reports nothing but a doubled download.

## Every profile says how it is measured

Both variants now carry a profiling setting, written by the generator and asserted by
`BuildProfileAuditTests`, because a build that cannot be measured fails silently — it builds, runs,
and is only noticed on the day somebody needs a number.

- **Debug → Autoconnect Profiler** (`m_ConnectProfiler`, on the shared platform-settings base, so
  every platform has it). A Debug profile is already a development build; connecting on launch is
  the difference between catching a startup or first-level frame and missing it while reaching for
  the Profiler window.
- **Release → Profileable Shell** (`m_ProfileableShell`, **Android only** — no other platform's
  settings object carries the field). New in 6.6, and the only way a NON-development build is
  profilable by Android's own system tools. It matters more here than in most projects: every
  performance figure this project has — the 1000-shape stress scene on an Adreno 618, the 22 ms vs
  0.6 ms rasterizer number — was taken in a development configuration with Burst OFF, which is not
  the game. Burst is on in Release and nowhere else, so a Release build is the only place an honest
  number exists, and this is what lets one be taken.

**It could not be a global setting**, and not for want of an API: `EditorUserBuildSettings
.connectProfiler` and `UnityEditor.Android.UserBuildSettings.profileableShell` both exist, but each
is one value for the project while the rule is per-variant — one flag cannot mean "on for the Debug
profiles and off for the Release ones". The value that builds is the one serialized in the profile,
so the generator is the only place that can express it. `BuildProfileVariant` now moves four things
rather than two, and its header carries the closed list.

## `backdrop-filter` does not work here, and the reason is the overlay architecture

Tried on the only two surfaces in the project a player looks THROUGH — the pause window
(`.pause-window`) over a level still on screen, and the level screen's hero panel (`.level-hero`)
over the menu arena. **Neither produced anything usable, so both were reverted.** Nothing in the UI
carries a backdrop filter and nothing should; treat this as settled rather than as something to
retry with different numbers.

**The cause is structural, not a tuning mistake.**
`UIR.BackdropFilterHelper.CaptureBackdrop(Texture source, …)` captures the **panel's own render
target**, and this project owns that target: `OverlayUIPanelService` holds the texture and
`OverlayUICompositeFeature` composites it over the finished frame at `AfterRendering`. The game is
therefore never in the texture the filter samples, and what is left in it — the dim overlay, the
plates — does not survive being blurred into anything worth a capture and a blur pass per frame.
This is a real cost of owning the render target, and it is the first one that has actually been
charged; the architecture is still correct, because the alternative it replaced was a UI that
Bloom scaled into a corner.

It was reached honestly: the styling was applied in full first, including the translucent ground a
backdrop filter needs (a filter under an opaque background shows nothing at all, and `.bg1` is
`rgb(26, 26, 26)` with no alpha). It still did not work.

**What survives from the attempt, and is worth keeping:** `FilterFunctionType` in this build offers
`tint`, `opacity`, `invert`, `grayscale`, `sepia`, `blur`, `contrast`, `hue-rotate` and
`drop-shadow` — **there is no `brightness` and no `saturate`**, whatever the CSS properties of those
names accept. And `filter` is a different property from `backdrop-filter`: it operates on the
element's OWN rendered content rather than on what is behind it, so none of the above applies to it
and `filter: drop-shadow(…)` is still on the list below.

## What 6.6 offers that has not been taken

Ordered by value to this project. Each is a separate task.

### UI Toolkit

- **`drop-shadow` on the `filter` property.** Follows the element hierarchy's rendered content
  including transparent regions and custom `border-radius`, so it composes with the corner radius
  scale already in `Style.uss`. Cheapest visible win left in the release.
- **Two new Profiler modules — `UI Toolkit` and `UI Toolkit Details`** — plus UI Toolkit data in the
  CPU Usage module's UI chart: layout and binding update time, events dispatched per panel, and
  **the reason for each rendering batch break**. This is the first direct instrument the editor
  screens have ever had; measure the Editor screen and the level browser with it before optimizing
  anything by feel. It is also how the two `backdrop-filter` surfaces above get costed on a phone.
- **Programmable vertices in UI Shader Graph** + `VisualElement.AddMeshModifier` and custom vertex
  data on `MeshGenerationContext.DrawMesh`. The editor's Painter2D content (audio waveform, timeline
  clips, curve/gradient canvases, shape and theme previews) can move per-frame work to the GPU and
  vary per element while sharing one material — which preserves batching. Note the standing
  constraint from `SearchStyle.uss`' `.search-cell--grid`: the element directly wrapping
  Painter2D-drawn content must not open a clipping context.

### Mobile and build

- **Code build size optimization**: smaller Android and iOS Players, plus two new **Code
  Optimization** options in Build Settings — **Maximum Size Reduction** and **Maximum Size Reduction
  with LTO**. Measure both against the current build for each of the six distribution channels.
- **Set shader constant values per build profile** — a different constant per platform with no extra
  shader variant. Fits `BuildSpec` and the `BH_BUILD_*` symbol scheme; see
  `Assets/Plugins/BulletHeroSDK/Docs/BUILD_CLIENT.md`.
- **Project Auditor URP Settings Analyzer** — a new module, and both auditor packages are installed.
- **Build Analysis window** + `Build.BuildHistory` API, with reports under `Library/BuildHistory`.
  Useful with twelve platform-channel pairs.

### ECS

- **Memory labels on Entities and Entities Graphics native allocations** (`World.EntityManager`,
  `Chunks.Metadata`, `Query.EntityQuery`, `Jobs.Dependencies`, `Safety.*`, `Allocator.Scratchpad`,
  `Rendering.System`, `Rendering.SparseUploader`), readable in the Memory Profiler. This is the first
  time the ECS share of a mobile memory budget is separable — worth a pass on the 5k-object mobile
  target.
- `IDebugOnAdded` / `IDebugOnRemoved` on an `IComponentData` struct (Editor and development builds
  only, excluded from release Players).
- Entities are in the ordinary **Hierarchy** window now (`t:` component filter, subscene open/close);
  the separate Entities Hierarchy window is deprecated.

### Smaller, take or leave

- `Dictionary<K,V>` under `[SerializeField]` is serialized directly, with a two-column Inspector and
  per-entry prefab overrides. Candidates: `ScopeManagerSettings`' key→prefab map, `BuildSpec`'s three
  collections. **Not** the SDK — level data is Newtonsoft, and its dictionaries are wire format.
  Migration is manual: add the new field beside the old one, copy in an editor script, delete the old
  one only after checking, or the data is lost.
- Input System 1.20 brings **gamepad rumble on Android** (`Gamepad.SetMotorSpeeds`). The controls
  matrix already has `ControlDevice.Gamepad`; haptics would be a new, separate setting — and support
  varies by Android OS version.
- URP can read the current pixel's depth from GPU memory through an input attachment instead of
  sampling the depth texture — less bandwidth on tile-based mobile GPUs, Vulkan and DX12 only, which
  is exactly what this project ships. Nothing here reads depth today, so this only matters if a
  depth-based effect is ever authored.
- Frame Debugger now shows constant buffer field names and values; shaders can be compiled with the
  DirectX 12 compiler; the GPU Resident Drawer reports into the Profiler.
- `Unity.PerformanceTesting` is a core package now — no install needed to write performance tests.
- New C++ logging framework (multithreaded, async, optional JSON Lines export) — check whether it
  changes anything `BHLogger` assumes about log file layout.
- New Unity API Compatibility (UAC) analyzer warns on .NET reflection APIs incompatible with Unity's
  assembly lifecycle. `Shared/Utils`' reflection helpers are the place to look.
- Cinemachine, Timeline and Animation Rigging are core packages now. Unused here; they only cost
  Editor weight.
- uGUI gained a Safe Area component — irrelevant, the project's `SafeAreaService` drives UI Toolkit.

### Not applicable

Web/WebGPU (WebAssembly64, progressive asset loading, compatibility mode), QNX, XR/OpenXR, 2D
(Sprite Editor, Tilemap, 2D lights, GPU skinning shadows), Graph Toolkit, ambisonic audio, Shader
Graph particle nodes for the Built-in Particle System.

## Never run, and knowingly so

The upgrade was closed without these. They are not known-good; they are unmeasured, and each one
says what it would have covered.

1. **The bot corpus** (`Services.Game.Tests`, PlayMode, all `5_extreme`) in a ParrelSync clone with
   the TestLevels junction in place; a corpus run cannot be aborted, and a missing junction passes
   silently with `total: 0`. Its noise floor at three seeds is 1-3 hits: a count that moved is not a
   defect that was seen.
2. **One Windows build**, since Windows is the only target with three graphics APIs listed
   (Vulkan / D3D12 / D3D11).
3. **One macOS build**, build-only — the six macOS profiles are new and have never produced a
   binary, so nothing has yet proved the platform id and the ARM64 setting survive an actual build.
