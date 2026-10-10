using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BH.Shared.Rendering
{
    // A diagnostic switch, not the shipping UI path (offscreen panel + `OverlayUICompositeFeature`).
    // Global and sticky, set per frame: a value written in Create is overwritten by the pipeline rebuild.
    // Why it exists and what it costs: Docs/Issues/UI_OVERLAY_HISTORY.md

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
