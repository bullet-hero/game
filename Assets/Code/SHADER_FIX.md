- % Shaders Busy, % Time Shading Fragments, % Time Shading Vertices — фрагментный это упор или нет. Ожидание: фрагментный под 90%.
- Avg Bytes / Fragment, Read Total (Bytes/sec), Write Total (Bytes/sec) — пропускная способность памяти. На тайловом GPU именно она обычно и есть потолок, а не ALU.
- % Texture Fetch Stall, % Texture L1 Miss — попадание в кэш при выборке атласа. Прямая проверка того, стоило ли включать Bilinear и мипы.
- % Shader ALU Capacity Utilized — если он низкий при высоком % Shaders Busy, шейдер стоит в памяти, а не считает.
- Clocks / Second + GPU frequency — обязательно, см. про троттлинг ниже.

# Shader / fillrate: what the device actually measured, and what we do about it

This file exists because every rendering decision before it was reasoning without data. TODO.md's
rendering section ends on "profile on real device - still not done, and still the prerequisite for
every item below". That prerequisite is now met, and the numbers below settle it: the mobile GPU is
fragment-bound and nothing else. Memory bandwidth, vertex work and CPU-side batching are all
comfortably below the ceiling. Everything below follows from that one fact, and the standing
work list is the last section of this file.

## How the numbers were taken

- Device: Xiaomi `sweet` / 2209116AG, SM6150 (Snapdragon 732G, **Adreno 618**), Android 13, MIUI,
  no root, SELinux enforcing. Graphics API is Vulkan, and Vulkan only.
- Scene: the main menu with 1000 background shapes (`MenuScope.prefab`, `_backgroundSettings.length`),
  running at 20-30 fps. This is the standing stress case, not a synthetic one.
- Shader state: the alpha-tested opaque `Unlit2D.shader` (`Blend Off`, `ZWrite On`,
  `clip(texColor.a - _AlphaCutoff)`), render scale 1, no MSAA.
- Tool: Snapdragon Profiler, Realtime mode, 40219 samples over ~5.5 minutes. Aggregates below are
  computed from the saved session's `sdp.db` (a `.sdp` file is a ZIP containing a SQLite database;
  join `tblDataLog` -> `Metric` -> `tblMetricDouble` on `valueID = rowid`), not read off the graphs.

The counters arrive under the profiler's **System** node with pid `0xFFFFFFFE`, never under the
process node - on this device Adreno exposes them globally only. That is not an error and not
something to keep re-configuring; the game is the only load on screen, so the numbers are its own.

## Measurements

| Counter | mean | p50 | max |
|---|---:|---:|---:|
| % Time Shading **Fragments** | **97.31** | 97.25 | 100.00 |
| % Time Shading Vertices | 1.98 | 1.96 | 11.12 |
| % Shaders Busy | 90.08 | 89.72 | 100.00 |
| % Shader **ALU** Capacity Utilized | **69.61** | 69.36 | 86.14 |
| % **Texture Fetch Stall** | **31.32** | 30.52 | 45.39 |
| % Texture L1 Miss | **4.21** | 4.68 | 35.24 |
| Avg Bytes / Fragment | **0.09** | 0.09 | 0.12 |
| **GPU % Bus Busy** | **2.76** | 3.41 | 3.87 |
| Read Total | 670 MB/s | 733 MB/s | 3.33 GB/s |
| Write Total | 476 MB/s | 524 MB/s | 2.84 GB/s |
| Clocks / Second | 650.0 MHz | 649.99 MHz | 675.4 MHz |

## What the numbers say

**Fragment-bound, unambiguously.** 97.3% of GPU time shades fragments, 2.0% shades vertices, and the
shader cores are busy 90% of the time - there is no idle to recover. This also identifies the
`Gfx.WaitForRenderThread` / `Semaphore.WaitForSignal` block that dominates the Unity Profiler's main
thread (39.82 ms out of a 52.19 ms frame): the main thread is waiting on the GPU, not on the render
thread's own CPU work. Optimising CPU-side rendering code cannot move this frame time.

**Vertex work is free.** At 2% utilisation the vertex pipeline is idle. Any amount of extra geometry
spent to remove fragments is paid for out of a budget nothing is using.

**Memory bandwidth is not the ceiling, and this contradicts the earlier assumption.** `GPU % Bus Busy`
is 2.76%, `Avg Bytes / Fragment` is 0.09 bytes, and real traffic sits near 1.2 GB/s combined against
LPDDR4X. The 3.3 GB/s read peak is a single outlier, not the operating point. The practical
consequence: **compressing the atlas will not buy frame time.** It saves VRAM, nothing more, and it
drops out of the performance plan entirely.

**The cost is ALU plus texture filtering.** ALU capacity sits at 69.6% while the texture pipe stalls
31.3% of the time - yet L1 misses are only 4.2%. The texels are in cache; the stall is the filtering
unit's own throughput. Bilinear filtering is 4 taps per fetch against Point's 1, and Bilinear was
enabled on `Atlas2048` two steps back to fix ragged edges. That trade is real and is now measurable
rather than assumed.

**No thermal throttling.** 650 MHz held with under 0.1% spread across 5.5 minutes. Two consequences:
device measurements taken minutes apart are comparable, and the earlier MSAA rejection (79.66 ms at
render scale 0.5 with MSAA 4x against 52.19 ms at render scale 1 without) was not a thermal artifact.
The GPU never reaches the Adreno 618's 825 MHz peak - the governor holds this step, it cannot be
pinned without root, and 650 MHz is therefore the honest sustained clock to plan against.

