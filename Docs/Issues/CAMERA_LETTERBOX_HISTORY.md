# Camera letterbox stutter

> **Status:** measured, understood and fixed, 2026-09-23. The fix is
> `Docs/Plans/CAMERA_FIXED_TARGET_PLAN_COMPLETED.md`; the numbers it produced are in "After the fix" below.
> **Reopened 2026-09-24**: in a release build the fix itself costs the 60 fps on that device - see
> "In a RELEASE build the fix costs the frame rate".

An aspect animation - a level animating `CameraTransform.Aspect`, which moves the letterbox bars -
cost 30 to 45 ms per frame on Android while the same level section cost 20 ms with the bars standing
still. On desktop it was invisible. This file is what the device said, so that the three hypotheses
below are not proposed again.

All numbers: Xiaomi 2209116AG, Android, Vulkan, URP with Render Graph, MSAA 2x, HDR off, Unity
6000.6.0f1, release build with `BH_PROFILING`. Every comparison is read INSIDE one capture, because
two captures of "the same level" are two different level sections and their medians differ by more
than the effect being measured.

## What it is

**The cost is the viewport's pixel size being different from the previous frame's.** Not the bars,
not the `camera.rect` write, not the direction of travel.

`GameCameraService` wrote `camera.rect` from `CameraMath.CalculateCameraTargetRect(aspect)`, a
continuous float, so an animating aspect produced a new pixel size every frame. URP sizes every
intermediate target from `cameraData.scaledWidth/scaledHeight`, so each of those frames allocated a
fresh colour, depth and MSAA attachment set that the render graph pool could never hit.

The measurement that settles it is a deliberately coarsened quantum on the viewport's pixel size -
fewer distinct sizes, same everything else. Three builds, one device, each read inside its own
capture, grouped by the `BH.Camera.RectGrow` / `BH.Camera.RectShrink` markers:

| quantum | growing | shrinking | still |
|---|---|---|---|
| 1 | n=41, 29.0 ms / 3.8 | n=13, 40.0 ms / 17.2 | n=1946, 20.5 ms / 0.00 |
| 16 | n=30, 23.1 ms / 0.00 | n=27, 45.0 ms / 14.5 | n=1943, 20.5 ms / 0.00 |
| 64 | n=18, 20.1 ms / 0.00 | n=17, 29.3 ms / 4.9 | n=1965, 19.7 ms / 0.00 |

(frame time / `Gfx.WaitForPresentOnGfxThread`, medians. Captures `00-29-17`, `01-28-23`, `01-43-48`.)

The same animation moved on 30 frames at quantum 16 and on 17 at quantum 64, and the cost followed
that count down. A quantum is not shippable - it stretches the picture by up to half a quantum and
the steps are visible at 16 - but it is what proved the mechanism.

## The cost is GPU-side and lands one frame late

This is why it looked unattributable before the `BH.Camera.*` counters existed. From capture
`01-43-48`, quantum 64:

```
434  20.72  size changed   present   0.00
435  35.89  size held      present  12.92
...
442  21.80  size changed   present   0.00
443 123.50  size held      present 106.71
```

The frame that changes the size queues the work; the next frame blocks in
`Gfx.WaitForPresentOnGfxThread` waiting for the GPU. A window also keeps costing after the last
move - 13 frames of decay from 36.8 ms back to 18.8 ms in capture `01-28-23` - which is a GPU queue
draining, not a per-frame stall. Selecting "the worst frames" by duration therefore lands on frames
where nothing moved, which is how the rect hypothesis was wrongly refuted the first time.

The CPU half of the reallocation, `Inl_NRPRGComp_ExecuteInitializeResources`, is 0.3-0.5 ms on a
moving frame against 0.03 ms on a still one. Real, and nowhere near the bill.

## After the fix

The camera is permanently full-screen and renders into a texture of its own; the letterbox is applied
when the frame is composited. Three captures of 2000 frames, grouped by `BH.Camera.AspectMove`
(`BH.Camera.RectGrow`/`RectShrink` fire on nothing at all any more, which is the point):

| capture | aspect moving | still |
|---|---|---|
| `03-26-58` | n=30, 19.78 ms, max 24.13 | n=1970, 17.82 ms, max 34.23 |
| `03-27-24` | n=97, 19.97 ms, max 24.13 | n=1903, 19.95 ms, max 39.52 |
| `03-29-13` | n=143, 17.95 ms, max 23.86 | n=1857, 18.68 ms, max 37.30 |

