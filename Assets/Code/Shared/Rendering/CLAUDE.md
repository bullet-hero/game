# CLAUDE.md — Assets/Code/Shared/Rendering

Read `Assets/Code/Shared/CLAUDE.md` first — it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local.


## `Rendering/`

The one URP-facing folder in this assembly (and the reason `Shared.asmdef` references URP at all).

- **`OverlayUICompositeFeature`** + **`OverlayUIComposite.shader`** — a `ScriptableRendererFeature`
  wired into `Assets/Settings/Graphics/Renderer.asset` that draws the UI Toolkit panel's render texture
  over the finished frame, at `RenderPassEvent.AfterRendering` (URP records that event's custom passes
  after the final blit, so `activeColorTexture` is the backbuffer and the UI is not itself bloomed or
  tone-mapped). **This is what makes UI Toolkit clipping work in this project** — read the file's header
  before touching any of it: UI Toolkit's rendering is broken in the presence of URP post-processing
  (Bloom most sharply), *both* ways of drawing a screen-space overlay panel fail, and the header
  enumerates all five state-restoring fixes that were measured and rejected before the UI was given its
  own target. Two knobs exist because their correct value is not derivable: `Premultiplied Alpha` (a
  dark halo around text means the other pass) and `Flip` (`Auto` follows
  `SystemInfo.graphicsUVStartsAtTop` — a render texture and the screen disagree on which way up they
  are, and which of them is flipped depends on the graphics API, so a constant would mirror the UI on
  half the platforms).
- **The pass sets its own viewport, and paints the letterbox bars before the UI.** Running after the
  final blit means inheriting that blit's viewport — `camera.pixelRect` — so on any letterboxed screen
  (`Services.Game`'s `GameCameraService` writes `camera.rect` every frame) render graph merged the two
  passes and squeezed the UI into the frame while the panel's layout and hit-testing stayed
  full-screen. The pass now sets the viewport back to the whole attachment. The bars are painted in the
  same pass because nothing else clears them: URP imports the backbuffer with `clearOnFirstUse` off and
  a camera's own clear honours its viewport, so on a tile-based mobile GPU the region outside the frame
  is never resolved and flickers with old frames — reported from a phone, invisible on PC. See
  **`LetterboxRects`** for the decomposition and its tests.
- **`OverlayUICompositeFeature.Current`** — the static holding that render texture, and the only state
  shared between the feature and `Services.Root`'s `OverlayUIPanelService` (which owns the texture's
  lifetime). Read in `AddRenderPasses`, and deliberately allowed to be null there: the pass is enqueued
  anyway so the bars are still painted on the one frame the panel's texture is being rebuilt. A static
  rather than injection because a `ScriptableRendererFeature` is an asset the pipeline instantiates and
  takes part in no container; it holds no URP types on purpose, so the owning service does not need URP
  references to reach it.

- **`OverlayUIOwnershipFeature`** — one line, and **a MEASURING TOOL rather than part of how this
  project renders its UI**: it takes overlay UI away from URP and hands it back to the engine. The
  shipping path is the offscreen panel above. It is kept because it is the only way to reach the
  SECOND of the two Unity defects this project ran into (with URP drawing the overlay, UI Toolkit's
  stencil clipping fails whenever the camera needs an intermediate texture, i.e. whenever
  post-processing is on — measured as independent of Forward vs Forward+ and of `UIDocument` vs
  `PanelRenderer`), and reaching a defect is what a bug report needs. Do not wire it into the
  shipping renderer.