## Reference point: Geometry Dash on the same device

A second Realtime session profiled *Geometry Dash* on the same phone, playing Blackfire - one of the
graphically heaviest levels in the game - for 23 minutes, of which the last 5 are aggregated here. It
ended in the level's 3D-cube section at roughly 5 fps. This is a shipped commercial title of the same
genre hitting its own worst case on the same hardware, which makes it the only honest yardstick we
have for "how much of this is us and how much is the GPU".

| Counter (median) | Bullet Hero | Geometry Dash | ratio |
|---|---:|---:|---:|
| % Time Shading Fragments | 97.25 | 99.77 | 1.0x |
| % Time Shading Vertices | 1.96 | 0.22 | 8.9x |
| % Shaders Busy | 89.72 | 92.95 | 1.0x |
| % Shader ALU Capacity Utilized | 69.36 | 46.86 | **1.5x** |
| % Texture Fetch Stall | 30.52 | 1.23 | **24.7x** |
| % Texture L1 Miss | 4.68 | 13.11 | 0.4x |
| Avg Bytes / Fragment | 0.09 | 0.26 | 0.3x |
| Avg Bytes / Vertex | 5.44 | 26.15 | 0.2x |
| Read Total | 733 MB/s | 962 MB/s | 0.8x |
| Write Total | 524 MB/s | 392 MB/s | 1.3x |
| Clocks / Second | 650.0 MHz | 565.1 MHz | 1.2x |

**Being fragment-bound is not our bug - it is what this genre looks like on this GPU.** Both titles
shade fragments ~99% of the time with the shader cores ~90% busy, and neither spends anything on
vertices. Geometry Dash at 5 fps runs at a pinned 650 MHz with 99.8% fragment time: it is buried in
fillrate exactly like we are. No amount of CPU-side work rescues either of us; only cheaper fragments
do. The architecture choice is sound, the per-fragment cost is what differs.

**Our fragment is far more expensive than theirs.** ALU 69.4% against 46.9%, and texture stall 30.5%
against 1.2%. Add those: our shader sits at ~100% of the pipe with no headroom left, theirs at ~48%
with half the pipe spare. That spare capacity is also *why* they absorb a 13.1% L1 miss rate without
stalling while we stall 25x more on a 4.7% miss rate - hiding memory latency requires spare ALU work
to run underneath it, and we have none. Our two problems compound each other rather than adding up.

**They spend vertices freely and it costs nothing.** 26.2 bytes per vertex against our 5.4 - fat
vertex formats, real geometry - at 0.22% of GPU time. This is the per-shape-geometry trade being
made by a shipped game and coming out free, which is the strongest external evidence we are going to get for it.

**The between-location hitches are not GPU.** In the 20-second buckets around those transitions the
clock collapses to 220-270 MHz and read bandwidth to ~300 MB/s while fragment time stays at 99.8%.
That is a starved GPU waiting on the application, i.e. a CPU/IO stall. Worth recognising the signature,
because our own level-load hitches will look the same and must not be mistaken for a rendering cost.

## Result: the vertex-stage gradient shipped, and it moved the texture stall

Third session, 6081 samples over 77 s, same menu with 1000 shapes. The build is the restored blended
shader (`Blend`/`ZWrite 0`, transparent queue, `clip` at 0.003) plus the vertex-stage gradient, with
Bilinear and mipmaps still on and render scale 1.

| Counter (median) | Opaque experiment | Current build | Geometry Dash |
|---|---:|---:|---:|
| % Time Shading Fragments | 97.25 | 95.23 | 99.77 |
| % Time Shading Vertices | 1.96 | 4.20 | 0.22 |
| % Shaders Busy | 89.72 | 94.93 | 92.95 |
| % Shader ALU Capacity Utilized | 69.36 | 66.72 | 46.86 |
| % Texture Fetch Stall | 30.52 | **2.37** | 1.23 |
| Clocks / Second | 650.0 MHz | 800.0 MHz | 565.1 MHz |

**The texture stall fell 13x, from 30.5% to 2.4%, which lands it beside Geometry Dash's 1.2%.** The
predicted mechanism held: latency hides underneath other work, and freeing ALU in the fragment stage
is what gave it something to hide under. Attribution is not perfectly isolated - the shader also went
from opaque alpha-test back to blended in the same build - but the clock rose from 650 to 800 MHz
between the runs, which makes memory *relatively* slower and would have pushed the stall up, not down.

**Vertex time doubled, from 1.96% to 4.20%, which is the whole price paid.** Exactly the trade the
counters argued for, at a scale that remains irrelevant.

**What is left is fragment count, and nothing else.** The fragment shader is now one fetch, one
multiply and a clip - close to the floor for a textured quad - yet ALU still reads 66.7% against
Geometry Dash's 46.9%, and `% Shaders Busy` actually rose to 94.9%. That number is no longer about
instructions per fragment; it is about how many fragments run. Only per-shape geometry changes it.

### The full counter set, and the first frame time in milliseconds

A fourth capture exported the complete metric set as CSV (`Process,Category,Metric,Timestamp,
TimestampRaw,Value`) over 198.7 s, of which 25 s are actual rendering - the rest is idle and has to be
filtered out or every median reads zero. Gate on `% Time Shading Fragments > 50` in 1-second buckets.