`Gfx.WaitForPresentOnGfxThread` is 0.00 and `Inl_NRPRGComp_ExecuteInitializeResources` 0.024-0.028 ms
in every group. **Not one of the 270 moving frames crossed 25 ms**, against 63-79% of them before,
and moving frames now have a LOWER maximum than still ones - the remaining spikes belong to the
level, not to the letterbox.

## What the fix costs

The presenting camera is a second full render graph per frame, and that is the whole bill. Medians
over STILL frames, read inside each capture, development build with `BH_PROFILING`:

| | before, `camera.rect` (`00-29-17`) | now (`04-29-36` / `04-30-03`) |
|---|---|---|
| `Inl_UniversalRenderTotal`, main | 2.92 | 5.17 / 4.57 |
| `ExecuteRenderGraph`, render thread | 1.21 (x1) | 1.95 (x2) |
| record + compile + execute RG, main | ~1.16 (x1) | ~1.71 (x2) |
| `RenderSingleCameraInternal: Main Camera` | 1.69 | 1.84 / 1.52 |
| `RenderSingleCameraInternal: presenter` | - | 1.19 / 1.10 |
| `RenderLoop`, render thread | 5.18 | 5.51 / 4.51 |
| `Gfx.WaitForPresentOnGfxThread` | 0.00 | 0.00 |

**About 1.7-2.2 ms of main thread and 0.7 ms of render thread, flat, every frame; nothing on the
GPU.** The extra full-screen blit does not show up at all - neither `RenderLoop` nor the present wait
moved - which is the same answer the whole-screen render gave. The presenter's own cost is a direct
measurement of its marker, so it does not depend on which section of a level the capture caught; the
frame times do, and 20.55 against 20.92/21.96 is not a comparison worth making.

What it buys is the aspect animation: 30-45 ms a frame with 9-17 ms of present wait, gone. In the
same captures the frames the aspect moves on are no worse than the still ones (20.15 against 20.92,
21.07 against 21.96), which is a flat couple of milliseconds traded for peaks tied to gameplay.

**These are development builds with the profiler attached**, and per-camera setup plus render graph
record/compile is exactly the managed, marker-dense code that instrumentation inflates most. A
release build should pay less, and has not been measured; two render graph executions a frame remain
whatever it pays. `LevelFramePresenter` strips the camera of everything a camera drawing nothing
cannot use - post-processing, AA, shadows, depth and colour copies, dithering, the volume stack - and
the table above is the state BEFORE that strip.

## In a RELEASE build the fix costs the frame rate - 2026-09-24

The table above is a development build, where the CPU ran a frame in ~20 ms and hid the GPU behind it.
A release build (gv0.16.1, same device, 2400x1080, MSAA 2x, target 60) moves the bottleneck: **the GPU
is ~93% busy on the pre-fix path already, and the offscreen path pushes it past the vsync.** Measured
with a `--camera-path` launch switch (one build, four launches; the switch was removed once this was
settled - `GameCameraService` in the commit that closed this section is the one that had it), `--frame-stats` windows
and Snapdragon Profiler realtime metrics, both read over GAMEPLAY only - level `new-zero-demo`:

| path | frame-stats, gameplay windows | GPU busy / clock | fragments per frame | read / write |
|---|---|---|---|---|
| `direct` (pre-fix) | 59.7-58.9 fps, >20 ms 0.5-1.8% | 93% @ 766 MHz | ~15.7 M (~6.0 screens) | 3.8 / 3.1 GB/s |
| `offscreen` (shipping) | 47-56 fps, >20 ms 7-27% | 98% @ 795 MHz | ~21.6 M (~8.3 screens) | 3.3 / 3.2 GB/s |
| `memoryless` | 48-54 fps, >20 ms 11-25% | 93% @ 761 MHz | ~21.7 M | 3.2 / 3.1 GB/s |
| `lean` (MSAA off) | 59.2-60.0 fps, >20 ms 0-1.4% | 51% @ 433 MHz | ~13.2 M (~5.1 screens) | 0.5 / 1.7 GB/s |

(fragments per frame = Snapdragon `Fragments Shaded / Second` / the window's fps. Captures
`SDP_2026-09-24_13-18-00`, `13-30-42`, `13-42-29`, `13-37-16`; logs `LOG*.md` of the same runs.)

