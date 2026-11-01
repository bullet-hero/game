# AGENTS.md - `Assets/Code/Shared/Rendering`

Read `Assets/Code/Shared/AGENTS.md` first - it carries the mental model, the folder index and the
layer-wide conventions. This file is folder-local. The full statement of everything below is
`Docs/Issues/UI_OVERLAY_HISTORY.md`, "The composite pass at `AfterRendering`" and "What the feature
itself carries".

## Mental model

The one URP-facing folder in this assembly (and the reason `Shared.asmdef` references URP).
`OverlayUICompositeFeature` + `OverlayUIComposite.shader`, wired into
`Assets/Settings/Graphics/Renderer.asset`, build the finished frame at `RenderPassEvent.AfterRendering`
in ONE pass, three layers: the level's own render texture (`LevelFrame`, rendered stretched by a
full-screen camera) drawn back into `LetterboxState.Viewport`, the letterbox bars around it, and the
UI Toolkit panel's render texture over both. **This is what makes UI Toolkit clipping work here** -
UI Toolkit's rendering is broken under URP post-processing (Bloom most sharply) and both ways of
drawing a screen-space overlay panel fail; read the history before touching any of it.

## Invariants

- **The letterbox is applied here, never by `camera.rect`** - a performance decision: a moving rect
  reallocates URP's attachments every frame (30-45 ms on Android against 20;
  `Docs/Issues/CAMERA_LETTERBOX_HISTORY.md`).
- **A second camera presents the frame; do not optimize it away.** The camera holding a target texture
  cannot reach the screen; the pass skips the camera rendering INTO `LevelFrame` and composites on the
  one with no target. Importing `BuiltinRenderTextureType.CameraTarget` by hand is wrong in the editor
  (it is the Game view's window).
- **The pass sets its own viewport** (it inherits the final blit's `camera.pixelRect` otherwise and
  squeezes the UI) **and paints the bars before the UI** (nothing else clears them; a tile-based mobile
  GPU flickers old frames there). `LetterboxRects` is the decomposition and its tests.
- **Two knobs are not derivable**: `Premultiplied Alpha` (dark halo around text = the other pass) and
  `Flip` (`Auto` follows `SystemInfo.graphicsUVStartsAtTop`; a constant mirrors half the platforms).
- **`LetterboxState`** - written once per frame by `GameCameraService`, read here and by
  `Services.Shared`'s `ControlInputMath`; `CameraMath.CalculateCameraTargetRect` stays the single
  derivation.
- **`OverlayUICompositeFeature.Current`** - a static (a renderer feature is in no container), owned by
  `Services.Root`'s `OverlayUIPanelService`, holding no URP types, and allowed to be null in
  `AddRenderPasses`: the pass still runs so the bars are painted while the panel's texture rebuilds.
- **`OverlayUIOwnershipFeature` is a MEASURING TOOL** - the only way to reach the engine-drawn defect
  for a Unity bug report. Never wire it into the shipping renderer.

## Docs

- `Docs/Issues/UI_OVERLAY_HISTORY.md` - the two Unity defects, the five rejected state-restoring
  fixes, what owning the target costs, and every decision in this pass.
- `Docs/Issues/CAMERA_LETTERBOX_HISTORY.md` - why the letterbox left the camera, and what the second
  camera costs.