| Counter (median, active window) | Opaque experiment | Current build | Geometry Dash |
|---|---:|---:|---:|
| % Time Shading Fragments | 97.25 | 92.24 | 99.77 |
| % Time Shading Vertices | 1.96 | 6.45 | 0.22 |
| % Shader ALU Capacity Utilized | 69.36 | **55.75** | 46.86 |
| % Texture Fetch Stall | 30.52 | **2.04** | 1.23 |
| % Texture L1 Miss | 4.68 | 8.99 | 13.11 |
| % Vertex Fetch Stall | - | 0.84 | - |
| Avg Bytes / Fragment | 0.09 | 0.13 | 0.26 |
| Avg Bytes / Vertex | 5.44 | 10.73 | 26.15 |
| GPU % Bus Busy | 3.41 | 3.85 | - |
| Read Total | 733 MB/s | 1068 MB/s | 962 MB/s |
| Write Total | 524 MB/s | 626 MB/s | 392 MB/s |
| Clocks / Second | 650.0 MHz | 800.0 MHz | 565.1 MHz |

Alongside it, the Unity Profiler attached over `adb forward` finally gives the frame in milliseconds -
**36.35 ms, roughly 27 fps** - and this capture runs at `_mobileRenderScale` **0.5**, a quarter of the
pixels, against the opaque experiment's 52.19 ms at scale 1. Normalising the clock (650 -> 800 MHz)
puts the old build at ~42.4 ms equivalent.

**That comparison is alarming rather than encouraging, and it is the most important number in this
file.** Quartering the pixel count, together with a cheaper fragment shader, moved the frame only
42.4 -> 36.35 ms. Carry it through to the GPU portion: ~72% of the old frame was render sync, so ~30.5
ms of GPU at full resolution against 26.3 ms now at quarter resolution - a 14% drop where a workload
whose cost is proportional to covered pixels would have dropped by roughly 4x. **Fragment cost here
does not scale with resolution**, even though the counters insist 92% of GPU time is spent shading
fragments. Both are true only if the work is dominated by something per-primitive rather than
per-pixel: tile binning across 1000 heavily overlapping quads, the 2x2 fragment-quad granularity that
small triangles waste, and per-batch cost across the 80 cloned materials are the candidates.

**The paragraph above turned out to be wrong, and the clean A/B is what killed it.** Read it as a
record of a hypothesis that did not survive; the decomposition in the next section replaces it.

**The comparison is also badly confounded and must not be trusted as it stands** - shader, clock and
render scale all changed between the two points, and the older one was opaque with `ZWrite On`, which
is cheaper per fragment than the blending we returned to. The clean experiment is one line: flip
`_mobileRenderScale` between 0.5 and 1 on *this* build and change nothing else. Until that runs, the
paragraph above is the leading hypothesis, not a finding. The render-scale state of the third session
(6081 samples) was never recorded and cannot be assumed.

Where the 36.35 ms goes:

| Marker | ms | share |
|---|---:|---:|
| `PreLateUpdate.EndGraphicsJobsAfterScriptUpdate` | 20.15 | 55.3% |
| `PostLateUpdate.FinishFrameRendering` | 6.14 | 16.8% |
| `PresentationSystemGroup` | 3.50 | 9.6% |
| `VContainerUpdate` | 2.70 | 7.4% |
| `PostLateUpdate.ProfilerEndFrame` | 0.83 | 2.2% |
| `PreLateUpdate.UIElementsUpdatePanels` | 0.34 | 0.9% |
| `PostLateUpdate.UpdateAudio` | 0.31 | 0.8% |

**26.3 ms of 36.35 - 72% of the frame - is the render sync**, which is the same conclusion the GPU
counters reach, now confirmed from the CPU side. Graphics Jobs are enabled on Android
(`m_BuildTargetGraphicsJobs: 1`), so the wait surfaces as `EndGraphicsJobsAfterScriptUpdate` rather
than as the `Gfx.WaitForRenderThread` this used to be read from.

**The CPU floor is ~7.7 ms and is no longer negligible.** If the GPU became free tomorrow the frame
would still not go below roughly 8-10 ms (~100-125 fps). `PresentationSystemGroup` and
`VContainerUpdate` both scale with object count, so this is what collapsing the 80 cloned materials - and the CPU side in
general - has to answer for on the way to 5000 objects. `ProfilerEndFrame` is measurement overhead,
not content. Note also that Unity's own GPU module reports `GPU: --ms` on this device: GPU timings
have to come from Snapdragon Profiler, frame timings from Unity, permanently.

**ALU came down 69.4 -> 55.8 and the texture stall confirms at 2.04%.** L1 misses actually rose
(4.7 -> 9.0) while the stall collapsed, which is the latency-hiding mechanism visible in one line: the
misses did not go away, they became affordable. Bandwidth rose too (read 733 -> 1068 MB/s), as
blending reads the framebuffer back, and `GPU % Bus Busy` stays at 3.85% - still nowhere near a limit.

## The render-scale A/B, and the number that explains everything

Same build, one variable, `_mobileRenderScale` 0.5 against 1. Unity Profiler, `PlayerLoop`:

| Marker | scale 0.5 | scale 1 |
|---|---:|---:|
| `PlayerLoop` | 36.35 ms | **77.12 ms** |
| `EndGraphicsJobsAfterScriptUpdate` | 20.15 | 64.26 |
| `FinishFrameRendering` | 6.14 | 4.42 |
| render sync (sum of the two) | 26.29 | 68.68 |
| `PresentationSystemGroup` | 3.50 | 1.87 |
| `VContainerUpdate` | 2.70 | 3.24 |

