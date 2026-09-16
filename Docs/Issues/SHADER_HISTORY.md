# Rendering optimisation: what was done, what it cost, what is left

> **Status:** built and shipped; recorded 2026-09-08. Replaces `SHADER_FIX.md`, the lab notebook,
> which is deleted. Every number is scoped to one Adreno 618 phone at render scale 1.
> **It also carries live work:** "The plan for the next session" is a ranked list of optimisations
> nobody has started, and "Still open" holds one unanswered question. Neither has been split into
> `Docs/Plans/` - the list only means anything beside the measurements above it.
This replaces `SHADER_FIX.md`, which was the running lab notebook of the optimisation pass - every
capture, every hypothesis, including the ones that turned out wrong. That file has served its
purpose; what survives it is below. Written as the starting point for the next session.

**Result: 52.19 ms -> 12.94 ms (77 fps) on the standing stress scene.** Same device, same content
class, render scale 1. Against the like-for-like configuration (blended shader at scale 1, 77.12 ms)
it is 5.96x; against the very first device capture, 4.03x.

## The device and the scene

- Xiaomi `sweet` / 2209116AG, SM6150 (Snapdragon 732G, **Adreno 618**), Android 13, MIUI, no root.
  Graphics API is Vulkan, and Vulkan only.
- Main menu with 1000 background shapes (`MenuScope.prefab`, `_backgroundSettings`), 700 opaque /
  300 transparent. This is the project's standing overdraw stress case, not a synthetic one.
- Everything below is measured, not reasoned. Where a number is an estimate it says so.

## Chronology

| # | Change | Frame | What the counters said |
|---|---|---:|---|
| 0 | First device capture | 52.19 ms | 97.3% of GPU time shading fragments, ALU 69.6%, texture stall 30.5%, ~70x overdraw |
| 1 | Gradient moved from fragment to vertex stage | - | **texture stall 30.5% -> 2.0%** |
| 2 | Render-scale A/B | 77.12 ms @ scale 1 | `P·pixels + C` solved: **82% of GPU time scales with pixels** |
| 3 | **Per-shape geometry** replacing textured quads | **33.01 ms** | overdraw 70x -> 21x, ALU/fragment 27.4 -> 16.5 |
| 4 | Opaque/transparent split, A/B 700/300 vs 0/1000 | - | **1.89x of GPU time**; opaque fragment ~11.8 ALU vs 27.45 transparent |
| 5 | Renderer2D -> UniversalRenderer (Forward) | 25.12 ms | Split queues; made a prepass possible at all |
| 6 | Glitch passes stopped running when disabled | - | Four full-screen passes per frame removed |
| 7 | **`_Surface: 1` -> `0`** in `ReleaseOpaque.mat` | - | `DepthSorted_Tag` off the opaque prototype - instancing became possible |
| 8 | Dense indices sorted by (material, mesh) | **17.71 ms** | **968 -> ~380 draw calls**; opaque 700 -> 80 |
| 9 | Depth Priming Forced | 19.60 ms | Fragments halved, frame 34% worse - closed, negative |
| 10 | Priming off - final | **12.94 ms** | 77 fps |

Early rows are single sampled frames, later ones are medians of the `.highlights` sidecar. Where the
two are mixed the text says so; the honest headline multipliers are the two given above.

## How the profile changed

| Counter (median) | before | after |
|---|---:|---:|
| % Time Shading Fragments | 97.31 | **56.88** |
| % Time Shading Vertices | 1.98 | 35.52 |
| % Shader ALU Capacity Utilized | 69.61 | **15.01** |
| ALU / Fragment | 27.4 | **12.12** |
| % Texture Fetch Stall | 31.32 | **0.57** |
| overdraw | ~70x | ~2-4x |
| Draw Calls | 968 | ~380 |
| render sync, share of frame | 64-72% | **19%** |
| GPU Temperature | 63.4 C | 48.2 C |

Frame breakdown at 12.94 ms - no longer the profile of a GPU-bound frame:

| Marker | ms |
|---|---:|
| `PostLateUpdate.FinishFrameRendering` | 5.70 |
| `PreLateUpdate.EndGraphicsJobsAfterScriptUpdate` | 4.33 |
| `VContainerUpdate` | 4.32 |
| `PresentationSystemGroup` | 3.67 |
| `PreLateUpdate.UIElementsUpdatePanels` | 1.01 |

## Against Geometry Dash on the same phone

Profiled playing Blackfire, in its own worst section, at roughly 5 fps. A shipped commercial title of
the same genre on the same hardware is the only external yardstick available.