- **The GPU is fragment-bound, not bandwidth-bound**: ~90% of its time is `% Time Shading Fragments`
  on every path, while `GPU % Bus Busy` sits at 13-15%. That is why `memoryless` changed nothing -
  it removes stores, and stores were never the limit.
- **The offscreen path adds ~6 M fragments a frame, about 2.3 full screens**, on a GPU with ~5%
  headroom - so frames alternate 16.7 / 33.3 ms, which is the "torn" feel and the 40-50 fps.
  Which passes those are is not measured yet: the presenter's level blit is one screen, the implicit
  resolve of the 2x MSAA target a likely second.
- **`lean` is not the offscreen path minus a cost; it is the offscreen path minus MSAA.** URP takes
  its intermediates' sample count from the camera's target texture
  (`UniversalRenderPipelineCore.GetIntermediateTexturesMSAA`), so a 1-sample target disables MSAA
  whatever the setting says. The first `lean` build also had no depth buffer, which render graph
  answers with a warning on every frame (`CreateBackbufferInfo`); `lean` keeps its depth now.
- **Resolved by the platform default, not by the path**: a phone's fresh settings (and every
  graphics reset on it) default to FXAA (`GameSavesFlow.ApplyPlatformGraphics`), which gives the
  offscreen target one sample - the measured `lean` configuration - while a desktop keeps MSAA.
  `GameCameraService` recreates the target when the sample count changes, so switching the setting
  mid-level takes effect. An EXISTING phone settings file keeps the MSAA it already holds.
- **The result screen is heavier than gameplay** on every path: with the level stopped, 20-42% of
  frames missed 20 ms (`direct` included) and the GPU ran 82-100%. Unexplained, separate problem.


- **The letterbox BARS cost the time** - the composite painting a larger bar area when the frame
  narrows. Measured a capture split by window instead of by marker: 186 still frames sitting at an
  already shrunk aspect ran at 19.6 ms with 0.00 ms of present wait, indistinguishable from a
  full-screen frame, while the 14 frames the aspect moved through ran at 40.0 ms with 16.8 ms.
  A standing letterbox is free at any bar size.
  Scope: capture `00-29-17`, Xiaomi 2209116AG, bars up to roughly a fifth of the screen.

- **The per-frame `camera.rect` WRITE costs the time.** Guarding the write on a whole-pixel move
  removed it on every still frame and changed the animation windows not at all - during an animation
  the guard never compares equal, so it has nothing to skip. The guard is kept on its own smaller
  merit.
  Scope: same device and captures.

- **Rendering the WHOLE screen instead of the letterboxed sub-rect is too expensive to afford** -
  the objection to the fixed-target fix, since it pays `1 / height` the fragments. Measured with
  `GameCameraService.ForceFullScreenViewport`, six captures of 2000 frames: still-frame medians
  18.68, 19.34, 19.86, 19.99, 20.33, 23.94 ms against 19.54, 19.73, 20.66 for the letterboxed
  baseline. About 25% more fragments produced no measurable change - the spread between captures of
  different level sections is larger than the effect. **The game is not fragment-bound here**, and
  the fixed-target fix is therefore close to free rather than a 25% trade.
  Scope: Xiaomi 2209116AG at its native resolution, MSAA 2x, post-processing as shipped, a
  DEVELOPMENT build whose ~20 ms CPU frame hid the GPU. **Does not hold for a release build**: there
  the GPU is fragment-bound at ~93% on the pre-fix path - see "In a RELEASE build the fix costs the
  frame rate" above.

- **The finished backbuffer can be COPIED into a texture and scaled from there** - the version of
  the fix that needed no target texture and no second camera. `resourceData.backBufferColor` is an
  imported `RenderTargetIdentifier` with no `RenderTexture` behind it, so the implicit
  `RTHandle`-to-`Texture` conversion inside `Blitter.BlitTexture` hands
  `MaterialPropertyBlock.SetTexture` a null and render graph aborts the frame:
  `ArgumentNullException: Value cannot be null. Parameter name: value`, 656 frames in 24 seconds,
  each leaving the previous frame on the display. The screen is writable, not readable. Nor can the
  letterbox be pushed into URP's own final blit - `UniversalCameraData.pixelRect` is `internal`.
  Scope: Xiaomi 2209116AG, Vulkan, URP 17 with Render Graph, 2026-09-23.