Quartering the pixels cut GPU time 68.68 -> 26.29 ms, a factor of **2.61**. Solving
`P*pixels + C` across the two points gives **P = 56.5 ms of per-pixel work and C = 12.2 ms of
resolution-independent work** at full resolution. So **82% of GPU time scales with pixels**: this
workload is fillrate-bound after all, and the previous section's hypothesis is dead.

The full counter set at scale 1 says what those pixels are:

| Counter (median, active) | value |
|---|---:|
| GPU % Utilization | 99.94 |
| **Fragments Shaded / Second** | **2.34 billion** |
| Vertices Shaded / Second | 371 thousand |
| **ALU / Fragment** | **27.4** |
| ALU / Vertex | 191.3 |
| Textures / Fragment | 1.10 |
| % Time ALUs Working | 77.53 |
| % Texture Pipes Busy | 65.43 |
| % Shaders Stalled | 9.80 |
| % Texture Fetch Stall | 2.36 |
| % Texture L2 Miss | 9.77 |
| % Linear Filtered | 92.24 |
| GPU Temperature | 63.4 C |
| Clocks / Second | 800.0 MHz |

**Overdraw is roughly 60-70x.** 2.34 billion fragments per second at a ~77 ms frame is ~180 million
fragments in one frame, against 1080x2400 = 2.59 million screen pixels. Every pixel on screen is
being shaded around seventy times. That single number explains the whole profile, and it is why no
shader-level change was ever going to be enough - at 70x overdraw the fragment shader could be free
and the frame would still be dominated by rasterizing the same pixel seventy times over.

**ALU per fragment is 27.4, roughly five times the shader's own arithmetic.** The fragment does one
sample, one `half4` multiply and a clip - call it five or six operations. The rest is varying
interpolation, which Adreno performs on the shader ALUs rather than in fixed-function hardware, so
every interpolator is recurring per-fragment ALU cost. That is a caveat on the vertex-stage gradient worth recording:
moving the gradient to a `COLOR` varying did not make its cost vanish, it converted explicit lerps
into interpolation work. The texture stall did collapse (30.5% -> 2.4%), which was the larger win, but
`% Shader ALU Capacity Utilized` only moved 69.4 -> 66.6 at equal resolution. Fewer interpolators is
therefore still a live optimisation, and packing `uv` + colour tighter is the cheap version of it.

## Result: per-shape geometry shipped - 77.12 -> 33.01 ms, and early-Z contributes nothing

Fifth session (`SDP_2026-08-12_04-56-05.sdp`, 539 s recorded, 28 s of it active after gating on
`% Time Shading Fragments > 50` in 1-second buckets, 493 samples per counter), against the same menu
with 1000 background shapes - now **700 opaque / 300 transparent, interleaved**
(`BackgroundShapesService`) - at render scale **1**, MSAA off. Per-shape geometry, the two-shader
split and the vertex-stage gradient are all live. Unity Profiler over `adb forward` alongside it.

| Marker | scale 1, before | scale 1, now | |
|---|---:|---:|---:|
| `PlayerLoop` | 77.12 | **33.01** | 2.34x |
| `EndGraphicsJobsAfterScriptUpdate` | 64.26 | 23.48 | |
| `FinishFrameRendering` | 4.42 | 2.91 | |
| **render sync (sum of the two)** | 68.68 | **26.39** | 2.60x |
| `PresentationSystemGroup` | 1.87 | 1.77 | |
| `VContainerUpdate` | 3.24 | 1.98 | |

| Counter (median, active) | before | now | Geometry Dash |
|---|---:|---:|---:|
| % Time Shading Fragments | 92.24 † | 84.60 | 99.77 |
| % Time Shading Vertices | 6.45 † | 13.43 | 0.22 |
| % Shaders Busy | 94.93 ‡ | 90.44 | 92.95 |
| % Shader ALU Capacity Utilized | 55.75 † | **38.06** | 46.86 |
| **ALU / Fragment** | 27.4 | **16.47** | - |
| ALU / Vertex | 191.3 | 183.40 | - |
| **Fragments Shaded / Second** | 2.34G | **1.65G** | - |
| Vertices Shaded / Second | 371k | **1.45M** | - |
| Pre-clipped Polygons / Second | - | 1.06M | - |
| Average Polygon Area | - | 1.6k px | - |
| Textures / Fragment | 1.10 | 1.27 | - |
| % Shaders Stalled | 9.80 | 28.31 | - |
| % Texture Fetch Stall | 2.36 | 2.42 | 1.23 |
| % Texture L1 / L2 Miss | 8.99 † / 9.77 | 17.35 / 7.13 | 13.11 / - |
| % Vertex Fetch Stall | 0.84 † | 0.93 | - |
| Avg Bytes / Fragment | 0.13 † | 0.10 | 0.26 |
| Avg Bytes / Vertex | 10.73 † | 15.15 | 26.15 |
| GPU % Bus Busy | 3.85 † | 5.53 | - |
| Read / Write Total | 1068 † / 626 † MB/s | 1.42G / 864 MB/s | 962 / 392 MB/s |
| GPU Temperature | 63.4 C | 55.0 C | - |
| Clocks / Second | 800.0 MHz | 650.0 MHz | 565.1 MHz |

The "before" column is not one capture, and mixing them silently would be the same confounding this
file already got burned by once. Unmarked values come from the scale-1 counter set in "The
render-scale A/B" above, which is the like-for-like point. **†** marks a counter only ever captured
at scale **0.5** (the fourth capture) - directionally usable, not comparable in magnitude. **‡** marks
the third session, whose render scale was never recorded.

