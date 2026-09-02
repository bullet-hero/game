using System;
using BH.Shared.Rendering;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.Root.Services
{
    // Makes every screen's UI an OFFSCREEN panel: it renders into a render texture this service owns,
    // and `Shared`'s `OverlayUICompositeFeature` draws that texture over the finished frame.
    //
    // THE REASON ALL OF THIS EXISTS: UI Toolkit's own rendering is broken in the presence of URP
    // post-processing, and Bloom is the sharpest case of it. There is no configuration in which a
    // screen-space overlay panel renders correctly here - both ways of drawing one fail, each in its own
    // way, and both failures are downstream of post-processing rather than of anything in this project:
    //
    // - Drawn by URP (`DrawScreenSpaceUIPass`), UI Toolkit's STENCIL clipping silently does not work, so
    //   a ScrollView or an open dropdown is laid out, hit-testable and correctly positioned but
    //   invisible or never clipped. It only breaks once the camera needs an intermediate texture, i.e.
    //   once post-processing is on - which is why the menu was fine while Game and Editor were not.
    // - Drawn by the engine instead, clipping works and Bloom breaks it differently: the UI is drawn
    //   scaled into a corner, by exactly Bloom's `Downscale` factor, because the engine draws after the
    //   pipeline into whatever state the last pass left and Bloom's passes end at their own mip size.
    //
    // Neither is reachable from UI code, and neither yielded to five attempts at restoring or clearing
    // pipeline state (they are enumerated in the composite feature's header, along with the FXAA finding
    // that identified the second one). Owning the target is what removes the question entirely: the
    // stencil lives in our texture, and no pipeline state decides where the UI lands.
    //
    // MEASURED AFTERWARDS, so that nobody retries it: migrating to `PanelRenderer` changed none of this.
    // Unity describes it as rendering natively where `UIDocument` needed hidden companion components,
    // which sounded like the very layer both failures live in - but a plain overlay panel on
    // `PanelRenderer` clips exactly as badly (and takes other elements down with it), with URP drawing it
    // or with the engine drawing it. The component's own bug is unrelated to how the panel is rendered.
    //
    // WHAT OWNING THE TARGET COSTS, measured on Unity 6.6 so that nobody spends the evening again:
    // USS `backdrop-filter` cannot work in this project. `UIR.BackdropFilterHelper.CaptureBackdrop`
    // samples the PANEL'S OWN render target, which is this texture - the game is composited under it
    // afterwards and is therefore never in it. It was tried on the only two surfaces a player looks
    // through, the pause window over a running level and the level screen's hero panel over the menu
    // arena, with the translucent grounds such a filter needs, and neither produced anything usable.
    // Both were reverted; nothing in the UI carries one. `filter` is unaffected - it works on an
    // element's own rendered content rather than on what is behind it.
    //
    // Three things about the texture are requirements rather than choices:
    //
    // - It carries a DEPTH-STENCIL buffer, because the stencil is what UI Toolkit clips a ScrollView
    //   with. A colour-only target reproduces the original bug inside our own texture.
    // - It is exactly screen-sized, so panel space and screen space stay 1:1 and the screen-to-panel
    //   mapping below is the identity. Any scaling here would cost text crispness for nothing.
    // - The panel must CLEAR it - `clearColor` is off in `PanelSettings.asset` (correct for an overlay
    //   panel, where the frame underneath is the background) and would leave every previous frame's UI
    //   accumulating in the texture. This service turns it on and restores it on dispose.
    //
    // The `PanelSettings` asset is shared by every screen and is mutated here at runtime, so `Dispose`
    // restores each field it touched: in the Editor these writes outlive a play session otherwise.

    /// <summary>
    /// Owns the render texture the UI Toolkit panel draws into, keeps it screen-sized, and publishes it
    /// through <see cref="OverlayUICompositeFeature"/> for the render pipeline to composite.
    /// </summary>
    public class OverlayUIPanelService : IInitializable, ITickable, IDisposable
    {
        private readonly PanelSettings _panelSettings;

        private RenderTexture _texture;
        private bool _initialized;
        private bool _clearColorBefore;
        private Color _clearColorValueBefore;

        public OverlayUIPanelService(PanelSettings panelSettings) => _panelSettings = panelSettings;

        // IDEMPOTENT ON PURPOSE, AND THE ORDER IS WHY. The target texture has to be in place BEFORE the
        // one `PanelRenderer` exists, or the panel spends its first frames rendering into nothing - so
        // `RootScope` constructs this service and initializes it by hand in `Awake`, then hands the same
        // instance to the container, which initializes every `IInitializable` again. A second call must
        // not re-read `clearColor`, since by then it is reading back the value this service just wrote
        // and `Dispose` would restore that instead of the asset's own.
        public void Initialize()
        {
            if (!_panelSettings) return;
            if (_initialized) return;

            _initialized = true;
            _clearColorBefore = _panelSettings.clearColor;
            _clearColorValueBefore = _panelSettings.colorClearValue;

            _panelSettings.clearColor = true;
            _panelSettings.colorClearValue = Color.clear;

            // Identity: the texture is screen-sized, so a screen position already IS a panel position.
            // If input ever lands mirrored vertically, this is the one place that decides it.
            _panelSettings.SetScreenToPanelSpaceFunction(position => position);

            Rebuild();
        }

        public void Tick()
        {
            if (!_texture) return;

            // `Screen` reports a degenerate size for a frame or two while the window resolution is
            // being switched (and while it is minimized): keep the texture that is already alive
            // rather than rebuilding into a zero-sized one, which `RenderTexture` rejects outright.
            var width = Screen.width;
            var height = Screen.height;
            if (width <= 0 || height <= 0) return;
            if (_texture.width == width && _texture.height == height) return;

            Rebuild();
        }

        // Clearing `targetTexture` makes UI Toolkit RELEASE every element of the panel, so no screen
        // may still be alive by the time this runs - `ScopeManager.Dispose` unloads the active one
        // first, which VContainer's reverse-registration-order disposal guarantees.
        public void Dispose()
        {
            if (_panelSettings)
            {
                _panelSettings.targetTexture = null;
                _panelSettings.SetScreenToPanelSpaceFunction(null);
                _panelSettings.clearColor = _clearColorBefore;
                _panelSettings.colorClearValue = _clearColorValueBefore;
            }

            OverlayUICompositeFeature.Current = null;
            Release();
        }

        private void Rebuild()
        {
            Release();

            // Clamped for the same reason `Tick` skips: the very first build can also land on a
            // degenerate screen size, and `Tick` rebuilds at the real one as soon as it reports.
            var width = Mathf.Max(1, Screen.width);
            var height = Mathf.Max(1, Screen.height);

            var descriptor = new RenderTextureDescriptor(width, height)
            {
                graphicsFormat = GraphicsFormat.R8G8B8A8_UNorm,
                depthStencilFormat = GraphicsFormat.D24_UNorm_S8_UInt,
                msaaSamples = 1,
                useMipMap = false,
                autoGenerateMips = false,
            };

            _texture = new RenderTexture(descriptor) { name = "OverlayUI", filterMode = FilterMode.Bilinear };
            _texture.Create();

            _panelSettings.targetTexture = _texture;
            OverlayUICompositeFeature.Current = _texture;
        }

        private void Release()
        {
            if (!_texture) return;

            _texture.Release();
            UnityEngine.Object.Destroy(_texture);
            _texture = null;
        }
    }
}