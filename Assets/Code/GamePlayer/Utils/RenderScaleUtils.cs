using BH.Shared.Logging;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BH.GamePlayer.Utils
{
    // Writes go to the live UniversalRenderPipelineAsset instance, which is a shared project asset.
    // In a player build that is harmless (the asset is a runtime-only copy), but in the Editor the
    // change survives exiting Play mode until the next domain reload - which is why every caller
    // must pair TrySet with a restore, and why LevelPlayerSettings owns the authored value instead
    // of the asset itself. Nothing here marks the asset dirty, so the change never reaches disk.

    /// <summary> Reads and writes the active render pipeline's render scale. Both methods are a
    /// no-op returning false when the active pipeline is not URP, so callers need no guard. </summary>
    public static class RenderScaleUtils
    {
        /// <summary> Current render scale of the active URP asset, 1 when there is none. </summary>
        public static bool TryGet(out float renderScale)
        {
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset asset)
            {
                renderScale = asset.renderScale;
                return true;
            }

            renderScale = 1f;
            return false;
        }

        /// <summary> Writes the render scale, clamped into the range URP itself accepts. </summary>
        public static bool TrySet(float renderScale)
        {
            if (GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset asset)
            {
                BHLogger.LogWarning("Active render pipeline is not URP, render scale left untouched",
                    null, nameof(RenderScaleUtils));
                return false;
            }

            asset.renderScale = Mathf.Clamp(renderScale,
                LevelPlayerSettings.MinRenderScale, LevelPlayerSettings.MaxRenderScale);
            return true;
        }
    }
}