**Per-shape geometry delivered what it promised, to the digit.** Overdraw is now 1.65G fragments/s at
30.3 fps = 54.5M fragments per frame against 2.59 million screen pixels: **21.0x, down from ~70x**.
The prediction made off the quad-coverage measurement was "from ~70x toward ~21x", since shapes cover
29.4% of their own quads. The 3.3x drop in fragments matches the
3.2x drop in clock-normalised GPU time (26.39 ms at 650 MHz is 21.44 ms of 800 MHz work, against
68.68), so the frame is accounted for by fragment count alone.

**`GPU % Utilization` is not an occupancy figure, and the earlier tables should be read accordingly.**
The metric's own description in `sdp.db` says it is computed against the maximum clock rate and that
this GPU could not report one, so a default is substituted - 650/800 = 81.25%, which is exactly the
81.16 measured. The real occupancy counter is `% Shaders Busy`, and at 90.4% it has not moved. The GPU
is still the ceiling: 26.39 of 33.01 ms, i.e. 80% of the frame, is render sync. The CPU floor is
6.62 ms.

**Early-Z rejects essentially nothing, and that is the whole remaining opportunity.** Rasterised
coverage is `Average Polygon Area` x `Pre-clipped Polygons/Second` = 1.6k x 1.06M = 1.70G pixels per
second, against 1.65G fragments actually shaded - 97% of what is rasterised reaches the shader. At
21x overdraw an unordered opaque pass should survive H(21) = 3.6 of every 21, i.e. reject some 83%.
`ZWrite On` is currently running for free on the device: the win measured above came from deleting
padding fragments and from a cheaper fragment (ALU/fragment 27.4 -> 16.5), not from depth rejection.

**The likely cause is the active renderer.** `UniversalRP.asset` has `m_RendererType: 1` and its
`m_RendererDataList` points at `Assets/Settings/Graphics/Renderer2D.asset` - the **2D Renderer**, not
the UniversalRenderer. Depth Priming does not exist as an option on it, and its draw ordering is the
2D transparency sort rather than a front-to-back depth sort, which is the worst possible order for
early-Z and fits the 97% figure. Two things have to be measured before acting on this, in order:

- **A/B the ratio, one field, two sessions.** `lengthOpaque` 1000 / `lengthTransparent` 0 against
  0 / 1000 in `MenuScope.prefab`. If the frame time is the same either way, the opaque path is
  currently buying nothing on this renderer and the diagnosis is confirmed.
- **Then evaluate UniversalRenderer (Forward) + Depth Priming.** Whether the 2D Renderer is needed at
  all is a separate question - nothing in the project uses `Light2D` or sorting layers - and it is
  the only route to what the opaque path was built for. Upside on this same content is another
  4-6x on the per-pixel term.

**A second unexplained number: 2.7x more geometry than the content implies.** 1.06M polygons/s and
1.45M vertices/s at 30.3 fps is 35k polygons and 47.9k vertices per frame, against the 12.8k / 13.5k
that 1000 shapes should cost (the 80 presets in `Assets/Settings/PresetsShapeColliders/` average 13.5
vertices and 12.8 triangles each). Unindexed meshes would explain the vertex side (12.8 triangles x 3
= 38.4) but not the polygon side. Vertex work is 13.4% of GPU time so this is not urgent, but it is
unexplained, and the cheap way to close it is the Profiler's **Rendering** module - `Triangles Count`,
`Batches Count`, `SetPass Calls` - which was present but not collecting during this capture.

## The opaque/transparent A/B: the opaque path is worth 1.89x, and none of it is early-Z

The experiment the section above asked for, run as one field: `lengthOpaque` 0 / `lengthTransparent`
1000 in `MenuScope.prefab` against the shipped 700 / 300, same build, same scene, same render scale 1
(`SDP_2026-08-12_12-49-35.sdp`, 22 s active, 417 samples per counter).

| | 700 / 300 | 0 / 1000 |
|---|---:|---:|
| `PlayerLoop` | 33.01 ms | **52.40 ms** |
| `EndGraphicsJobsAfterScriptUpdate` | 23.48 | 36.13 |
| `FinishFrameRendering` | 2.91 | 4.46 |
| **render sync** | 26.39 | **40.59** |
| `PresentationSystemGroup` | 1.77 | 3.48 |
| `VContainerUpdate` | 1.98 | 4.15 |
| Clocks / Second | 650.0 MHz | 800.0 MHz |
| **render sync, normalised to 800 MHz** | **21.44** | **40.59** |
| **ALU / Fragment** | **16.47** | **27.45** |
| % Shader ALU Capacity Utilized | 38.06 | 56.06 |
| % Time ALUs Working | 45.04 | 66.00 |
| % Shaders Busy | 90.44 | 93.49 |
| % Shaders Stalled | 28.31 | 16.56 |
| Fragments Shaded / Second | 1.65G | 1.84G |
| Pre-clipped Polygons / Second | 1.06M | 937.7k |
| Average Polygon Area | 1.6k px | 2.1k px |
| GPU Temperature | 55.0 C | 51.1 C |

