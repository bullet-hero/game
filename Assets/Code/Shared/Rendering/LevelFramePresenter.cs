using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace BH.Shared.Rendering
{
    // A CAMERA THAT DRAWS NOTHING IS NOT A FREE CAMERA, and this type exists to make it as close to
    // one as URP allows. The presenter runs so that `OverlayUICompositeFeature` gets a frame whose
    // colour target is the screen - see the note beside `LevelFrame` - and every pixel it shows is
    // painted by that one composite pass, so everything else URP would do for it is work thrown away.
    //
    // Measured on the device, development build with the profiler on: a DEFAULT camera in this role
    // cost 1.1-1.2 ms of main thread per frame (`RenderSingleCameraInternal`), and the record,
    // compile and execute of its render graph went from once a frame to twice - `ExecuteRenderGraph`
    // on the render thread 1.21 ms to 1.95. `Docs/Issues/CAMERA_LETTERBOX_HISTORY.md` carries the
    // table. Nothing here changes what is drawn; it only stops URP preparing for drawing that never
    // happens.
    //
    // It lives in this assembly rather than beside its owner because configuring it needs URP, which
    // `Services.Game` does not reference - and this is the folder that owns the composite it feeds.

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
            camera.stereoTargetEye = StereoTargetEyeMask.None;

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
