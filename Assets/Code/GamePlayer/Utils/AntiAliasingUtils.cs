using BH.Shared.Logging;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BH.GamePlayer.Utils
{
    // Same contract as RenderScaleUtils: these write to the live (shared) UniversalRenderPipelineAsset, so
    // every caller pairs a set with a restore. MSAA lives on the asset: URP has no per-camera sample count.

    /// <summary> Reads and writes the active render pipeline's MSAA sample count and HDR switch.
    /// Every method is a no-op returning false when the active pipeline is not URP, so callers need
    /// no guard. </summary>
    public static class AntiAliasingUtils
    {
        /// <summary> Samples per pixel the pipeline currently resolves with; 1 means no
        /// multisampling. </summary>
        public static bool TryGetMsaaSampleCount(out int sampleCount)
        {
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset asset)
            {
                sampleCount = asset.msaaSampleCount;
                return true;
            }

            sampleCount = 1;
            return false;
        }

        /// <summary> Writes the sample count. URP stores it as a MsaaQuality enum, so anything other
        /// than 1/2/4/8 would land as an undeclared value - hence the snap rather than a clamp. </summary>
        public static bool TrySetMsaaSampleCount(int sampleCount)
        {
            if (GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset asset)
            {
                BHLogger.LogWarning("Active render pipeline is not URP, MSAA left untouched",
                    null, nameof(AntiAliasingUtils));
                return false;
            }

            asset.msaaSampleCount = SnapSampleCount(sampleCount);
            return true;
        }

        /// <summary> Whether the pipeline currently renders into an HDR target. </summary>
        public static bool TryGetHdr(out bool hdr)
        {
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset asset)
            {
                hdr = asset.supportsHDR;
                return true;
            }

            hdr = false;
            return false;
        }

        /// <summary> Writes the HDR switch. </summary>
        public static bool TrySetHdr(bool hdr)
        {
            if (GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset asset)
            {
                BHLogger.LogWarning("Active render pipeline is not URP, HDR left untouched",
                    null, nameof(AntiAliasingUtils));
                return false;
            }

            asset.supportsHDR = hdr;
            return true;
        }

        /// <summary> Nearest legal sample count at or below the requested one, never below 1. </summary>
        public static int SnapSampleCount(int sampleCount)
        {
            if (sampleCount >= 8) return 8;
            if (sampleCount >= 4) return 4;
            if (sampleCount >= 2) return 2;
            return 1;
        }
    }
}