**Making 70% of the shapes opaque is worth 1.89x of GPU time** (21.44 against 40.59 ms at a common
clock; 1.59x on the raw frame, since the governor happened to hold 650 MHz on the lighter run and
800 MHz on the heavier one). Extrapolating the per-fragment cost from the mix - 16.47 = 0.7x + 0.3 x
27.45 - puts an opaque fragment near 11.8 ALU against a transparent one's 27.45, i.e. **2.3x cheaper
per fragment**, and that alone accounts for essentially the whole 1.89x.

**Where those ALUs go is the shader difference, not depth.** The transparent path carries `clip()`, an
alpha channel through the interpolator (`half4` instead of `half3`), and a blend, which is a
read-modify-write of the framebuffer. None of that is rejection.

**The clock is why the raw frame numbers understate it.** Both runs report `GPU % Utilization` at the
ratio of their own clock to the assumed 800 MHz maximum (81.16 at 650, 99.91 at 800) - more evidence
that the counter is derived from the clock and not from occupancy. `% Shaders Busy` is 90-93% in both.

**Early-Z is confirmed absent, this time from a ratio that does not depend on knowing the frame rate.**
Rasterised coverage over shaded fragments is 1.70G / 1.65G = **97.3%** for the 700-opaque mix, and
1.97G / 1.84G = **93.4%** for the all-transparent run. The mix rejects LESS than the run that has no
depth buffer participation at all - the opposite of what depth rejection would produce. Both figures
are simply "everything rasterised gets shaded, minus what is trivially rejected" (`% Prims Trivially
Rejected` is 3.67 and 2.84 respectively, which is the entire difference).

**Two CPU markers moved with the ratio and should not have.** `PresentationSystemGroup` 1.77 -> 3.48
and `VContainerUpdate` 1.98 -> 4.15. The first has a plausible mechanism - the transparent prototype
carries `DepthSorted_Tag`, so Entities Graphics per-entity depth sorting runs over 1000 objects
instead of 300, meaning the opaque path saves CPU as well as fragments. `VContainerUpdate` has no
such mechanism (the rotation job and `PlayerService.Tick` do not know which pool a shape is in) and
is more likely frame-to-frame noise from a single sampled frame. Worth re-reading off an averaged
window before it is treated as a finding.

**The ~3x geometry discrepancy is closed, and it is tile binning, not extra passes.** See the next
section.

## 975 draw calls for 1000 shapes: the batching is gone, and that is now the second cost centre

Unity's Rendering module, read off the all-transparent run (the stats panel does not record which
capture it belongs to, so treat the attribution as one run rather than as both):

```
SetPass Calls: 9    Draw Calls: 975    Triangles: 13.2k    Vertices: 14.5k
Draw Calls Breakdown: Standard: 2, BRG: 968, Null Geometry: 5
Used Buffers: 247 / 170.5 MB    Render Textures Changes: 6
```

**The content is exactly what it should be.** 13.2k triangles and 14.5k vertices against the 12.8k /
13.5k the 80 presets in `Assets/Settings/PresetsShapeColliders/` predict for 1000 shapes. Nothing is
drawing the scene twice; per-shape geometry costs precisely what the assets say.

**The 3x discrepancy against the GPU counters is tile binning.** Adreno is a tile-based renderer and
`Pre-clipped Polygons/Second` counts a polygon once per tile it touches. Predicted tiles per polygon
at a 64x64 tile: 2.94 for the all-transparent run (`Average Polygon Area` 2.1k px, i.e. a 46 px
side) and 2.64 for the mix (1.6k px, 40 px). Measured factors against Unity's own triangle count:
3.72 and 2.65. The second matches outright, the first runs over - and the direction is the point:
the run with the LARGER average shape has the larger factor, which is what per-tile counting
predicts and what a duplicated render pass does not. The same multiplication applies to `Vertices
Shaded`, so vertex work is billed per tile too. It is 8-13% of GPU time today and not a problem, but
it is a real multiplier on any future decision to make shape geometry denser.

**968 of 975 draw calls are BRG, and that is one draw call per shape.** Instancing is not happening.
The mechanism is `RenderShapeInstancesChunkJob` writing `MaterialMeshInfo.Mesh` per entity every
frame: entities inside one ECS chunk carry different meshes, and Entities Graphics cannot merge
draws whose mesh differs, so it emits one per object. Note what this means for collapsing
the 80 cloned materials in `TextureRegistry.Register` is necessary but nowhere near sufficient. Even
at one material the mesh alone keeps the draws apart, and the floor is 80 draws (one per distinct
mesh) only if entities are GROUPED by mesh so a chunk is homogeneous. `SetPass Calls: 9` says state
changes are already cheap; it is the 968 submissions that cost.

This is the next thing to size: with the fragment cost cut 3.2x by per-shape geometry and another 1.89x
available from the opaque path, per-draw CPU/driver cost is a larger share of what remains than it
has ever been, and unlike the fragment work it does not shrink when the content gets smaller.

## Renderer2D -> UniversalRenderer: overdraw 21x -> 8x, and the ceiling moves off fragments

The renderer was swapped for the Forward one (`Assets/Settings/Graphics/UniversalRenderer.asset`,
created for this; `UniversalRP.asset`'s `m_RendererDataList` repointed at it, `Renderer2D.asset` left
in place so the revert is one line). Both URPGlitch features were carried over. Depth Priming stays
**Disabled** on purpose - the point of this step is to isolate what the draw ORDER alone is worth,
and a forced prepass would add a second geometry pass on top of a draw-call count that is already a
problem. Same scene, 700 / 300, render scale 1 (`SDP_2026-08-12_13-28-52.sdp`, 20 s active, 361
samples).

