using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace BH.Shared.Rendering
{
    // Draws the UI Toolkit panel's render texture (a target WE own) over the finished frame, because an
    // overlay panel is broken under URP post-processing: Docs/Issues/UI_OVERLAY_HISTORY.md
    // THE PASS OWNS ITS VIEWPORT and paints the bars BEFORE the UI (it blends over them).

    /// <summary> Composites <see cref="Current"/> - the UI Toolkit panel's render texture - over the camera
    /// target after post-processing, and paints the letterbox bars underneath it. </summary>
    public class OverlayUICompositeFeature : ScriptableRendererFeature
    {
        public static RenderTexture Current { get; set; }

        // HIDING THE UI IS A COMPOSITING DECISION: skipping one blit keeps the tree laid out and focused.
        // The bars stay painted. Whoever sets this owns clearing it (EditorPreviewModeService, on dispose).

        /// <summary> Skip the UI half of the composite this frame - the panel keeps rendering into
        /// its texture, nothing draws it. </summary>
        public static bool Suppressed { get; set; }

        // THE LEVEL'S OWN TARGET, set by `GameCameraService`, null with no level behind the screen. It tells
        // the pass which camera to skip (the one rendering INTO it) and which presents it.
        public static RenderTexture LevelFrame { get; set; }

        // A CAMERA THAT MUST STAY CLEAN: the video export renders into its own texture yet still passes
        // `resolveFinalTarget`, so UI and bars would land in every frame. Set only by `VideoFrameCapture`.

        /// <summary> A camera this feature never draws onto - neither bars nor UI. </summary>
        public static Camera ExcludedCamera { get; set; }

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

        [SerializeField] private bool _premultipliedAlpha = true;

        [SerializeField] private FlipMode _flip = FlipMode.Auto;

        private Material _material;
        private CompositePass _pass;

        public override void Create()
        {
            _pass = new CompositePass();
            _material = _compositeShader == null ? null : CoreUtils.CreateEngineMaterial(_compositeShader);
        }

        // Deliberately NOT gated on `Current`: the bars have to be painted whether or not there is a UI
        // texture that frame, and there is one frame with none every time the panel's texture is rebuilt
        // on a resolution change. The pass skips the composite half on its own.
        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (_material == null) return;
            if (ExcludedCamera != null && renderingData.cameraData.camera == ExcludedCamera) return;

            _pass.Setup(_material, Suppressed ? null : Current, _premultipliedAlpha ? 0 : 1, ResolveFlip(),
                LevelFrame);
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

        private class CompositePass : ScriptableRenderPass
        {
            /// <summary> Index of the shader's third pass - see OverlayUIComposite.shader. </summary>
            private const int LetterboxShaderPass = 2;

            /// <summary> Index of the shader's fourth pass - see OverlayUIComposite.shader. </summary>
            private const int LevelFrameShaderPass = 3;

            private static readonly Vector4 IdentityScaleBias = new(1f, 1f, 0f, 0f);

            private class PassData
            {
                internal Material Material;
                internal RenderTexture Source;
                internal int ShaderPass;
                internal Vector4 ScaleBias;
                internal Rect Viewport;
                internal int BarCount;

                internal RenderTexture LevelFrame;
                internal Rect LevelFrameViewport;

                // Allocated with the PassData rather than per frame: render graph pools these, so it is
                // a handful of allocations for the whole session.
                internal readonly Rect[] Bars = new Rect[LetterboxRects.MaxCount];
            }

            private readonly Rect[] _bars = new Rect[LetterboxRects.MaxCount];

            private Material _material;
            private RenderTexture _source;
            private int _shaderPass;
            private bool _flip;
            private RenderTexture _levelFrame;

            public CompositePass()
            {
                renderPassEvent = RenderPassEvent.AfterRendering;
                profilingSampler = new ProfilingSampler("Composite Overlay UI");
            }

            // The flip rides in the blit's scale-bias rather than in the shader: `Blitter` already
            // multiplies the sampled coordinate by it, so a negative Y scale with a matching bias of 1
            // is the whole of it, and the shader stays free of orientation logic.
            public void Setup(Material material, RenderTexture source, int shaderPass, bool flip,
                RenderTexture levelFrame)
            {
                _material = material;
                _source = source;
                _shaderPass = shaderPass;
                _flip = flip;
                _levelFrame = levelFrame;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                if (_material == null) return;

                var cameraData = frameData.Get<UniversalCameraData>();
                if (!cameraData.resolveFinalTarget) return;

                // WHO PRESENTS THE LEVEL: the level camera renders offscreen and is skipped; a second
                // camera with no target texture composites. Never import the screen by hand:
                // Docs/Issues/CAMERA_LETTERBOX_HISTORY.md
                var levelFrame = _levelFrame;
                if (levelFrame != null && cameraData.targetTexture == levelFrame) return;

                // Only a camera rendering to the screen presents the level. The Scene view, material
                // previews and reflection probes all have a target texture of their own and keep the
                // path they always had - bars and UI, no level frame.
                var presentsLevel = levelFrame != null && cameraData.targetTexture == null;

                var resourceData = frameData.Get<UniversalResourceData>();
                var target = resourceData.activeColorTexture;
                if (!target.IsValid()) return;

                var info = renderGraph.GetRenderTargetInfo(target);

                var viewport = new Rect(0f, 0f, info.width, info.height);

                // ONE ORIENTATION FOR BOTH LAYERS, the UI's: an identity bias shipped the level upside down.
                var scaleBias = _flip ? new Vector4(1f, -1f, 0f, 1f) : new Vector4(1f, 1f, 0f, 0f);

                // BOTH RECTS ARE MEASURED AGAINST THE SAME TARGET: `camera.pixelRect` follows today's Screen
                // size, `info` the frame's backbuffer; a resize between them paints bars over drawn pixels.
                // Resolved BEFORE the builder exists, so "nothing to draw" costs no pass at all.
                var letterbox = LetterboxState.Viewport;
                var frame = new Rect(
                    letterbox.x * info.width, letterbox.y * info.height,
                    letterbox.width * info.width, letterbox.height * info.height);

                var barCount = LetterboxRects.Calculate(viewport, frame, _bars);

                if (_source == null && barCount == 0 && !presentsLevel) return;

                using var builder = renderGraph.AddRasterRenderPass<PassData>(
                    "Composite Overlay UI", out var passData, profilingSampler);

                passData.Material = _material;
                passData.Source = _source;
                passData.ShaderPass = _shaderPass;
                passData.ScaleBias = scaleBias;
                passData.Viewport = viewport;
                passData.BarCount = barCount;
                for (var i = 0; i < barCount; i++) passData.Bars[i] = _bars[i];

                // An ordinary RenderTexture rather than a graph resource, so it needs no `UseTexture`
                // - the graph has no say over a texture it never allocated, exactly as with the UI
                // texture above it.
                passData.LevelFrame = presentsLevel ? levelFrame : null;
                passData.LevelFrameViewport = frame;

                // ReadWrite, never Write: the finished frame is already in there and the UI blends over it.
                builder.SetRenderAttachment(target, 0, AccessFlags.ReadWrite);
                builder.AllowPassCulling(false);
                builder.SetRenderFunc(static (PassData data, RasterGraphContext context) => Execute(data, context));
            }

            // The bars are drawn one viewport at a time rather than masked inside the shader: the geometry
            // is then the mask, so nothing has to resolve the platform's UV origin a second time, and each
            // draw touches only the pixels it fills.
            private static void Execute(PassData data, RasterGraphContext context)
            {
                // FIRST, AND OPAQUE: the level, scaled from its stretched texture into its rect. The order
                // is the stacking order of level, bars, UI - none of it is optional.
                if (data.LevelFrame != null)
                {
                    context.cmd.SetViewport(data.LevelFrameViewport);
                    Blitter.BlitTexture(context.cmd, data.LevelFrame, data.ScaleBias,
                        data.Material, LevelFrameShaderPass);
                }

                for (var i = 0; i < data.BarCount; i++)
                {
                    context.cmd.SetViewport(data.Bars[i]);
                    Blitter.BlitTexture(context.cmd, IdentityScaleBias, data.Material, LetterboxShaderPass);
                }

                context.cmd.SetViewport(data.Viewport);

                if (data.Source == null) return;
                Blitter.BlitTexture(context.cmd, data.Source, data.ScaleBias, data.Material, data.ShaderPass);
            }
        }
    }
}