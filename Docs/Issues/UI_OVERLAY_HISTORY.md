# UI Toolkit overlay under URP

> **Status:** measured, understood and fixed. The shipping path is the offscreen panel composited by
> `OverlayUICompositeFeature`; the alternatives below are kept for their refutations.

UI Toolkit's overlay rendering is broken in the presence of URP post-processing, and both ways of
drawing a screen-space overlay panel fail. The design that follows from it is the next section;
the rest of this file is what was tried. `Assets/Code/Services/Root/CLAUDE.md` keeps a summary.

## The shipping design: the UI renders into its own texture

**The UI is not a screen-space overlay panel**, and that is not a preference. Owning the target
removes the question: the stencil lives in our own texture and no pipeline state decides where the
UI lands. `OverlayUIPanelService` (`Services.Root`, `Services/OverlayUIPanelService.cs`) owns the texture and the panel wiring (including
the screen-to-panel input mapping an offscreen panel needs); `Shared`'s `OverlayUICompositeFeature`
plus `OverlayUIComposite.shader` composite it over the finished frame. Cost: one full-screen RGBA +
depth-stencil target and one composite pass per frame.

- **Constructed and initialized in `RootScope.Awake` before the panel exists**, then registered as an
  instance: the target must be there before the `PanelRenderer` is, or the panel spends its first
  frames rendering into nothing (`Docs/Architecture/COMPOSITION.md`).
- **Three requirements, not choices** (detail under "What owning the target costs"): the texture
  carries a **depth-stencil** buffer (the stencil is what a `ScrollView` clips with), it is exactly
  screen-sized (so the screen-to-panel input mapping stays the identity and text stays crisp), and the
  panel is switched to **clearing** it (`clearColor` is off in `PanelSettings.asset`, correct for an
  overlay panel, but in a texture it would accumulate every past frame). `PanelSettings` is one shared
  asset, so `Dispose` restores every field this service touched.
- **The composite pass owns its viewport and paints the letterbox bars.** It runs at
  `AfterRendering`, which URP records after `FinalBlitPass`, so left alone it would inherit that
  blit's viewport, `camera.pixelRect`. While the letterbox was a `camera.rect` write, render graph
  merged the two and squeezed the UI into the game frame while the panel's layout and hit-testing
  stayed full-screen. Now the camera is permanently full-screen (`GameCameraService.ApplyFullScreenRect`,
  `Docs/Issues/CAMERA_LETTERBOX_HISTORY.md`): the pass sets the whole target as its viewport, and the
  level's frame is `LetterboxState.Viewport` (normalized, written per frame by `GameCameraService`
  from `CameraMath.CalculateCameraTargetRect` for `ScreenLimit`) scaled against that same target. **Camera bounds letterbox the LEVEL, never the UI** - the
  HUD, Settings and the loading screen all span the whole screen, which is also the only shape that
  works while a modal covers a still-running game. The bars are painted by the same pass because
  nothing else clears them: URP imports the backbuffer with `clearOnFirstUse` off, so the region
  outside the frame is never resolved on a tile-based mobile GPU and flickers with old frames.
  `Shared`'s `LetterboxRects` is the decomposition. Detail: "The composite pass at `AfterRendering`".
- **UI clipping is not a UI-layer problem, and no sweep belongs in `Services.Root`.** A
  `Utils/PanelClipFix.cs` once cleared `UsageHints.GroupTransform` off every `ScrollView`, per screen
  and again per popup click; it is deleted along with `Shared`'s `ClearGroupTransform*` helpers. The
  hint was never the cause, and such a pass cannot win: the hint is re-applied by controls this
  project does not own, and a rounded corner picks the stencil path regardless of any hint - which is
  why the same dropdown worked or broke seemingly at random.

## The two defects

1. **URP draws the overlay itself (`DrawScreenSpaceUIPass`): UI Toolkit's STENCIL clipping fails.** A
   `ScrollView` or an open dropdown is laid out, hit-testable and correctly positioned but invisible
   or never clipped. It only happens when the camera needs an intermediate texture, i.e. with
   post-processing on - the menu was fine, Game/Editor were not, and entering the editor once left
   every later dropdown broken. Independent of Forward vs Forward+ and of `UIDocument` vs
   `PanelRenderer`.
2. **The engine draws the overlay (`SupportedRenderingFeatures.active.rendersUIOverlay = false`):
   clipping works, and with Bloom active the whole UI is drawn scaled into a corner of the screen by
   exactly Bloom's `Downscale` factor** (Half gives 1/2 per axis, Quarter 1/4). When UberPost resolves
   straight to the backbuffer no pass restores the viewport after Bloom's mip chain, and
   `FinalBlitPass` / `FinalPostProcessPass` are the only ones that call `SetViewport`. Enabling FXAA
   adds the latter and the symptom disappears - but that buys a blur over crisp geometry and ties UI
   correctness to a quality setting the player can turn off.

