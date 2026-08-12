using UnityEngine;
using UnityEngine.Rendering.Universal;


namespace URPGlitch
{
    public class AnalogGlitchRenderFeature : ScriptableRendererFeature
    {
        [SerializeField] private Shader anaglogGlitchShader;
        [SerializeField] private RenderPassEvent renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
        private AnalogGlitchPass analogGlitchPass;

        public override void Create()
        {
            analogGlitchPass = new AnalogGlitchPass(anaglogGlitchShader);
            analogGlitchPass.renderPassEvent = renderPassEvent;
        }

        public override void AddRenderPasses(ScriptableRenderer renderer,
            ref RenderingData renderingData)
        {
            if (anaglogGlitchShader == null)
            {
                Debug.LogWarning(this.name + " shader is null and will be skipped.");
                return;
            }

            if (renderingData.cameraData.cameraType != CameraType.Game)
            {
                return;
            }

            // Enqueueing is not free even when the pass itself bails out inside RecordRenderGraph:
            // AnalogGlitchPass sets requiresIntermediateTexture, and UniversalRenderer only has to
            // find ONE enqueued pass asking for it to force an off-screen camera color target for
            // the whole frame. Both conditions are therefore evaluated here, before the enqueue -
            // the volume framework is already updated for this camera at this point
            // (UniversalRenderPipeline calls UpdateVolumeFramework before ScriptableRenderer
            // .AddRenderPasses), so the blended values read here are the ones the pass would use.
            if (!renderingData.cameraData.postProcessEnabled)
            {
                return;
            }
            if (AnalogGlitchPass.GetActiveVolume() == null)
            {
                return;
            }

            renderer.EnqueuePass(analogGlitchPass);
        }

        protected override void Dispose(bool disposing)
        {
            // analogGlitchPass.Dispose();
        }
    }
}