- **The level frame and the UI need DIFFERENT orientations when the composite presents the frame
  itself.** Both are a RenderTexture drawn onto the screen - the same relationship - so they take the
  same scale-bias, and the two wrong guesses cost a build each: drawing the level frame with an
  identity bias while the UI used `ResolveFlip()` shipped the level upside down, and then inverting
  the bias for the offscreen path (`_flip ^ offscreenCamera`) handed the level frame back the same
  identity, because `_flip` resolves true on this device, while breaking the UI that had been right.
  The menu looked fine throughout, which is what made it read as selective: no level camera, so no
  offscreen path.
  Scope: Xiaomi 2209116AG, Vulkan, `Flip` left at `Auto`, 2026-09-23.

- **THE SCREEN CAN BE REACHED FROM THE OFFSCREEN CAMERA'S OWN FRAME, by importing
  `BuiltinRenderTextureType.CameraTarget`.** It appears to work on a device, where that identity is
  the screen and `Screen.width/height` describe it. In the editor it is the Game view's WINDOW: the
  imported attachment came back 762x481 with the Game view floating and 1920x941 once it was
  maximized, matching the window's pixels each time, while `Screen`, `Display.main.renderingWidth`,
  `UnityStats.screenRes` and `Handles.GetMainGameViewSize` ALL reported the Game view's configured
  1920x1080. So the mismatch cannot be fixed by asking for the size differently - there is no API
  that names the surface that identity resolves to - and declaring the right number would still be
  writing the frame to the editor's window. A second camera with no target texture presents the frame
  instead, which is the arrangement URP is built around.
  Scope: Unity 6000.6.0f1 editor, Vulkan, URP 17 with Render Graph, 2026-09-23. The device path was
  never wrong; only the editor proved the identity is not the screen.

- **`cameraData.targetTexture != null` identifies the level camera.** The Scene view, material
  previews and reflection probes all render into a texture too, so the composite claimed them and
  bound a `Screen`-sized import as the attachment of a 762x481 Scene view: `The dimensions or sample
  count of attachment 0 do not match RenderPass specifications (762 x 481 1AA) vs (1920 x 1080 1AA)`,
  every editor frame. The test has to be `targetTexture == the texture the level camera was given`.
  Scope: Unity 6000.6.0f1 editor, 2026-09-23.

- **`Shader.CreateGPUProgram` at 20.7 ms is part of this.** It is a one-off variant compile;
  pipeline state objects are not keyed on render-target size. Separate problem, separate fix
  (`GraphicsStateCollection` warm-up), not this one.
  Scope: same captures.

- **`BuildCameraJob` at 14.04 ms average is a real per-frame cost.** The job does a handful of
  keyframe lookups; 14 ms across 2 calls is Burst compiling on first run inside the sample.
  Scope: same captures.

## Still open

- **Shrinking costs more than growing beyond the count of sizes.** At quantum 64, growing spans 18
  frames at +0.4 ms each and shrinking 17 frames at +9.5 ms each - near-equal counts of distinct
  sizes, very unequal cost. No explanation measured. Left alone deliberately: the planned fix
  removes the trigger for both directions, so this is only worth chasing if it survives that.

- **The profiler overflows its own buffer on this device**: `Buffered 134250496 bytes while maximum
  allowed value by Profiler.maxUsedMemory is 134217728 bytes`, after which it stops. Frames that
  were recorded are intact, so the numbers above stand, but a long capture is not a complete one.

## What is in the tree because of this

- `GameCameraService` keeps the camera permanently full-screen, renders the level into a texture of
  its own and runs a second camera that draws nothing, whose only job is to give
  `OverlayUICompositeFeature` a frame whose colour target is the screen; `LetterboxState` carries the
  rect to the two places that need it. The quantum that measured the table above is gone -
  it stretched the picture by up to half a quantum and stepped visibly at 16 - and reproducing any of
  those runs now means reverting to `camera.rect`.
- `Profile.ReportCameraAspect` and the `BH.Camera.AspectMove` marker plus the `BH.Camera.Aspect`
  counter. Keyed on the AUTHORED aspect rather than on the pixel rect, deliberately: the rect no
  longer moves, so `RectGrow`/`RectShrink` would report nothing, and the same marker groups a capture
  from before the fix and one from after.
- `Profile.ReportCameraRect` and the `BH.Camera.RectGrow` / `RectShrink` / `RectWidth` /
  `RectHeight` / `RectAreaDelta` counters, which should now read no movement at all, forever - which
  is exactly the property worth checking in a capture rather than assuming.
