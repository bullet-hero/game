# Camera fixed target

## Goal

The level renders into a render target whose size never changes, and the letterbox becomes a scaled
blit at composite time instead of a camera viewport - so an aspect animation stops reallocating URP's
intermediate targets and stops costing 30 to 45 ms per frame on Android.

## Context

`Docs/Issues/CAMERA_LETTERBOX_HISTORY.md` is the measurement this plan exists to act on. Read its
first two sections before starting; the short version:

- The cost is the viewport's pixel size differing from the previous frame's. A standing letterbox is
  free at any bar size, and the `camera.rect` write itself is free.
- URP sizes every intermediate from `cameraData.scaledWidth/scaledHeight`, which follow
  `camera.rect` **even when `camera.targetTexture` is assigned** -
  `UniversalRenderPipelineCore.CreateRenderTextureDescriptor` overwrites the texture descriptor's
  width and height. A constant descriptor therefore requires a constant viewport; assigning a target
  texture alone does not achieve it.
- Rendering the whole screen rather than the letterboxed sub-rect was measured and costs nothing
  here - the game is not fragment-bound on this device. That was the main objection and it is gone.

**The shape.** `camera.rect` stays `(0, 0, 1, 1)` forever and the camera renders into a persistent
render texture the size of the screen. Because the viewport is the whole texture and the aspect is
still the authored one, the level is rendered stretched across that texture. The composite pass then
draws the texture into the letterbox rect of the backbuffer, which undoes the stretch exactly, and
paints the bars around it as it already does.

Three properties follow, and they are why this shape rather than the alternatives:

- The descriptor is constant, so nothing reallocates in either direction and the bars move
  pixel-smoothly - no quantum, no stepping, no aspect distortion.
- Post-processing sees exactly the authored frame, so bloom does not leak across the bar edge and the
  vignette stays framed to the level rather than to the screen.
- The image improves: a full-resolution render scaled down into a smaller rect is supersampled on the
  letterboxed axis.

**The alternative that was rejected**, recorded so it is not re-proposed: keep the camera on the
backbuffer, widen its projection by `1 / height` and let the bars cover the surplus. No texture and
no blit, but post-processing then operates on the whole screen - bloom leaks from hidden world into
the visible frame and the vignette is framed to the screen. Cheaper and visually wrong.

**What must not break.** `OverlayUICompositeFeature` carries a long record of failed alternatives in
its own header - read it before touching the pass. In particular the pass must keep running at
`RenderPassEvent.AfterRendering`, must keep resetting the viewport to the whole attachment, and must
keep drawing the UI strictly after the bars, because the UI is transparent and needs a colour to
blend against. `EditorPreviewModeService` sets and clears `Suppressed`; that contract is unchanged.

Input mapping goes through `CameraMath.ScreenToLocalViewport2D(camera, panelSettings, position,
viewport)`, which takes the viewport rect explicitly. Once `camera.rect` is full-screen, the rect a
caller must pass is the letterbox rect, not `camera.rect` - this is the one place where a missed
update is silent and shows up as the avatar drifting from the pointer.

## Files

Modified:

- `Assets/Code/Services/Game/Services/GameCameraService.cs`
- `Assets/Code/Shared/Profiling/Profile.cs` (step 0, done)
- `Assets/Code/Shared/Rendering/OverlayUICompositeFeature.cs`
- `Assets/Code/Shared/Rendering/OverlayUIComposite.shader`
- `Assets/Code/Core/Utils/CameraMath.cs`
- `Assets/Code/Shared/Rendering/CLAUDE.md`
- `Docs/Issues/CAMERA_LETTERBOX_HISTORY.md` (status line only, at the end)
- `CHANGELOG.md`

Created:

- `Assets/Code/Services/Game/Services/LevelFrameTargetService.cs`
- `Assets/Code/Services/Game/Tests/LevelFrameTargetTests.cs`

No new assembly is needed: every file lands in an assembly that already exists. If that turns out to
be wrong, stop and ask - rule 5.

The Game scope is `Assets/Code/Services/Game/GameScope.cs`, not `.../Game/Services/GameScope.cs`.

## Steps

### 0. The instrument has to survive the fix — done 2026-09-23

`BH.Camera.RectGrow` / `RectShrink` fire when the viewport's PIXEL SIZE moves, and step 3 stops the
viewport from ever moving - so the markers this plan's Verification section named would report
nothing at all once the fix landed, and they also cannot say whether a capture contained an aspect
animation in the first place.

`Profile.ReportCameraAspect`, called from `GameCameraService.Tick` with the authored aspect, fires
`BH.Camera.AspectMove` and writes the `BH.Camera.Aspect` counter instead. It keys on the content
rather than on the implementation, so the same marker groups a before capture and an after one.
**Every grouping below is by `BH.Camera.AspectMove`.**

### 1. Prove the descriptor goes constant, before building anything on the assumption

In `GameCameraService`, temporarily force `camera.rect` to `(0, 0, 1, 1)` -
`ForceFullScreenViewport`, which already exists. The picture will be wrong: the level is stretched
across the screen and no bars are drawn. That is expected; this step measures, it does not ship.