| Counter (median) | Geometry Dash | us, before | **us, after** |
|---|---:|---:|---:|
| % Time Shading Fragments | 99.77 | 97.25 | **56.88** |
| % Time Shading Vertices | 0.22 | 1.96 | 35.52 |
| % Shaders Busy | 92.95 | 89.72 | 85.89 |
| % Shader ALU Capacity | 46.86 | 69.36 | **15.01** |
| % Texture Fetch Stall | 1.23 | 30.52 | 0.57 |
| Read / Write Total | 962 / 392 MB/s | 733 / 524 MB/s | 736 / 1000 MB/s |
| Clocks | 565.1 MHz | 650.0 MHz | 636.8 MHz |

**We left the category Geometry Dash is in.** It shades fragments 99.8% of the time - a title
completely buried in fillrate, which no CPU-side work can rescue. We are at 57%, with a third of its
ALU occupancy. The goal recorded early in the old file - "land strictly below their per-fragment cost
rather than merely near it" - is met with margin.

The price is vertices: 35.5% against their 0.22%, the direct consequence of real geometry instead of
quads. GD demonstrates the same trade from the other side - 26.2 bytes per vertex costs them nothing
because they submit almost none. Ours is billed once per tile a triangle touches (measured multiplier
2.4-3.0x against Unity's own triangle count), so it is now the largest remaining GPU item.

The one place we are worse: **write bandwidth, 1.0 GB/s against their 392 MB/s.** That is 300
transparent shapes, each reading the framebuffer back to blend into it.

Absolute fps is not comparable - different scenes, theirs 3D. Only the shape of the profile is.

## What was learned the hard way

- **A material asset silently overrode the shader's intent.** `ReleaseOpaque.mat` carried
  `_Surface: 1`, which `RenderMeshUtility.AddComponents` reads to attach `DepthSorted_Tag`. That one
  field forbade all instancing (a per-instance sorting position cannot merge) *and* sorted opaque
  objects back to front - the worst possible order for early-Z, i.e. the exact thing the renderer swap
  was meant to fix. It also carried `disabledShaderPasses: DepthOnly`, which is why Depth Priming
  painted the screen black no matter what the shader declared. **Check the material, not just the
  shader.**
- **Two mid-way conclusions were wrong and had to be retracted.** The "early-Z rejects nothing"
  finding rested on `shaded / rasterised coverage`, a ratio that sits at 93-97% in every capture
  because `Average Polygon Area` already counts post-rejection work. And the 21x -> 8x drop credited
  to the Forward renderer's draw order was mostly authored shape sizes shrinking, because the sort
  order was still back-to-front at the time.
- **Content moved between captures.** `Average Polygon Area` ranged 2.1k -> 123 px across the
  sessions as shape sizes were tuned in parallel with engine work, which makes cross-session overdraw
  comparisons unsound. Ratios independent of shape size - ALU per fragment, bytes written, the
  fragment/vertex time split - are the ones to trust. **Freeze the content before the next measuring
  run.**
- **The right experiment is one field.** Every conclusion that held up came from changing exactly one
  thing: `lengthOpaque` 700/300 vs 0/1000, render scale 0.5 vs 1, priming Forced vs Disabled. Every
  confounded comparison had to be walked back.

## Closed - do not revisit without a new reason

**Scope:** every number here comes from the device and the scene named at the top of this file -
Adreno 618, Vulkan only, the 1000-shape menu at render scale 1 - and each closure is scoped to that
configuration. A different GPU architecture, a different render scale or a content class that is not
overdraw-bound reopens any of them; say which part of the scope moved when you re-test.

- **Depth Priming.** Clean A/B: rejects 2.4x of fragments and costs **34% of frame time**
  (12.94 -> 19.60 ms). On a tile-based GPU the depth resolve out of tile memory costs more bandwidth
  than the fragments were worth. The `DepthOnly` pass stays in `Unlit2D_Opaque.shader` - free when no
  prepass runs, and it keeps re-testing this a one-field flip.
- **Atlas compression.** `GPU % Bus Busy` was 2.76% when this started; bandwidth was never the
  ceiling. Memory-footprint item only.
- **Point vs Bilinear filtering, and single-channel textures.** Texture stall is 0.57%. Nothing left.
- **Further fragment-shader work.** ALU/fragment 12.12 and ALU capacity 15% are both below Geometry
  Dash's. The next factor is not in the shader.
- **Alpha-to-coverage with MSAA.** MSAA 4x cost 79.66 ms/frame at render scale 0.5 against 52.19 ms at
  scale 1 with none, and it gives up early-Z on top.
- **Collapsing the 80 cloned materials as a draw-call fix.** `SetPass Calls` was 9 while draws were
  968 - materials were never the lever. Still fine to do for tidiness.

## The plan for the next session

**Burst is deliberately off in the Editor and is not on this list.** `BH_USE_BURST` is not defined
in Player Settings, so 25 files - the whole build chain plus `RenderShapeInstancesChunkJob` - run
unburst-compiled in the Editor and in Play mode. That is a known, chosen state, and it is worth
remembering that `VContainerUpdate` 4.32 ms and `PresentationSystemGroup` 3.67 ms are what it
currently costs. (Two corrections since this was written: the VFX bug in `EffectMath.SetEffect` that
was once given as the reason is fixed, and the reason is debugging; and the symbol used to be a
`BH_USE_BURST_` rename in `ProjectSettings.asset` that also left it off in SHIPPED builds - the
`*_Release` Build Profiles define it now, so a shipped build really is Bursted.)

In descending order of payoff per unit of work:

1. **`PresentationSystemGroup`, 3.67 ms of pure CPU.** `RenderShapeInstancesChunkJob` rewrites
   `MaterialMeshInfo`, the matrix, UV and four colours for **every** entity in the pool each frame.
   Two cheap moves: skip the `MaterialMeshInfo` write when mesh and material are unchanged (for the
   menu background they never change), and disable spare entities via enableable components instead
   of parking them at `z = 1e6`, where they still cost job time and culling.
2. **Shrink per-instance data - pays twice.** Four `float4` colours are 64 bytes of ~176 per instance.
   `half4` (32 bytes) fits ~500-700 instances per constant-buffer window instead of ~350, which turns
   **80 opaque draw calls into ~40-45** and cuts GPU buffer traffic. The batch split is arithmetic:
   `EntitiesGraphicsSystem.MaxBytesPerBatch` = `MaxBytesPerCBuffer`.
3. **300 transparent draw calls, the largest remaining draw-call item.** Not reducible in the engine:
   `DepthSorted_Tag` gives each instance its own sorting position, which is correct for blending. The
   only lever is how much of the content is transparent - and it is the same lever that would bring
   write bandwidth back down towards Geometry Dash's.
4. **Vertex load, 35.5% of GPU time, billed per tile.** The 80 presets include 64-vertex circles that
   often cover 20-40 px on screen. A screen-size LOD (simplified mesh for small shapes) is the only
   large GPU lever left. Real work, real payoff.
5. **`FinishFrameRendering`, 5.70 ms - the largest single line, and unexplained.** Expand it in the
   Hierarchy. If it is `Present`/`WaitForPresent`, it is waiting on the display (77 fps on a 60 Hz
   panel) and is a measurement artifact rather than a cost.
6. **Hygiene.** `ProfilerEndFrame` and other development-build overhead disappear in release. Check
   `_Cull: 0` in `ReleaseOpaque.mat` - the shader is written for `Back`.
7. **Content budget for the 5000-object target.** Budget against *object count x average screen
   coverage*, not object count. Today's 1000 shapes give 2-4x overdraw; the same sizes at 5000 give
   10-20x and put the fragment ceiling right back.

## Still open

- **How much early-Z actually rejects** now that `DepthSorted_Tag` is off and the order is finally
  front-to-back. The prepass would answer it but costs more than it saves, so the question stands.

## Re-running these measurements

Snapdragon Profiler works on this device, but two things silently produce an empty session:

- **Choose Vulkan, and only Vulkan, in the capture's API list.** The Android build is Vulkan-only
  (`m_BuildTargetGraphicsAPIs` = 15000000). A Snapshot requested as OpenGL activates and deactivates
  within ~80 ms with nothing captured.
- **Realtime counters land under the System node, not under the process.** Expect the per-process node
  to stay empty; the game is the only load on screen, so the global numbers are its own.

Aggregation: a `.sdp` file is a ZIP containing a SQLite database; join `tblDataLog` -> `Metric` ->
`tblMetricDouble` on `valueID = rowid`, bucket by second, and gate on **`% Shaders Busy > 30`** to
find the active window. The old gate (`% Time Shading Fragments > 50`) selected zero buckets once
fragment work fell - that is now a stale rule.

Frame times: Unity's Profiler capture writes a `.highlights` sidecar next to the `.data`, and it is
readable without Unity - header `HIGHLIGHTS_INFO`, then `capacity`/`count` ints, a 16.67 ms target
frame time float, then two `count`-long `float32` arrays in nanoseconds. Take medians from those;
single frames selected by hand in the Hierarchy run 1.4-1.6x heavier than the median and are not
comparable across sessions.

Unity's own GPU module reports `GPU: --ms` on this device: GPU timings come from Snapdragon Profiler,
frame timings from Unity, permanently. Perfetto exposes no GPU data sources here, and `dumpsys
gfxinfo` is useless for a Unity app because Unity renders past HWUI.
