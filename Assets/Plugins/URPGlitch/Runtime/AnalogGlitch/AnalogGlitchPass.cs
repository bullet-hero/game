using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace URPGlitch
{
    public class AnalogGlitchPass : ScriptableRenderPass
    {
        private const string k_AnalogPassName = "AnalogRenderPass";

        static readonly int ScanLineJitterID = Shader.PropertyToID("_ScanLineJitter");
        static readonly int VerticalJumpID = Shader.PropertyToID("_VerticalJump");
        static readonly int HorizontalShakeID = Shader.PropertyToID("_HorizontalShake");
        static readonly int ColorDriftID = Shader.PropertyToID("_ColorDrift");

        private Material analogGlitchMat;
        private RenderTextureDescriptor textureDescriptor;
        private RTHandle textureHandle;
        private float _verticalJumpTime;
        private static Vector4 scaleBias = new Vector4(1, 1, 0, 0);

        public AnalogGlitchPass(Shader shader)
        {
            if (shader != null) analogGlitchMat = CoreUtils.CreateEngineMaterial(shader);

            textureDescriptor = new RenderTextureDescriptor(Screen.width, Screen.height, RenderTextureFormat.Default, 0);
            requiresIntermediateTexture = true;
        }

        // The pass is a full-screen blit into a freshly created texture, i.e. on a tiled mobile GPU a
        // whole extra render pass with a load and a store of the entire target. Nothing about that
        // cost scales with the effect's intensity, so a glitch sitting at zero used to pay full price
        // on every frame of every scene, including the main menu with no level loaded at all. The
        // volume is therefore asked whether it would change a pixel BEFORE any resource is created,
        // and the answer is used twice: here (so a directly enqueued pass still bails) and in
        // AnalogGlitchRenderFeature.AddRenderPasses (so the pass is never enqueued in the first
        // place, which is what also keeps requiresIntermediateTexture from forcing an off-screen
        // camera color target for a pass that does nothing).

        /// <summary> The blended AnalogGlitchVolume of the camera currently being rendered, or null
        /// when the effect is inactive and the pass should be skipped entirely. </summary>
        public static AnalogGlitchVolume GetActiveVolume()
        {
            var volume = VolumeManager.instance.stack?.GetComponent<AnalogGlitchVolume>();
            return volume != null && volume.IsActive ? volume : null;
        }

        private void UpdateSettings(AnalogGlitchVolume volume)
        {
            if (analogGlitchMat == null)
            {
                Debug.LogError("update settings material null");
                return;
            }

            var scanLineJitter = volume.scanLineJitter.value;
            var verticalJump = volume.verticalJump.value;
            var horizontalShake = volume.horizontalShake.value;
            var colorDrift = volume.colorDrift.value;

            //Scanline Jitter
            if (scanLineJitter > 0f)
            {
                var slThresh = Mathf.Clamp01(1.0f - scanLineJitter * 1.2f);
                var slDisp = 0.002f + Mathf.Pow(scanLineJitter, 3) * 0.05f;
                analogGlitchMat.SetVector(ScanLineJitterID, new Vector2(slDisp, slThresh));
            }
            else
            {
                analogGlitchMat.SetVector(ScanLineJitterID, Vector2.zero);
            }

            //Vertical Jump
            if (verticalJump > 0f)
            {
                _verticalJumpTime += Time.deltaTime * verticalJump * 11.3f;
                var vj = new Vector2(verticalJump, _verticalJumpTime);
                analogGlitchMat.SetVector(VerticalJumpID, vj);
            }
            else
            {
                analogGlitchMat.SetVector(VerticalJumpID, Vector2.zero);
            }

            //Horizontal Shake
            if (horizontalShake > 0f)
            {
                analogGlitchMat.SetFloat(HorizontalShakeID, horizontalShake * 0.2f);
            }
            else
            {
                analogGlitchMat.SetFloat(HorizontalShakeID, 0f);
            }

            //Color Drift
            if (colorDrift > 0f)
            {
                var cd = new Vector2(colorDrift * 0.04f, Time.time * 606.11f);
                analogGlitchMat.SetVector(ColorDriftID, cd);
            }
            else
            {
                analogGlitchMat.SetVector(ColorDriftID, Vector2.zero);
            }
        }


        /*#region Non-render graph code

        [System.Obsolete]
        public override void Configure(CommandBuffer cmd, RenderTextureDescriptor cameraTextureDescriptor)
        {
            textureDescriptor.width = cameraTextureDescriptor.width;
            textureDescriptor.height = cameraTextureDescriptor.height;

            RenderingUtils.ReAllocateIfNeeded(ref textureHandle, textureDescriptor);
        }

        [System.Obsolete]
        public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
        {
            var isPostProcessEnabled = renderingData.cameraData.postProcessEnabled;
            var isSceneViewCamera = renderingData.cameraData.isSceneViewCamera;

            if (!isPostProcessEnabled || isSceneViewCamera)
            {
                return;
            }

            CommandBuffer cmd = CommandBufferPool.Get();

            RTHandle source = renderingData.cameraData.renderer.cameraColorTargetHandle;

            var cameraTargetDescriptor = renderingData.cameraData.cameraTargetDescriptor;
            cameraTargetDescriptor.depthBufferBits = 0;

            UpdateSettings();

            Blit(cmd, source, textureHandle);
            Blit(cmd, textureHandle, source, analogGlitchMat);

            context.ExecuteCommandBuffer(cmd);
            CommandBufferPool.Release(cmd);
        }

        public void Dispose()
        {
            CoreUtils.Destroy(analogGlitchMat);
            if (textureHandle != null) textureHandle.Release();
        }

        #endregion*/

        #region Render graph code

        private class PassData
        {
            internal TextureHandle source;
            internal Material material;
        }
        private static void ExecutePass(PassData data, RasterGraphContext context, int pass)
        {
            Blitter.BlitTexture(context.cmd, data.source, scaleBias, data.material, pass);
        }
        public override void RecordRenderGraph(RenderGraph renderGraph,
        ContextContainer frameData)
        {
            UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();

            var isPostProcessEnabled = frameData.Get<UniversalCameraData>().postProcessEnabled;
            var isSceneViewCamera = frameData.Get<UniversalCameraData>().isSceneViewCamera;
            if (!isPostProcessEnabled || isSceneViewCamera)
            {
                return;
            }

            var volume = GetActiveVolume();
            if (volume == null)
            {
                return;
            }

            if (resourceData.isActiveTargetBackBuffer)
            {
                Debug.LogError($"Skipping render pass. BlitAndSwapColorRendererFeature requires an intermediate ColorTexture, we can't use the BackBuffer as a texture input.");
                return;
            }
            var src = resourceData.activeColorTexture;
            var destinationDesc = renderGraph.GetTextureDesc(src);
            destinationDesc.name = $"CameraColor-{k_AnalogPassName}";
            destinationDesc.clearBuffer = false;

            TextureHandle dst = renderGraph.CreateTexture(destinationDesc);

            UpdateSettings(volume);

            using (IRasterRenderGraphBuilder builder = renderGraph.AddRasterRenderPass(k_AnalogPassName, out PassData passData, profilingSampler))
            {
                passData.source = src;
                passData.material = analogGlitchMat;

                builder.UseTexture(src);
                builder.SetRenderAttachment(dst, 0);
                builder.SetRenderFunc((PassData data, RasterGraphContext context) => ExecutePass(data, context, 0));
            }

            resourceData.cameraColor = dst;
        }

        #endregion
    }
}
