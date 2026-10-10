# UI Toolkit overlay under URP

> **Status:** measured, understood and fixed. The shipping path is the offscreen panel composited by
> `OverlayUICompositeFeature`; the alternatives below are kept for their refutations.

UI Toolkit's overlay rendering is broken in the presence of URP post-processing, and both ways of
drawing a screen-space overlay panel fail. The design that follows from it is in
`Assets/Code/Services/Root/Services/CLAUDE.md` ("The UI renders into its own texture"); this file is
what was tried.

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
