using System;
using BH.Shared.Rendering;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.Root.Services
{
    // Renders every screen's UI into an offscreen texture this service owns; Shared's
    // OverlayUICompositeFeature draws it. Why, the refutations, the cost: Docs/Issues/UI_OVERLAY_HISTORY.md
    // Texture: depth-stencil, exactly screen-sized, cleared; Dispose restores the shared PanelSettings.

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

        // Idempotent: RootScope initializes it by hand in Awake (the target must exist before the one
        // PanelRenderer), then the container calls it again. A second call must not re-read clearColor -
        // it would read back its own write and Dispose would restore that.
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