Only the offscreen panel puts both out of reach: a panel with a target texture is not an overlay panel,
the engine repaints it into our own texture (own depth-stencil), and no pipeline state decides where
it lands. Cost: one full-screen RGBA target and the composite pass, and URP's HDR-output UI
compositing, which was never reachable anyway (`UniversalCameraData.rendersOffscreenUI` is internal and
only true with an HDR display attached).

## Hypotheses ruled out by measurement - do not re-test these

- **Clearing the depth-stencil that URP binds for the overlay pass fixes the clipping.** The clear
  was verified as executing, on the very texture URP chose; nothing changed.
  Scope: Unity 6000.6.0f1 editor, URP 17 with Render Graph, `DrawScreenSpaceUIPass`.
- **Matching that texture's format to the backbuffer's fixes the clipping.** No change.
  Scope: same.
- **An unsafe render-graph pass binding target and viewport by hand repairs the engine-drawn case.**
  No effect, and it broke other screens, since the graph schedules a pass that samples nothing
  wherever it likes.
  Scope: Bloom on, `rendersUIOverlay = false`, same build.
- **A command buffer on `RenderPipelineManager.endContextRendering` restores the state.** No effect;
  wrong layer.
  Scope: same.
- **Forcing URP's own `FinalBlitPass` (which does restore the viewport) by declaring a pass inside the
  `[AfterRenderingPostProcessing, AfterRendering)` window URP scans for.** No effect.
  Scope: same.

- **Migrating `UIDocument` to `PanelRenderer` changes either defect.** A plain overlay panel on
  `PanelRenderer` clips exactly as badly (and takes other elements down with it), URP-drawn or
  engine-drawn; the component's own bug is unrelated to how the panel is rendered.
  Scope: Unity 6000.6, both defects above.

## What owning the target costs

