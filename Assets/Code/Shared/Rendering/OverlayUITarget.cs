using UnityEngine;

namespace BH.Shared.Rendering
{
    // The one piece of shared state between the service that owns the UI render texture
    // (`Services.Root`'s `OverlayUIPanelService`) and the renderer feature that composites it
    // (`OverlayUICompositeFeature`). A static is not a shortcut here: a `ScriptableRendererFeature` is
    // an asset instantiated by the render pipeline, so it takes part in no container and nothing can
    // inject anything into it.
    //
    // It lives in its own file, holding no URP types, deliberately: a plain `RenderTexture` reference
    // keeps this reachable from assemblies that do not reference the render pipeline - which is what
    // lets the owning service stay in `Services.Root` without pulling URP into it.

    /// <summary> The render texture the UI Toolkit panel draws into, or null when there is none. </summary>
    public static class OverlayUITarget
    {
        public static RenderTexture Current { get; set; }
    }
}