**The probe deliberately does NOT assign a target texture**, although an earlier draft of this step
said to. Two reasons. The claim being tested is that a CONSTANT VIEWPORT makes the descriptor
constant, and forcing the rect tests exactly that; the texture's own role - that assigning it does
not keep the descriptor constant on its own - is settled from URP's source
(`CreateRenderTextureDescriptor` overwrites the descriptor's width and height with
`cameraData.scaledWidth/scaledHeight`) and needs no capture. And assigning it here would move
`resourceData.activeColorTexture` off the backbuffer, so the UI composite would draw into the level
texture and the screen would show nothing at all - a build nobody can navigate to the level being
measured.

Capture a level section containing an aspect animation on the device, group its frames by
`BH.Camera.AspectMove`, and confirm `Inl_NRPRGComp_ExecuteInitializeResources` sits at its
still-frame value (about 0.03 ms) on the frames the aspect moves, instead of 0.3-0.5 ms, and that
their frame time is indistinguishable from a still frame's.

A weaker version of this was already read off the `ForceFullScreenViewport` captures of 2026-09-23:
frames with `initres` above 0.15 ms fell from 1.1-2.2% of a capture to 0.1-0.3%, and frames waiting
over 5 ms on present from 28-93 per capture to 0-18. That is suggestive and not conclusive, because
those captures predate `AspectMove` and therefore cannot prove they contained an animation at all -
which is what this step exists to close.

**If it does not, stop and report.** The whole plan rests on the descriptor following the viewport
rather than the texture, and this is the cheapest place to find out otherwise.

**Done 2026-09-23, and it passed with room.** Two captures of 2000 frames with a forced full-screen
viewport, grouped by `BH.Camera.AspectMove` - which fired on 32 and 135 frames while
`RectGrow`/`RectShrink` fired on none, so the aspect really was animating and the viewport really
did hold still:

| capture | aspect moving | still |
|---|---|---|
| `02-30-43` | n=32, 18.95 ms / 0.00 / 0.025 | n=1968, 19.66 ms / 0.00 / 0.025 |
| `02-32-32` | n=135, 19.01 ms / 0.00 / 0.025 | n=1865, 20.04 ms / 0.00 / 0.025 |

(frame time / `Gfx.WaitForPresentOnGfxThread` / `Inl_NRPRGComp_ExecuteInitializeResources`, medians.)

A frame that animates the aspect is now marginally CHEAPER than one that does not, and 1 of 167
moving frames crossed 25 ms against 63-79% of them before. The cause is confirmed and removing the
descriptor churn removes all of it.

### 2. `LetterboxState` - the rect, in one place both layers can read

New file `Assets/Code/Shared/Rendering/LetterboxState.cs`, beside `LetterboxRects`. A static holding
the normalized viewport the level is meant to occupy, defaulting to the whole screen. Same idiom as
`OverlayUICompositeFeature.Current` and `.Suppressed`, and in `Shared` because three assemblies that
do not see each other need the same answer: the renderer feature, the input path, and the camera
service that decides it.

Nothing else may compute it. `CameraMath.CalculateCameraTargetRect` stays the single derivation and
`GameCameraService` stays its single caller; this only carries the result.

### 3. `GameCameraService` stops letterboxing

- `camera.rect` becomes `(0, 0, 1, 1)` and is written once rather than per frame. The authored aspect
  still goes to `camera.aspect`, so URP now renders the level stretched across the whole screen -
  that is what step 4 undoes.
- `Tick` writes `LetterboxState.Viewport = CameraMath.CalculateCameraTargetRect(aspect)`; `Dispose`
  resets it, or every screen after this one is letterboxed by a level that is gone.
- Delete `RectQuantum`, `QuantizeSize`, `ForceFullScreenViewport` and `CameraRectQuantizeTests`.
  They were the measurement; the measurement is in the history. Keep `ReportCameraRect` - it still
  answers "did the viewport move", which after this should be never, and that is worth being able to
  check.

### 4. The composite scales the frame back down

**The first attempt failed on device and the reason is load-bearing.** It kept the camera on the
screen and copied the finished backbuffer into a texture to scale. `resourceData.backBufferColor` is
an imported `RenderTargetIdentifier` with no `RenderTexture` behind it, so `Blitter.BlitTexture`'s
implicit `RTHandle` to `Texture` conversion yields null and the graph throws `ArgumentNullException`
in `MaterialPropertyBlock.SetTexture` - 656 aborted frames in 24 seconds, each leaving the previous
frame on the display, which is what "it repeats 10-20 frames" looked like. **The screen can be
written to and cannot be read from.** Nor can the letterbox be pushed into URP's own final blit:
`UniversalCameraData.pixelRect` is `internal`.

So the level camera renders into a texture of its own (step 3) and this pass presents it.

