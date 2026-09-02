# Unity 6.6 upgrade plan

Written 2026-09-02, against the project on **6000.5.3f1**. The author upgrades the Editor to
**6000.6** by hand; everything below is what happens *after* that, in order. Sources: the 6.6
[What's New](https://docs.unity3d.com/6000.6/Documentation/Manual/WhatsNewUnity66.html) and
[Upgrade Guide](https://docs.unity3d.com/6000.6/Documentation/Manual/UpgradeGuideUnity66.html).
6.6 is the current *supported* release (docs.unity3d.com/Manual resolves to 6000.6), so this is an
ordinary minor step inside Unity 6, not a major version jump.

Everything marked **[verified]** was checked against this repository on 6.5 before the upgrade and
needs no re-investigation — only a compile. Everything marked **[to check]** was not.

---

## Step 0 — the UI Toolkit / URP bug comes FIRST, before any feature work

**Assume it is not fixed.** The whole overlay architecture — `OverlayUIPanelService` owning a render
texture, `OverlayUICompositeFeature` + `OverlayUIComposite.shader` compositing it at
`AfterRendering`, the composite pass painting its own letterbox bars — exists because UI Toolkit's
rendering breaks in the presence of URP post-processing (stencil clipping silently fails when drawn
by `DrawScreenSpaceUIPass`; Bloom scales the whole panel into a corner by its `Downscale` factor when
drawn by the engine). Nothing in the 6.6 release notes claims either half was addressed.

So the first task after the upgrade is a REGRESSION check of what already ships, not an experiment
with what is new:

1. Open Game and Editor screens with post-processing on. A `ScrollView` and an open dropdown must
   clip correctly and be visible.
2. Turn Bloom on. The UI must not shrink into a corner and must not shift with `Downscale`.
3. Letterbox the screen (a level with a `ScreenAspect` narrower than the window). The HUD, Settings,
   the loading screen and the error window must span the WHOLE screen; the bars outside the game
   frame must be painted, not flickering with old frames (tile-based mobile GPUs are where that
   shows).
4. Only if all three pass: re-read `OverlayUIPanelService`'s and `OverlayUICompositeFeature`'s
   headers and decide whether 6.6 changed anything worth recording there. Do not simplify the
   architecture on the strength of a release note — that decision needs a measurement on a phone.

**Do not touch `backdrop-filter` (below) until this step passes.** It is the same subsystem.

---

## Step 1 — make it compile

- [verified] Removed UXML Factory/Traits: the project is already on `[UxmlElement]`/`[UxmlAttribute]`
  (`Services/Shared/Elements/HintWindowButton.cs`, `HintTooltipButton.cs`), and
  `Plugins/SimpleUITK/Elements/GridListView.cs` declares no factory. Expect no work.
- [verified] `DefaultEventSystem.LegacyInputProcessor` / `UIToolkitInputConfiguration
  .SetRuntimeInputBackend`: not referenced.
- [verified] Legacy Rendering Debugger (`DebugState`, `DebugState<T>`, `DebugUIDrawer`) is now
  `[Obsolete(..., true)]` — a compile error where used. Not referenced, URPGlitch included.
- [verified] Deprecated managed components in Entities (class-based `IComponentData`, managed
  `ISharedComponentData`, `AddComponentObject`, `SystemAPI.ManagedAPI`): none of it is used.
- **`DEVELOPMENT_BUILD` and `UNITY_64` are deprecated — this is the one real code edit.**
  `Assets/Code/Shared/Utils/DebugUtils.cs:13` branches on `DEVELOPMENT_BUILD`. The replacement is a
  pair of separate meanings: `UNITY_ENABLE_CHECKS` (extra safety checks and assertions) and
  `UNITY_INCLUDE_INSTRUMENTATION` (profiling and diagnostic logging) — the split is the point, since
  profiling without diagnostics is now expressible. Both are always defined in the Editor;
  `UNITY_ASSERTIONS` and `ENABLE_PROFILER` keep working during the transition, so the file's
  `UNITY_ASSERTIONS` branches are safe for now. Then set **Player > Other Settings > Managed Code
  Variant** per platform, and check whether `BuildSpecifications`' `#if` block or any build profile
  wants to say something about it (`PlayerSettings.Get/SetManagedCodeVariant` exists for build
  scripts).
- Burst is a built-in module now — the package leaves `manifest.json` (it was only ever transitive
  through Entities). `BH_USE_BURST` is untouched; it is deliberately absent from Player Settings, so
  the Editor and Play mode stay unburst-compiled, and the `*_Release` Build Profiles are what define
  it — check after the upgrade that the generated profiles still carry it (`Audit` on
  `Assets/Settings/Build/BuildProfileGeneratorScriptable.asset`).
- Run the cheap lane over every assembly, not just the touched ones — this is a compiler change:
  `run_tests(mode: "EditMode", category_names: ["1_very_easy", "2_easy", "3_normal"])` per assembly
  from the list in the root `CLAUDE.md`. Refresh Unity first and wait for the domain reload; a total
  test count that did not move means a stale assembly, not a pass.

## Step 2 — settings and assets that 6.6 changes underneath the project

- [verified] Dynamic batching is removed. `ProjectSettings.asset:550,553` already has
  `m_DynamicBatching: 0` — nothing to do.
- [verified] Android minimum OpenGL ES is now 3.1 and `PlayerSettings.openGLRequireES31` is
  deprecated. The project's Android graphics API list is **Vulkan only**
  (`m_BuildTargetGraphicsAPIs`, `m_APIs: 15000000`, `m_Automatic: 0`), so this cannot bite. Do not
  "fix" `openGLRequireES31: 0` in the YAML — it is a no-op property now.
- [verified] Domain reload on entering Play mode is off by default in 6.6. The project already has
  `m_EnterPlayModeOptionsEnabled: 1` / `m_EnterPlayModeOptions: 1`. Worth running Project Auditor's
  new auto-statics analyzer (`UAL` warnings, Domain Reload issues page) anyway — it is a static-state
  audit the project has never had, and `AutoStaticsCleanup`/`NoAutoStaticsCleanup` are the fix.
- **[to check] Android Legacy and Round icons are removed** — only Adaptive icons survive, and an
  upgraded project shows a warning and drops them from the build. Open **Player > Android > Icon**,
  verify the Adaptive set, delete unused legacy/round assets. `m_BuildTargetIcons` in
  `ProjectSettings.asset` was not read past the Standalone block before the upgrade.
- **YAML word wrapping is now forced off and `Reduce Version Control Noise` is gone**
  (`serializeInlineMappingsOnOneLine` is a no-op setter returning true). Expect diff noise in assets
  that have nothing to do with the change being made. The clean fix is one
  `AssetDatabase.ForceReserializeAssets` pass in its own commit — that is a bulk mutation of every
  serialized asset in the repo, so it needs the author's explicit go-ahead (Rule 1) and must not be
  bundled with anything else.
- `Library/Artifacts` is `Library/DataStore` in new projects. Check `.gitignore` and any tooling that
  names the old path.
- [to check] Meshes are no longer made readable at build time for Particle System Shape modules,
  Terrain detail meshes and Mesh Colliders — a build now FAILS instead. The project bakes shape
  meshes itself and uses its own collision, so this should be nothing, but a first Android build is
  the proof.

## Step 3 — packages, in this order, one at a time

This is where the upgrade can actually be lost. Bump nothing during Steps 0-2.

1. `com.unity.entities` / `com.unity.entities.graphics` 6.5.0 → 6.6, `com.unity.render-pipelines
   .universal` 17.5.0 → 17.6, `com.unity.visualeffectgraph` 17.5.0 → 17.6. Run the cheap lane plus
   `GamePlayer.Tests` after each.
2. `com.unity.inputsystem` 1.19.0 → 1.20. Then re-verify the four control devices by hand on the
   Device Simulator and on a real phone — `ControlDeviceResolver`'s "switch on the first press" is
   not covered by tests.
3. **Addressables and Localization last, together, and treat this as the risk that can sink the
   whole upgrade.** 6.6 ships Addressables **4.0** with the new content directory build system
   (`BuildPipeline.BuildContentDirectory`, a **Content Directory** schema on groups, the Default
   Build Script serving both). The project is on Addressables 2.9.1 and Localization 1.5.12, and
   **the entire localization system rides on Addressables** — the string table is an Addressable
   asset. Localization's compatibility with Addressables 4.0 was NOT verified when this plan was
   written. Before bumping: read `Assets/Addressables/CLAUDE.md`, then bump, then run
   `Services.Shared.Tests` whole (it carries `LocalizationCoverageTests` and `LocalizationTableTests`,
   which open the string table and call `Services.Editor`'s audits). If it breaks, pin the old
   versions and report — do not start converting groups to content directories as part of an Editor
   upgrade.
4. Non-Unity dependencies to smoke-test, since none of them are pinned to a Unity version:
   `media.lightside.unitext` 3.1.0 (text rendering, private registry — has no public docs page),
   `com.coplaydev.unity-mcp` (pinned to the `beta` branch of the vertoker fork on purpose — do not
   move it to upstream main), VContainer, UniTask, UniRx, ParrelSync, NaughtyAttributes,
   StandaloneFileBrowser.
5. NuGet side (`Assets/packages.config`) is untouched by a Unity upgrade, but re-confirm the
   zero-dependency target folders still resolve after a reimport: netstandard2.0 for BouncyCastle,
   **netstandard2.1** for SharpZipLib (its netstandard2.0 group pulls `System.Memory` +
   `System.Threading.Tasks.Extensions`, which redefines `ValueTask` and breaks the build with
   `CS0433`).

## Step 4 — verification before calling the upgrade done

- Full EditMode suite at every difficulty, all project assemblies (not the `vertoker.*` packages).
- The bot corpus (`Services.Game.Tests`, PlayMode, all `5_extreme`) in a **ParrelSync clone** with
  the TestLevels junction in place — a corpus run cannot be aborted, and a missing junction passes
  silently with `total: 0`. Its noise floor at three seeds is 1-3 hits: a count that moved is not a
  defect that was seen.
- One Android build, on device: menu (the Bot arena background), a level with post-processing, the
  editor, Settings on a notched screen (safe area), letterbox bars, gamepad and touch input.
- One Windows build, since Windows is the only target with three graphics APIs listed
  (Vulkan / D3D12 / D3D11).

---

## Step 5 — what 6.6 actually offers, once the above is green

Ordered by value to this project. Each is a separate task; none of it is part of the upgrade.

### UI Toolkit — the real reason to be on 6.6

- **`backdrop-filter` in USS** (`blur`, `tint`, `grayscale`, `sepia`, `brightness`, `contrast`,
  `saturate`, `hue-rotate`, `invert`, `opacity`; `tint` is UI Toolkit's own addition, the rest match
  CSS). Frosted panels and dimmed overlays with no render texture and no custom shader.
  **Gated on Step 0, and on one experiment beyond it:** the UI draws into its OWN render texture and
  is composited over the finished frame, so a backdrop filter most likely sees only what is behind
  the element *inside the UI panel* — i.e. transparency — and NOT the game. "Frosted glass over live
  gameplay" is a hypothesis to test, not a feature to design around. If it does only see UI, it is
  still worth having for modals over `bg1` plates.
- **`drop-shadow` on the `filter` property.** Follows the element hierarchy's rendered content
  including transparent regions and custom `border-radius`, so it composes with the corner radius
  scale (`--radius-window`/`--radius-panel`/…) already in `Style.uss`. Cheapest visible win in the
  whole release.
- **Two new Profiler modules — `UI Toolkit` and `UI Toolkit Details`** — plus UI Toolkit data in the
  CPU Usage module's UI chart: layout and binding update time, events dispatched per panel, and
  **the reason for each rendering batch break**. This is the first direct instrument the editor
  screens have ever had; measure the Editor screen and the level browser with it before optimizing
  anything by feel.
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
- **Profileable Shell** (Android build setting): Android system services and shell tools can profile
  a RELEASE build. Every performance number this project has (the 1000-shape stress scene on an
  Adreno 618, the 22 ms vs 0.6 ms rasterizer figure) was taken under a development configuration;
  this is how they get retaken honestly.
- **Set shader constant values per build profile** — a different constant per platform with no extra
  shader variant. Fits `BuildSpec` and the `BH_BUILD_*` symbol scheme; see
  `Assets/Plugins/BulletHeroSDK/Docs/BUILD_CLIENT.md`.
- **Project Auditor URP Settings Analyzer** — a new module, and both auditor packages are already
  installed.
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

### One deprecation to keep on the radar

**Intel (x86_64) macOS support is deprecated** — Editor and standalone Players, plus the x86_64 and
Universal iOS/tvOS Simulator architectures. Apple silicon is unaffected. Mac is a shipping target
here, so the Mac build becomes Apple-silicon-only at some future release.
