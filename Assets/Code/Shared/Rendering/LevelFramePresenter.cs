using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace BH.Shared.Rendering
{
    // A camera that draws nothing is not free: every pixel is painted by the composite pass, so this strips
    // the URP work a default camera would do. Measurements: Docs/Issues/CAMERA_LETTERBOX_HISTORY.md
    // Lives here, not beside its owner: configuring it needs URP, which `Services.Game` does not reference.

    /// <summary> Builds the camera whose only job is to give the composite a frame that lands on the
    /// screen, stripped of every URP feature a camera drawing nothing cannot use. </summary>
    public static class LevelFramePresenter
    {
        /// <summary> The caller owns the returned camera's GameObject and destroys it. </summary>
        public static Camera Create(string name, float depth)
        {
            var host = new GameObject(name)
            {
                hideFlags = HideFlags.HideAndDontSave,
            };

            var camera = host.AddComponent<Camera>();

            camera.cullingMask = 0;
            camera.clearFlags = CameraClearFlags.Nothing;
            camera.depth = depth;
            camera.useOcclusionCulling = false;
            camera.allowMSAA = false;
            camera.allowHDR = false;
            camera.allowDynamicResolution = false;
            camera.depthTextureMode = DepthTextureMode.None;

            var data = camera.GetUniversalAdditionalCameraData();

            data.renderType = CameraRenderType.Base;
            data.renderPostProcessing = false;
            data.antialiasing = AntialiasingMode.None;
            data.renderShadows = false;
            data.requiresDepthOption = CameraOverrideOption.Off;
            data.requiresColorOption = CameraOverrideOption.Off;
            data.dithering = false;
            data.stopNaN = false;
            data.allowXRRendering = false;

            // No volume anywhere can apply to a camera that draws nothing, and an empty mask is what
            // stops URP walking the volume stack for it every frame.
            data.volumeLayerMask = 0;

            return camera;
        }
    }
}