**The second attempt failed in the editor, and that reason is load-bearing too.** It imported the
screen from inside the offscreen camera's own frame -
`renderGraph.ImportBackbuffer(BuiltinRenderTextureType.CameraTarget, info, ...)` with `info` built
from `Screen.width/height` - and it looked correct on the device. In the editor that identity is the
Game view's WINDOW: the attachment came back 762x481 floating and 1920x941 maximized, matching the
window each time, while `Screen`, `Display.main.renderingWidth`, `UnityStats.screenRes` and
`Handles.GetMainGameViewSize` all reported the Game view's configured 1920x1080. No API names that
surface, so the size could not be corrected - and a correct size would still have written the frame
to the editor's window.

So the frame is presented by a SECOND CAMERA, which is the arrangement URP is built around. Step 3's
service runs a camera with no culling mask, no clear and no post-processing at `_camera.depth + 1`;
on that camera `activeColorTexture` is the screen like on every other screen in the game, and nothing
is imported by hand.

`CompositePass` therefore reads `LevelFrame` to tell three cases apart: the camera rendering INTO it
is skipped entirely (bars and UI would land inside the level's own texture), the camera with no
target texture presents it, and everything else - the Scene view, material previews, reflection
probes - keeps the path it always had.

Then, in order: the level texture blitted into `LetterboxState.Viewport` opaquely, the bars, the UI.
Between them they cover every pixel.

The bars' `frame` rect comes from `LetterboxState` rather than from `camera.rect`. The shader gains a
fourth pass, `LevelFrame` - `Blend Off`, sampling `_BlitTexture`.

### 5. Input follows the letterbox, not the camera

`ControlInputMath.ScreenToNormalized(float2, Camera)` and `PixelDeltaToNormalized(float2, Camera)`
read `camera.rect`, which is now always full-screen - so every pointer driver would map to the whole
screen while the level occupies a sub-rect of it. They read `LetterboxState.Viewport` instead.

The pure overloads taking an explicit viewport are unchanged and stay the tested ones.

This is the step whose failure is silent: nothing throws, the avatar simply drifts from the pointer
by the bar size. Verify by hand, in Play mode, on a level whose aspect differs from the screen's.

### 6. Documentation and changelog

- `Assets/Code/Shared/Rendering/CLAUDE.md`: the composite now draws the level frame as well as the UI
  and the bars, and why the level goes through a texture at all - one paragraph pointing at the
  history for the numbers.
- `Docs/Issues/CAMERA_LETTERBOX_HISTORY.md`: change the status line to say the fix shipped and on
  what date, and point at this plan's `_COMPLETED` name.
- `CHANGELOG.md`: one line under `[Unreleased]`, written per the `changelog` skill - it is a number
  that was re-measured, so the line carries the number.

## Verification

- **Pinpoint assemblies**, after step 3 and again after step 5:
  `run_tests(mode="EditMode")` over the assemblies this plan touched, minus `5_extreme`. Report the
  real totals. `Services.Game.Tests` has no `Editor` in `includePlatforms`, so its cases run in
  **PlayMode** - a plain `[Test]` there will silently report `total: 0` in EditMode. Filter by class
  name; an unfiltered PlayMode run over that assembly starts the bot corpus and cannot be aborted.
- **On device, the number this plan exists for**: capture a level section containing an aspect
  animation, group frames by the `BH.Camera.AspectMove` marker, and compare the medians
  against the history's table. Target: moving frames indistinguishable from still frames, and
  `Gfx.WaitForPresentOnGfxThread` at 0.00 in both. Anything above about 22 ms on moving frames means
  the reallocation was not actually removed - check step 1's measurement again rather than tuning.
- **The two things only a device can answer**, checked first because everything else is wasted if
  either fails. **Orientation**: the copy goes backbuffer to texture and back with an identity
  scale-bias both ways, so any platform flip is applied twice and cancels - if the picture is upside
  down, apply `ResolveFlip()` to exactly one of the two blits, not both. **Sampling the backbuffer**:
  `LevelFrameCopyPass` reads `resourceData.backBufferColor` as a texture, which URP's own
  `DrawScreenSpaceUIPass` also does, but a mobile driver refusing it would show as a black or garbage
  level frame with correct bars around it.
- **By hand, in Play mode**, because no test can answer these:
  - a level whose aspect differs from the screen's: bars are solid, correctly placed, and do not
    flicker; the picture inside them is not stretched;
  - an aspect animation: the bars move smoothly, without steps;
  - the pointer lands where it is pressed, near the frame edges most of all;
  - the editor preview enters and leaves without taking the app's UI with it
    (`EditorPreviewModeService` and `Suppressed`);
  - a window resize on desktop, dragged fast by the corner - the texture is reallocated on a
    resolution change and this is where a one-frame disagreement would survive.

## Out of scope

- **The shrink-versus-grow residual.** The history records that shrinking costs more than growing
  beyond the count of distinct sizes, unexplained. This plan removes the trigger for both directions;
  if the residual survives, that is a new investigation, not a step here.
- **Shader and PSO warm-up** via `GraphicsStateCollection`. Separate cause, separate fix.
- **Render scale, dynamic resolution, or rendering the level at anything other than the screen's
  size.** The texture is screen-sized precisely so that it never changes; making it configurable
  reintroduces the problem this plan exists to remove.
- **The profiler's own buffer overflow** on long captures.
- **Anything about how the aspect is authored or animated.** The level format is untouched.