- **USS `backdrop-filter` cannot work.** `UIR.BackdropFilterHelper.CaptureBackdrop` samples the panel's
  OWN render target, which is our texture; the game is composited under it afterwards and is never in
  it. Tried on the pause window over a running level and the level screen's hero panel over the menu
  arena, with translucent grounds: nothing usable, both reverted, nothing in the UI carries one.
  `filter` is unaffected (it works on an element's own content). Scope: Unity 6.6.
- **Three requirements of the texture, not choices.** A depth-stencil buffer (a colour-only target
  reproduces defect 1 inside it); exactly screen size (panel space == screen space, any scaling costs
  text crispness); and `clearColor` ON, because `PanelSettings.asset` ships it off (right for an overlay
  panel) and previous frames' UI would accumulate. `OverlayUIPanelService.Dispose` restores every
  `PanelSettings` field it touched, since the asset is shared and the writes outlive a Play session.

## `OverlayUIOwnershipFeature` is a measuring tool

It sets the `rendersUIOverlay = false` flag and is the only way to reach defect 2, which is what a
Unity bug report needs. It is meaningful only while the panel is NOT offscreen. The flag is global and
sticky: disabling the feature does not restore it, it returns to true after a pipeline rebuild (leave
Play mode, or touch the pipeline asset). With it off URP cannot composite UI for HDR output, so it is
safe only while HDR is off project-wide (`UniversalRP.asset`, `m_SupportsHDR: 0`). It is set per frame
from `AddRenderPasses` because a value written once in `Create` is liable to be overwritten by the
pipeline rebuild that follows. Never wire it into the shipping renderer.

## The composite pass at `AfterRendering`

- **The pass owns its viewport.** URP records `AfterRendering` AFTER `FinalBlitPass`, so the attachment
  is the backbuffer at full `Screen` size but the viewport is still the final blit's,
  `cameraData.pixelRect`. With the game camera letterboxing, render graph merged the two passes into
  one native pass and the UI was squeezed into the letterbox while the panel's layout and hit-testing
  stayed full-screen. URP does the same reset itself for the one case it handles (`FinalBlitPass`'
  `useFullScreenViewport`, reachable only with an HDR display).
- **The bars are painted in the same pass**, strictly before the UI: the UI is transparent over them
  and must blend against a colour that exists. URP applies the same remedy to itself
  (`OffscreenUICoverPrepass`, a full-screen-viewport black blit). On a desktop the unpainted bars read
  as stable black; on a tile-based mobile GPU the tiles outside the viewport are never resolved and
  the bars flicker with old frames.
- **Both rects are measured against the same target.** `camera.pixelRect` is not a snapshot: its
  getter multiplies the normalized `camera.rect` by `Screen.width/height` as they are right now, while
  the render-graph target info describes the backbuffer this frame was set up against. A window resized
  between the two states the frame in new pixels and the target in old ones, the bars come out as the
  difference of rects that never described one surface, and they get painted over pixels the camera
  really drew. Nothing repaints them (`clearOnFirstUse` is off), so one wrong frame survives - a fast
  drag of a window corner produces it. The normalized `LetterboxState.Viewport` is dimensionless and
  cannot disagree with its target; the remaining disagreement with URP's rounding is sub-pixel and is
  absorbed by `LetterboxRects.MinBarSize`.
- **Four bars, not two.** `CameraMath.CalculateCameraTargetRect` only produces two, but the four-rect
  decomposition costs nothing and stays correct for an off-centre rect.
- **Hiding the UI is a compositing decision** (`OverlayUICompositeFeature.Suppressed`). Every
  alternative - `display:none` on the root, disabling the `PanelRenderer`, clearing `targetTexture` -
  costs a layout pass, focus, scroll offsets or (for `targetTexture`) every element the panel holds,
  and the editor's preview is pressed and released within a second. Skipping one blit costs nothing
  and keeps the tree laid out and focused. The bars stay painted: they are part of how the frame is
  presented.
- **The bars are drawn one viewport at a time rather than masked in the shader**: the geometry is the
  mask, nothing resolves the platform's UV origin twice, and each draw touches only the pixels it fills.
- **The flip rides in the blit's scale-bias**, not in the shader: `Blitter` multiplies the sampled
  coordinate by it, so a negative Y scale with a bias of 1 is all of it. One orientation serves both
  layers (UI and level frame); drawing the level frame with an identity bias while the UI used the
  flip shipped it upside down.

### What the feature itself carries

Split out of `Assets/Code/Shared/Rendering/CLAUDE.md`, which keeps the summary and links here.

- **Where it is wired.** `OverlayUICompositeFeature` + `OverlayUIComposite.shader` are a
  `ScriptableRendererFeature` in `Assets/Settings/Graphics/Renderer.asset`, and the reason
  `Shared.asmdef` references URP at all. At `RenderPassEvent.AfterRendering` URP records the custom
  passes after the final blit, so `activeColorTexture` is the backbuffer and the UI is not itself
  bloomed or tone-mapped. The five state-restoring fixes in "Hypotheses ruled out" are what was
  measured and rejected before the UI was given its own target.
- **Two knobs exist because their correct value is not derivable.** `Premultiplied Alpha` - a dark
  halo around text means the other pass. `Flip` - `Auto` follows `SystemInfo.graphicsUVStartsAtTop`:
  a render texture and the screen disagree on which way up they are, and which of them is flipped
  depends on the graphics API, so a constant would mirror the UI on half the platforms.
- **The letterbox is applied here, not by the camera - a performance decision, not a rendering one.**
  URP sizes every intermediate target from `cameraData.scaledWidth`, which follows `camera.rect`, so an
  aspect animation written into the rect reallocated the colour, depth and MSAA attachments every
  frame: 30-45 ms a frame on Android against 20 for the same letterbox standing still
  (`Docs/Issues/CAMERA_LETTERBOX_HISTORY.md`, including the three hypotheses it refuted). So the camera
  is permanently full-screen at a constant pixel size and renders the level **stretched** across a
  render texture of its own (`OverlayUICompositeFeature.LevelFrame`, owned by `GameCameraService`);
  this pass draws that texture back into `LetterboxState.Viewport` - which undoes the stretch exactly -
  then paints the bars around it and the UI over both. Three layers, one pass, every pixel of the
  target rewritten.
- **The frame is presented by a SECOND camera, and that is not an optimization to remove.** A camera
  holding a target texture never touches the screen, so on ITS frame nothing in the render graph can:
  `activeColorTexture` and `backBufferColor` both resolve to the texture. `GameCameraService` runs a
  second camera - no layers, no clear, no post-processing - straight after the level's, and this pass
  composites on that one, where the colour target is the screen. Importing
  `BuiltinRenderTextureType.CameraTarget` by hand instead looks right on a device and is wrong: in the
  editor that identity is the Game view's WINDOW, not the surface the game renders at. The pass reads
  `LevelFrame` to tell the two cameras apart - the one rendering INTO it is skipped entirely, the one
  with no target texture presents it.
- **`LetterboxState`** is the normalized rect the level occupies, full-screen by default, written once
  per frame by `GameCameraService` and read by two places that share no other assembly: this feature
  and `Services.Shared`'s `ControlInputMath`, which maps a pointer into the level and would otherwise
  be off by the bar size. `CameraMath.CalculateCameraTargetRect` stays the single derivation; this only
  carries the result.
- **`OverlayUICompositeFeature.Current`** is the static holding the UI render texture, the only state
  shared between the feature and `Services.Root`'s `OverlayUIPanelService` (which owns the texture's
  lifetime). Read in `AddRenderPasses`, and deliberately allowed to be null there: the pass is enqueued
  anyway so the bars are still painted on the one frame the panel's texture is being rebuilt. A static
  rather than injection because a `ScriptableRendererFeature` is an asset the pipeline instantiates and
  takes part in no container; it holds no URP types on purpose, so the owning service needs no URP
  references to reach it.
- **`OverlayUIOwnershipFeature`** is one line - it takes overlay UI away from URP and hands it back to
  the engine - and is kept only as the measuring tool above, never as part of how the UI renders.
