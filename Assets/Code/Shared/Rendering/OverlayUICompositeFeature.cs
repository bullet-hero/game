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

    // THE PASS OWNS ITS VIEWPORT, and that is a requirement rather than tidiness. This pass runs at
    // `AfterRendering`, which URP records AFTER `FinalBlitPass` - so the attachment really is the
    // backbuffer, imported at the full `Screen` size, but the VIEWPORT is still the one the final blit
    // set, `cameraData.pixelRect`. When the game camera was the thing letterboxing, render graph
    // merged the two into one native pass and the UI was squeezed into the letterbox while the panel's
    // layout and hit-testing stayed full-screen - the visual/functional split that was reported.
    // Setting the viewport back to the whole attachment is the whole fix, and it is what URP itself
    // does for the one case it handles (`FinalBlitPass`' `useFullScreenViewport`, reachable only with
    // an HDR display attached). The camera is full-screen now and this pass paints the letterbox
    // itself, so the merge can no longer squeeze anything - but the viewport is still set explicitly,
    // because inheriting one that happens to be right is not the same as owning it.
    //
    // Painting the bars belongs here rather than in its own feature because it answers the same three
    // constraints: after the final blit, in full-screen viewport space, and strictly before the UI -
    // the UI is transparent over the bars, so it must blend against a colour that exists.

    /// <summary>
    /// Composites <see cref="Current"/> - the UI Toolkit panel's render texture - over
    /// the camera target after everything else, post-processing included, and paints the letterbox bars
    /// underneath it. See the note above for why the UI is rendered into a texture rather than as a
    /// screen-space overlay.
    /// </summary>
    public class OverlayUICompositeFeature : ScriptableRendererFeature
    {
        public static RenderTexture Current { get; set; }

        // HIDING THE UI IS A COMPOSITING DECISION, not a UI one, and that is why the switch lives
        // here beside the texture rather than on the panel. Everything that could hide the tree
        // instead - display:none on the root, disabling the PanelRenderer, clearing targetTexture -
        // costs a layout pass, focus, scroll offsets or (in targetTexture's case) every element the
        // panel holds, and the editor's preview is pressed and released within a second. Skipping
        // one blit costs nothing and gives the tree back untouched, still laid out and still
        // holding focus.
        //
        // The bars underneath are still painted: they are part of how the game frame is presented,
        // not something drawn over it. Whoever sets this owns clearing it - see Services.GameEditor's
        // EditorPreviewModeService, which clears it on dispose so leaving the screen can never take
        // the app's UI with it.

        /// <summary> Skip the UI half of the composite this frame - the panel keeps rendering into
        /// its texture, nothing draws it. </summary>
        public static bool Suppressed { get; set; }

        // THE LEVEL'S OWN TARGET, set by Services.Game's GameCameraService and null on every screen
        // that has no level behind it. It answers two questions at once inside the pass: which camera
        // must be skipped (the one rendering INTO it) and which one presents it - see the note beside
        // that test, and GameCameraService for why the level renders into a texture at all. A static
        // for the same reason `Current` is one: a renderer feature is instantiated by the pipeline
        // asset and takes part in no container.
        public static RenderTexture LevelFrame { get; set; }

        // A CAMERA THAT MUST STAY CLEAN: Services.GameEditor's video export renders the level into a
        // texture of its own, and a camera with a target texture still passes `resolveFinalTarget`,
        // so without this the UI and the bars would be composited into every exported frame. Set and
        // cleared by that export's capture alone (VideoFrameCapture), which owns the camera.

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

                // WHO PRESENTS THE LEVEL IS DECIDED HERE, and the question exists because the level
                // camera renders OFFSCREEN - see GameCameraService for why. That camera puts its frame
                // in a texture and presents nothing, so this pass must not run on it at all: the bars
                // and the UI would land inside the level's own texture. A second camera with no target
                // of its own renders straight after it, and that is the one that composites.
                //
                // THE SCREEN IS REACHED THROUGH URP, NEVER IMPORTED BY HAND. Importing
                // `BuiltinRenderTextureType.CameraTarget` on the offscreen camera was the previous
                // attempt and it only looked correct on a device: in the editor that identity resolves
                // to the Game view's WINDOW rather than to the surface the game renders at, so the
                // attachment was the window's pixels (762x481, then 1920x941 once maximized) while
                // every size API - `Screen`, `Display.main`, `UnityStats.screenRes` - reported the
                // Game view's configured 1920x1080. No amount of asking harder answers it, which is
                // why the presenting camera exists instead. See
                // `Docs/Issues/CAMERA_LETTERBOX_HISTORY.md`.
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

                // ONE ORIENTATION FOR BOTH LAYERS, and it is the UI's, unchanged. Both are a
                // RenderTexture drawn onto the camera's colour target - the same relationship, so they
                // can only disagree by mistake, and the level frame drawn with an identity bias while
                // the UI used this one is exactly the mistake that shipped upside down.
                var scaleBias = _flip ? new Vector4(1f, -1f, 0f, 1f) : new Vector4(1f, 1f, 0f, 0f);

                // BOTH RECTS ARE MEASURED AGAINST THE SAME TARGET, and that is a correctness
                // requirement rather than tidiness. `camera.pixelRect` is NOT a snapshot: its getter
                // multiplies the normalized `camera.rect` by Screen.width/height as they are RIGHT NOW,
                // while `info` describes the backbuffer this frame was set up against. A window resized
                // between the two states the frame in new pixels and the target in old ones, so the
                // bars are the difference of two rects that never described the same surface - and they
                // are painted over pixels the camera really drew into. Nothing repaints them
                // afterwards: the backbuffer is imported with `clearOnFirstUse` off, which is the whole
                // reason this pass paints bars at all, so one wrong frame survives every later one and
                // the picture stays boxed in the middle of the window until something else covers it.
                // That is what a fast drag of the window's corner produces. The normalized rect is
                // dimensionless and therefore cannot disagree with the target it is scaled by; the
                // residual disagreement with URP's own rounding is sub-pixel and dies in MinBarSize.
                //
                // Resolved BEFORE the builder exists, so that "nothing to draw" costs no pass at all: a
                // builder disposed without a render function is still a pass render graph reasons about.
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
                // FIRST, AND OPAQUE. This is the level, drawn from the texture its camera rendered
                // into, scaled into the rect it is meant to occupy - the camera renders it stretched
                // across that whole texture, so this scaling is what makes the aspect right again.
                // Nothing else has put the picture on the screen on such a frame: the bars then cover
                // everything outside it and the UI blends over both, so the order here is the order
                // the three layers stack and none of it is optional.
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