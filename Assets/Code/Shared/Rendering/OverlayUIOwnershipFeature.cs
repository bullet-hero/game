using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BH.Shared.Rendering
{
    // Takes overlay UI away from URP and hands it back to the engine. One line, and it is a MEASURING
    // TOOL rather than part of how this project renders its UI - the shipping path is the offscreen panel
    // (`Services.Root`'s `OverlayUIPanelService` + `OverlayUICompositeFeature`).
    //
    // It is kept because it is the only way to reach the second of the two Unity defects this project
    // ran into, and reaching it is what a bug report needs:
    //
    // - With URP drawing the overlay (the default), UI Toolkit's stencil clipping fails whenever the
    //   camera needs an intermediate texture, i.e. whenever post-processing is on. Measured as
    //   independent of everything on our side: Forward and Forward+, `UIDocument` and `PanelRenderer`.
    // - With this flag off - the engine drawing the overlay instead - clipping works, and Bloom then
    //   draws the whole UI scaled into a corner by exactly its `Downscale` factor (Half → 1/2 per axis,
    //   Quarter → 1/4). The cause is visible in URP's own code: when UberPost resolves straight to the
    //   backbuffer, no pass restores the viewport after Bloom's mip chain, and `FinalBlitPass` /
    //   `FinalPostProcessPass` are the only ones that call `SetViewport`. Enabling FXAA adds the latter
    //   and the symptom disappears, which is how the mechanism was identified.
    //
    // Using it: only meaningful while the panel is NOT offscreen, i.e. with the offscreen path disabled -
    // a panel with a target texture is not an overlay panel at all and this flag changes nothing for it.
    //
    // Two properties of the flag itself, both easy to be fooled by:
    //
    // - It is global and sticky. Disabling this feature does not restore it; URP writes it while building
    //   the pipeline, so it returns to true only after a pipeline rebuild (leave Play mode, or touch the
    //   pipeline asset).
    // - With it off, URP cannot composite UI for HDR OUTPUT. Safe only while HDR is off project-wide
    //   (`UniversalRP.asset`, `m_SupportsHDR: 0`).
    //
    // Set from AddRenderPasses, per frame, because a value written once in Create is liable to be
    // overwritten by the pipeline rebuild that follows.

    /// <summary>
    /// Makes the engine, rather than URP, draw screen-space overlay UI. A diagnostic switch - see the
    /// note above for what it is for and what it costs.
    /// </summary>
    public class OverlayUIOwnershipFeature : ScriptableRendererFeature
    {
        public override void Create() { }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
            => SupportedRenderingFeatures.active.rendersUIOverlay = false;
    }
}
