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
    /// through <see cref="OverlayUITarget"/> for the render pipeline to composite.
    /// </summary>
    public class OverlayUIPanelService : IInitializable, ITickable, IDisposable
    {
        // TEMPORARY SWITCH, and the question it answers is whether this whole service is still needed.
        // `PanelRenderer` (which replaced `UIDocument`) renders the panel natively instead of through the
        // hidden companion components `UIDocument` needed - and that is exactly the layer both failures
        // lived in. If a plain screen-space overlay panel now clips correctly AND survives Bloom, then the
        // texture, the composite pass and its shader all go away. Set to false to find out.
        public static bool RenderToTexture = true;

        private readonly PanelSettings _panelSettings;

        private bool _applied;
        private RenderTexture _texture;
        private bool _clearColorBefore;
        private Color _clearColorValueBefore;

        public OverlayUIPanelService(PanelSettings panelSettings) => _panelSettings = panelSettings;

        public void Initialize()
        {
            if (_panelSettings == null || !RenderToTexture) return;
            _applied = true;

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
            if (_texture == null) return;
            if (_texture.width == Screen.width && _texture.height == Screen.height) return;

            Rebuild();
        }

        public void Dispose()
        {
            if (!_applied) return;

            if (_panelSettings != null)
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

            // UNorm, deliberately NOT the sRGB format. An sRGB target makes the GPU decode on every
            // read, and the composite that samples it writes to the backbuffer without a matching
            // encode - so the UI arrives as linear values displayed as sRGB, i.e. visibly darker with
            // shifted colours. Without the flag nothing is converted anywhere: UI Toolkit writes exactly
            // what it would have written to the screen, and the composite copies those bits.
            var descriptor = new RenderTextureDescriptor(Mathf.Max(1, Screen.width), Mathf.Max(1, Screen.height))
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
            if (_texture == null) return;

            _texture.Release();
            UnityEngine.Object.Destroy(_texture);
            _texture = null;
        }
    }
}
