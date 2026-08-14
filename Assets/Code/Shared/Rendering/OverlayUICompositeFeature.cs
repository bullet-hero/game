using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace BH.Shared.Rendering
{
    // Draws the UI Toolkit panel's own render texture over the finished frame. The point is not the
    // compositing - it is that the panel renders into a target WE own, with a depth-stencil buffer we
    // asked for, instead of into whatever URP or the engine happens to leave bound at the end of a
    // frame. Everything else here follows from that.
    //
    // Why the panel cannot simply be an overlay panel, in the order the alternatives were measured:
    //
    // 1. URP draws overlay UI itself (`DrawScreenSpaceUIPass`), and UI Toolkit's STENCIL clipping does
    //    not work from inside that pass: a ScrollView or an open dropdown ends up laid out,
    //    hit-testable and correctly positioned but invisible or never clipped. It only breaks when the
    //    camera needs an intermediate texture, i.e. when post-processing is on - which is why the same
    //    screen was fine in the menu and broken in Game/Editor, and why entering the editor once left
    //    every later dropdown broken. Clearing the depth-stencil URP binds there (verified as
    //    executing, on the very texture URP chose) and matching that texture's format to the
    //    backbuffer's both changed nothing.
    // 2. Handing the overlay back to the engine (`SupportedRenderingFeatures.active.rendersUIOverlay
    //    = false`) fixed the clipping outright - and introduced a second bug: with Bloom active the UI
    //    was drawn scaled into a corner of the screen (exactly Bloom's `Downscale` factor: switching it
    //    from Half to Quarter halved the UI again), because the engine draws after the pipeline, into
    //    whatever state the last pass left. Three attempts to restore that state failed - an unsafe
    //    render-graph pass binding target and viewport by hand (no effect, and it broke other screens,
    //    since the graph schedules a pass that samples nothing wherever it likes), a command buffer on
    //    `RenderPipelineManager.endContextRendering` (no effect - wrong layer), and forcing URP's own
    //    `FinalBlitPass`, which does restore the viewport, by declaring a pass inside the
    //    `[AfterRenderingPostProcessing, AfterRendering)` window URP scans for (no effect either).
    //    Enabling FXAA does fix it, since that adds `FinalPostProcessPass` - but paying for a blur pass
    //    over crisp geometry, and coupling UI correctness to a quality setting a player can turn off,
    //    is not a fix.
    // 3. Hence this: an offscreen panel. `rendersUIOverlay` stays at URP's default, because a panel
    //    with a target texture is not an overlay panel at all - the engine repaints it into the texture
    //    on its own, and URP's overlay pass has nothing to do with it. Both bugs above are then
    //    structurally out of reach: the stencil lives in our texture, and no pipeline state decides
    //    where the UI lands.
    //
    // The cost is one full-screen RGBA target plus this composite, and the loss of URP's HDR-output UI
    // compositing (which was never reachable for us anyway - `UniversalCameraData.rendersOffscreenUI`
    // is internal and only ever true with an HDR display attached). Input needs a screen-to-panel
    // mapping once the panel is offscreen; `Services.Root`'s `OverlayUIPanelService` owns that, the
    // texture, and its lifetime.

    /// <summary>
    /// Composites <see cref="Current"/> - the UI Toolkit panel's render texture - over
    /// the camera target after everything else, post-processing included. See the note above for why the
    /// UI is rendered into a texture rather than as a screen-space overlay.
    /// </summary>
    public class OverlayUICompositeFeature : ScriptableRendererFeature
    {
        public static RenderTexture Current { get; set; }
        
        /// <summary> Whether the panel texture is sampled upside down - see <see cref="FlipMode"/>. </summary>
        public enum FlipMode
        {
            /// <summary> Follow <c>SystemInfo.graphicsUVStartsAtTop</c>: flip on D3D, not on GLES/Metal. </summary>
            Auto,
            /// <summary> Always flip vertically. </summary>
            Always,
            /// <summary> Never flip. </summary>
            Never,
        }

        [SerializeField] private Shader _compositeShader;

        // Straight alpha is the fallback for a dark halo around text - see the shader's own comment.
        [SerializeField] private bool _premultipliedAlpha = true;

        // A render texture and the screen do not agree on which way up they are, and which of the two is
        // flipped depends on the graphics API - so this cannot be a constant without mirroring the UI on
        // half the platforms. Auto reads the API; the explicit modes exist for the case where a device
        // disagrees with it, since the failure is instantly visible and needs no logs to diagnose.
        [SerializeField] private FlipMode _flip = FlipMode.Auto;

        private Material _material;
        private CompositePass _pass;

        public override void Create()
        {
            _pass = new CompositePass();
            _material = _compositeShader == null ? null : CoreUtils.CreateEngineMaterial(_compositeShader);
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (_material == null || Current == null) return;

            _pass.Setup(_material, Current, _premultipliedAlpha ? 0 : 1, ResolveFlip());
            renderer.EnqueuePass(_pass);
        }

        protected override void Dispose(bool disposing)
        {
            CoreUtils.Destroy(_material);
            _material = null;
            base.Dispose(disposing);
        }

        private bool ResolveFlip() => _flip switch
        {
            FlipMode.Always => true,
            FlipMode.Never => false,
            _ => SystemInfo.graphicsUVStartsAtTop,
        };

        // AfterRendering, not AfterRenderingPostProcessing: URP records this event's custom passes right
        // after the final blit, when `activeColorTexture` is the backbuffer - so the UI lands on the
        // finished frame and is not itself bloomed, tone-mapped or anti-aliased. It is a real raster
        // pass with a real draw, which is what makes its placement reliable at all (an empty one is
        // free-floating as far as the graph is concerned).
        private class CompositePass : ScriptableRenderPass
        {
            private class PassData
            {
                internal Material Material;
                internal RenderTexture Source;
                internal int ShaderPass;
                internal Vector4 ScaleBias;
            }

            private Material _material;
            private RenderTexture _source;
            private int _shaderPass;
            private Vector4 _scaleBias;

            public CompositePass()
            {
                renderPassEvent = RenderPassEvent.AfterRendering;
                profilingSampler = new ProfilingSampler("Composite Overlay UI");
            }

            // The flip rides in the blit's scale-bias rather than in the shader: `Blitter` already
            // multiplies the sampled coordinate by it, so a negative Y scale with a matching bias of 1
            // is the whole of it, and the shader stays free of orientation logic.
            public void Setup(Material material, RenderTexture source, int shaderPass, bool flip)
            {
                _material = material;
                _source = source;
                _shaderPass = shaderPass;
                _scaleBias = flip ? new Vector4(1f, -1f, 0f, 1f) : new Vector4(1f, 1f, 0f, 0f);
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                if (_material == null || _source == null) return;

                var cameraData = frameData.Get<UniversalCameraData>();
                if (!cameraData.resolveFinalTarget) return;

                var resourceData = frameData.Get<UniversalResourceData>();
                var target = resourceData.activeColorTexture;
                if (!target.IsValid()) return;

                using var builder = renderGraph.AddRasterRenderPass<PassData>(
                    "Composite Overlay UI", out var passData, profilingSampler);

                passData.Material = _material;
                passData.Source = _source;
                passData.ShaderPass = _shaderPass;
                passData.ScaleBias = _scaleBias;

                // ReadWrite, never Write: the finished frame is already in there and the UI blends over it.
                builder.SetRenderAttachment(target, 0, AccessFlags.ReadWrite);
                builder.AllowPassCulling(false);
                builder.SetRenderFunc(static (PassData data, RasterGraphContext context)
                    => Blitter.BlitTexture(context.cmd, data.Source, data.ScaleBias,
                        data.Material, data.ShaderPass));
            }
        }
    }
}