| Counter (median, active) | Renderer2D 700/300 | Renderer2D 0/1000 | **Forward 700/300** |
|---|---:|---:|---:|
| **Fragments Shaded / Second** | 1.65G | 1.84G | **827.5M** |
| fragments per frame | 54.5M | 96.4M | **20.8M** |
| **overdraw** | 21.0x | 37.2x | **8.0x** |
| % Time Shading Fragments | 84.60 | 90.84 | 76.22 |
| % Time Shading Vertices | 13.43 | 8.21 | 20.78 |
| % Shader ALU Capacity Utilized | 38.06 | 56.06 | **23.96** |
| % Shaders Busy | 90.44 | 93.49 | 88.38 |
| % Shaders Stalled | 28.31 | 16.56 | **44.96** |
| ALU / Fragment | 16.47 | 27.45 | 23.56 |
| % Texture Fetch Stall | 2.42 | 2.13 | 1.49 |
| % Texture L1 Miss | 17.35 | 12.79 | 31.74 |
| Avg Bytes / Fragment | 0.10 | 0.09 | 0.18 |
| GPU Temperature | 55.0 C | 51.1 C | **45.9 C** |
| Clocks / Second | 650.0 MHz | 800.0 MHz | 774.4 MHz |

**Fragment work halved while the clock went UP, which is the cleanest signal in this whole file.**
Overdraw 21.0x -> 8.0x with no depth prepass at all: the entire gain is the Forward renderer sorting
opaque geometry front-to-back where the 2D renderer sorted it by its own transparency axis. The Frame
Debugger confirms the mechanism directly - the render graph now shows `DrawOpaqueObjects` and
`DrawTransparentObjects` as separate passes (two Hybrid Batch Groups each), where the 2D renderer ran
everything through one queue.

**The ceiling has moved off fragments.** `% Shaders Stalled` is 44.96% (was 28.31) and ALU capacity is
down to 23.96% (was 38.06), while texture (1.49%), vertex (1.10%) and system-memory (0.05%) stalls are
all near zero. The shader cores are idle almost half the time waiting for work, not for data. GPU
temperature dropped 9 degrees. What feeds them is command submission - see the 968 draw calls above.

**Two counters got worse and neither is real.** `ALU / Fragment` 16.47 -> 23.56 and `% Texture L1 Miss`
17.35 -> 31.74: both are per-fragment ratios, and the fixed overheads (varying interpolation,
cold-miss fetches) now divide across less than half as many fragments. `Avg Bytes / Fragment` 0.10 ->
0.18 is the same arithmetic. The absolute texture stall went DOWN, which is what settles it.

**Frame time is not yet measured cleanly, and the numbers here should not be read as one.** The
overdraw figures above use 39.8 fps, taken as the median of the `.highlights` sidecar next to the
Profiler capture - a file whose format was reverse-engineered for this (`HIGHLIGHTS_INFO`, then
`capacity`/`count` ints, a 16.67 ms target-frame-time float, and two `count`-long `float32` arrays in
nanoseconds; medians 19.21 and 25.12 ms). Unity's own Hierarchy for a hand-selected frame of the same
run reads `PlayerLoop` 41.29 ms with 30.50 ms of render sync, i.e. **1.6x heavier than the median** -
which is exactly why the 33.01 ms recorded earlier for Renderer2D cannot be compared against it
either. Both are single samples from a distribution with a long tail. The honest comparison needs
medians from both renderers on the same content, and it has not been run.

**Open, and cheap: the two Glitch passes execute every frame regardless.** `AnalogGlitchPass
.RecordRenderGraph` gates only on `postProcessEnabled` and `isSceneViewCamera` - never on whether the
effect is actually on - so it allocates a full-screen texture and blits every frame, and
`DigitalGlitchRenderPass` is identical. On a tile-based GPU each of those is a render pass with a
full load/store of the target. This predates the renderer swap and is not caused by it, but with
fragment cost cut in half it is now a visible share of the frame (`FinishFrameRendering` 6.88 ms).

## Open question, answered: early-Z was the missing half

Early-Z only rejects what differs in depth. If every shape sits in the same Z plane, the depth buffer
discards nothing and the whole benefit of the opaque switch reduces to "no blending". If `Layer` maps
to a real Z spread and content sorts front-to-back, rejection is already working and the remaining
cost is exactly the quad padding per-shape geometry removes. `RectTransform2D.Apply` sums `layer` down the
parent chain and `LayerMath.GetGlobalLayer` computes the same at edit time - what needed checking was
what that effective layer becomes at raster time.

**Measured answer: rejection is not happening.** The depth spread exists - `Layer` is summed down the
chain and `BuildInstancesParentingJob.GetOpaqueZOffset` separates coplanar opaques - but 97% of
rasterised fragments still reach the shader (see the section above). Depth values differing is not
sufficient; the draw ORDER has to let the depth buffer be populated by nearer geometry first, and
under the 2D Renderer's transparency sort it is not. The question was worth answering before
per-shape geometry and the answer arrived after it - it paid off anyway, because removing padding is
independent of rejection.

## The work list

This replaces every numbered "Decisions" list this file used to carry - those were written before the
device was ever profiled and every one of them has since been either shipped or killed by a
measurement. What follows is the only current list.

**Where the ceiling is now.** Not on fragments any more: the shader cores idle 45% of the time while
texture (1.49%), vertex (1.10%) and system-memory (0.05%) stalls are all near zero, ALU capacity is
down to 24%, and the GPU runs 9 degrees cooler than it did. What feeds them is command submission and
the CPU behind it. Everything below is ordered by that.

