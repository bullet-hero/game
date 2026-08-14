using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BH.Shared.Rendering
{
    // Takes overlay UI rendering away from URP and gives it back to the engine, which is what makes
    // UI Toolkit's clipping work at all in this project.
    //
    // UI Toolkit clips a ScrollView - and every popup built out of one, i.e. every dropdown menu -
    // with a STENCIL mask whenever it cannot use a scissor rect. Drawn from inside URP's own
    // `DrawScreenSpaceUIPass`, those masks do not work: the symptom is content that is laid out,
    // hit-testable and positioned correctly but either invisible or never clipped. Moving off
    // Renderer2D is what exposed it, because the two renderers hand that pass different targets -
    // Renderer2D passes `backBufferDepth` (imported with `clearOnFirstUse`), UniversalRenderer passes
    // the intermediate `_CameraDepthAttachment`, and it only does so when the camera needs an
    // intermediate texture, which `PostProcessingProvider` mirrors onto `renderPostProcessing`. Hence
    // the bug looked random: the main menu was fine (no level, post-processing off), Game and Editor
    // were not, and entering the editor once left every later dropdown broken.
    //
    // Two fixes were tried against that pass and both failed, which is why this one does not touch it:
    // clearing the depth-stencil it binds (verified as executing, on the very texture URP chose) and
    // matching the intermediate depth format to the backbuffer's (verified as `D32_SFloat_S8_UInt`
    // with stencil bits on both). Neither restored the masks, so the pass itself is where the masks
    // die, not the state it is given.
    //
    // With `rendersUIOverlay` off, URP records no UI pass and the engine draws the panels after the
    // pipeline, straight into the backbuffer with the backbuffer's own depth-stencil - the exact
    // configuration that already worked on Renderer2D and in the menu. It is renderer-independent,
    // which every UI-side workaround was not: the previous approach (clearing `UsageHints
    // .GroupTransform` off every ScrollView and re-sweeping popups one frame after each click) could
    // never be complete, since the hint is re-applied by controls this project does not own and a
    // rounded corner picks the stencil path regardless of any hint.
    //
    // WARNING - HDR OUTPUT. `rendersUIOverlay` is also how URP knows to composite UI for an HDR
    // display: with it off, `DrawScreenSpaceUIPass.RenderOffscreen` never runs, so UI would be drawn
    // as plain SDR over an HDR frame instead of being tone-mapped into it. That is safe today only
    // because HDR is off project-wide (`UniversalRP.asset`, `m_SupportsHDR: 0`). **If HDR output is
    // ever enabled, this feature has to be revisited** - the flag would need to stay on for HDR
    // cameras, and UI Toolkit's stencil clipping would need solving inside URP's pass after all.
    //
    // The flag is set from AddRenderPasses, per frame, on purpose: URP writes it while building the
    // pipeline, so a value set once at boot or in Create is liable to be overwritten by a pipeline
    // rebuild (quality change, pipeline asset reload, entering/leaving Play mode). Re-asserting it
    // costs one bool store per camera per frame and cannot fall out of sync.

    /// <summary>
    /// Makes the engine, rather than URP, draw screen-space overlay UI - see the note above for why UI
    /// Toolkit's stencil clipping depends on it, and for the HDR-output caveat.
    /// </summary>
    public class OverlayUIOwnershipFeature : ScriptableRendererFeature
    {
        public override void Create() { }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
            => SupportedRenderingFeatures.active.rendersUIOverlay = false;
    }
}
