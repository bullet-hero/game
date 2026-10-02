using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace BH.GamePlayer.Utils
{
    // HERE RATHER THAN BESIDE ITS ONE CALLER because it needs URP and that caller does not have it:
    // Services.GameEditor's video export builds a second camera that must render exactly what the
    // game camera would, and the half of that which lives in UniversalAdditionalCameraData is URP
    // API. This layer already references URP (AntiAliasingUtils beside it), so the copy lives here.

    /// <summary> Makes a camera render like another one, as far as URP is concerned. </summary>
    public static class ExportCameraUtils
    {
        /// <summary> Copies the main camera's volume mask and anti-aliasing method onto
        /// <paramref name="export"/>, and switches its post-processing on or off. </summary>
        public static void CopyUrpSettings(Camera export, Camera main, bool postProcessing)
        {
            var data = export.GetUniversalAdditionalCameraData();
            var mainData = main != null ? main.GetUniversalAdditionalCameraData() : null;
            if (mainData != null)
            {
                data.volumeLayerMask = mainData.volumeLayerMask;
                data.antialiasing = mainData.antialiasing;
                data.antialiasingQuality = mainData.antialiasingQuality;
            }

            data.volumeTrigger = export.transform;
            data.renderPostProcessing = postProcessing;
        }

        /// <summary> The sample count the pipeline resolves with, 1 outside URP. </summary>
        public static int MsaaSamples() =>
            AntiAliasingUtils.TryGetMsaaSampleCount(out var samples) && samples > 1 ? samples : 1;
    }
}