### Done and measured

- **Per-shape geometry.** 77.12 -> 33.01 ms at equal render scale, overdraw ~70x -> 21x.
- **Gradient moved to the vertex stage.** Texture fetch stall 30.5% -> 2.0%.
- **The opaque/transparent split.** 1.89x of GPU time at 700 opaque / 300 transparent, entirely from a
  cheaper fragment (~11.8 ALU against 27.45), not from depth rejection.
- **Renderer2D -> UniversalRenderer (Forward).** Overdraw 21x -> 8x, from draw order alone, with Depth
  Priming still off.
- **The two Glitch passes no longer run when their effects are off** - gated in `AddRenderPasses`
  rather than only inside the pass, because `UniversalRenderer.HasPassesRequiringIntermediateTexture`
  scans the enqueue queue and a pass that enqueues and then bails still forces an offscreen colour
  target. `PostProcessingProvider.Enabled` additionally mirrors onto
  `UniversalAdditionalCameraData.renderPostProcessing`, which also drops URP's own colour-grading LUT
  and UberPost passes on a stack that resolves to defaults. **Not yet verified in the Editor** - no
  compile and no device run behind it yet.

### Left, in order

1. **Burst is switched off project-wide, and this is the cheapest item on the list.**
   `ProjectSettings.asset` carries `BH_USE_BURST_` for Android - with a trailing underscore, so
   `BH_USE_BURST` is not defined, and Standalone has no entry at all. **25 files** sit behind that
   gate: the whole build chain (`BuildIdsJob`, `BuildInstancesParentingJob`, `BuildAudioJob`,
   `BuildCameraJob`, `BuildThemeJob`, `BuildPostProcessingJob`), `RenderShapeInstancesChunkJob`, and
   the menu background's rotation job. All of it currently runs as plain IL2CPP. That is exactly where
   the frame now sits: `VContainerUpdate` 4.12 ms (`PlayerService.Tick` -> `LevelPlayer.Simulate` ->
   the job chain) and `PresentationSystemGroup` 2.91 ms (`RenderShapeInstancesChunkJob`).
   Two caveats: even with the define on, `BuildInstancesJob` and `RenderShapeInstancesChunkJob` have
   their attribute **commented out** (the first with a reason - `EffectMath.SetEffect` and the VFX bug
   - the second with none), and turning the define on is precisely what surfaced that VFX bug, so it
   needs a run with effects on screen, not just a build.
2. **968 draw calls -> ~80.** `RenderShapeInstancesChunkJob` writes `MaterialMeshInfo.Mesh` per entity,
   chunks end up heterogeneous, and Entities Graphics emits one draw per shape. Entities have to be
   **grouped by (material, mesh)** for the floor of one draw per distinct mesh to be reachable.
   Collapsing the 80 cloned materials in `TextureRegistry.Register` is part of this, not an
   alternative to it - `SetPass Calls` is already only 9, the cost is in the submissions. Largest and
   most architectural item left, and the only one that does not shrink when the content does.
3. **Depth Priming = Forced, but only after (2).** At 8x overdraw a prepass takes rejection most of the
   way to 1x, at the price of a second geometry pass - which is +968 draws today and +80 after (2).
   Running it first measures noise.
4. **Content budget.** 1000 shapes at `boundsSize` 3-6 is where the remaining 8x comes from, and that
   is authored data, not an engine failure. The 5000-object target has to be designed against
   *object count x average screen coverage*, not object count - 5000 shapes this size is hundreds of
   times overdraw, which no renderer survives.

### Closed by measurement - do not revisit

- **Atlas compression.** `GPU % Bus Busy` 2.76%; bandwidth was never the ceiling. Memory-footprint item
  only.
- **Point vs Bilinear on `Atlas2048`.** Cancelled at a 2.4% texture stall - nothing left to win, and
  the edge quality is effectively free. The atlas keeps Bilinear + mipmaps.
- **Single-channel texture.** Same reason, same fate.
- **Further fragment-shader work.** ALU/fragment and ALU capacity now sit below Geometry Dash's, which
  was the stated target. The next factor is not in the shader.
- **Alpha-to-coverage with MSAA.** MSAA 4x cost 79.66 ms/frame at render scale 0.5 against 52.19 ms at
  scale 1 with none, and it gives up early-Z on top of the sample cost.

## Re-running this measurement

Snapdragon Profiler works on this device, but two things silently produce an empty session:

- **Choose Vulkan, and only Vulkan, in the capture's API list.** The Android build is Vulkan-only
  (`m_BuildTargetGraphicsAPIs` = 15000000). A Snapshot requested as OpenGL activates and deactivates
  within ~80 ms with nothing captured.
- **Realtime counters land under System, not under the process.** Expect the per-process node to stay
  empty; read the System node.

Related but separate: the profiler's GPU plugins are denied `/sys/class/kgsl/kgsl-3d0/` by SELinux on
stock MIUI (`avc: denied ... tcontext=u:object_r:vendor_sysfs_kgsl:s0 permissive=0`), which costs the
frequency-derived metrics. The counters above still come through. Perfetto is not an alternative on
this device - it exposes no GPU data sources at all - and `dumpsys gfxinfo` is useless for a Unity app
because Unity renders past HWUI; use `dumpsys SurfaceFlinger --latency <layer>` for frame intervals
and `dumpsys thermalservice` alongside every run.
