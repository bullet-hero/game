using BH.Core.Models.Controls;
using BH.Core.Utils;
using BH.GamePlayer;
using BH.GamePlayer.Utils;
using BH.SDK.Models.SettingGroups.Graphics;
using BH.Shared.Logging;
using UnityEngine;

namespace BH.Services.Root.Services
{
    // One owner per resource, composition, window-vs-window comparison and the covers-display rule:
    // Docs/Architecture/WINDOW_AND_DISPLAY.md. No restore on dispose for the window (the player's own).

    // Vsync is written on every platform and outranks targetFrameRate (the cap is SettingsApplier's).

    /// <summary> Applies the player's display choices - render scale, window mode, window
    /// resolution and vsync - and restores the render scale when the session ends. </summary>
    public class DisplayApplier
    {
        private readonly LevelPlayerSettings _playerSettings;

        private bool _renderScaleApplied;
        private float _renderScaleBefore;
        private float _renderScaleWritten;

        // Bumped on every window write for WindowSizeRecorder: it must tell our own write from the player's.
        public int WriteRevision { get; private set; }

        private bool _windowApplied;
        private FullScreenMode _modeRequested;
        private int _widthRequested;
        private int _heightRequested;
        private FullScreenMode _modeSeen;
        private int _widthSeen;
        private int _heightSeen;

        public DisplayApplier(LevelPlayerSettings playerSettings)
        {
            _playerSettings = playerSettings;
        }

        /// <summary> Writes the settings out. Safe to call at boot and on every change - each write
        /// compares first, since URP rebuilds its render targets on a render-scale change and
        /// Screen.SetResolution recreates the swapchain. </summary>
        public void Apply(DisplayGraphicsSettings settings, PlatformKind kind)
        {
            if (settings == null) return;

            ApplyRenderScale(settings);
            ApplyVSync(settings);

            if (DisplayModeUtils.HonoursWindowSettings(kind)) ApplyWindow(settings);
        }

        /// <summary> Puts back the render scale the URP asset held before the first
        /// <see cref="Apply"/>, so an Editor session never leaves the shared asset mutated. The
        /// window is deliberately left as the player set it. </summary>
        public void Restore()
        {
            if (!_renderScaleApplied) return;

            RenderScaleUtils.TrySet(_renderScaleBefore);
            _renderScaleApplied = false;
        }

        // The device's authored scale times the player's own, clamped into the range URP accepts.
        // The capture happens before the first write and never again - a second one would record
        // this service's own last write as if the project had authored it.
        private void ApplyRenderScale(DisplayGraphicsSettings settings)
        {
            if (!_renderScaleApplied && !RenderScaleUtils.TryGet(out _renderScaleBefore)) return;

            var renderScale = RenderScaleUtils.Compose(_playerSettings.RenderScale, settings.RenderScale);

            if (_renderScaleApplied && Mathf.Approximately(renderScale, _renderScaleWritten)) return;
            if (!_renderScaleApplied && Mathf.Approximately(renderScale, _renderScaleBefore)) return;
            if (!RenderScaleUtils.TrySet(renderScale)) return;

            _renderScaleApplied = true;
            _renderScaleWritten = renderScale;

            BHLogger.Log<DisplayApplier>(
                $"Set render scale: {renderScale:0.###} " +
                $"(device {_playerSettings.RenderScale:0.###} x player {settings.RenderScale:0.###})");
        }

        // The enum's values ARE vSyncCount, so this is a cast rather than a switch - see VSyncMode.
        private void ApplyVSync(DisplayGraphicsSettings settings)
        {
            var count = (int)settings.VSync;
            if (QualitySettings.vSyncCount == count) return;

            QualitySettings.vSyncCount = count;
            BHLogger.Log<DisplayApplier>($"Set vsync: {settings.VSync} (vSyncCount {count})");
        }

        private void ApplyWindow(DisplayGraphicsSettings settings)
        {
            var mode = DisplayModeUtils.ToUnity(settings.WindowMode);
            ResolveSize(settings, out var width, out var height);

            // Nothing to do while the window already is what the settings ask for - and at boot it
            // usually is, since the mode's default is what ProjectSettings itself ships.
            if (mode == Screen.fullScreenMode && width == Screen.width && height == Screen.height)
            {
                Remember(mode, width, height);
                return;
            }

            // Asked for exactly this, and the window has not moved since: either Screen has not
            // caught up yet, or the call cannot land here at all. Repeating it would recreate the
            // swapchain on every unrelated settings change, for nothing.
            if (_windowApplied
                && mode == _modeRequested
                && width == _widthRequested
                && height == _heightRequested
                && Screen.fullScreenMode == _modeSeen
                && Screen.width == _widthSeen
                && Screen.height == _heightSeen) return;

            Screen.SetResolution(width, height, mode);
            Remember(mode, width, height);
            WriteRevision++;

            BHLogger.Log<DisplayApplier>($"Set window: {width}x{height} {mode}");
        }

        // Mode first, authored size second: a mode covering the display has no window to size
        // (Docs/Architecture/WINDOW_AND_DISPLAY.md). A display reporting nothing falls back to the window.
        private static void ResolveSize(DisplayGraphicsSettings settings, out int width, out int height)
        {
            if (DisplayModeUtils.CoversDisplay(settings.WindowMode))
            {
                var display = Screen.currentResolution;
                if (display.width > 0 && display.height > 0)
                {
                    width = display.width;
                    height = display.height;
                    return;
                }
            }

            if (settings.HasResolution())
            {
                width = settings.ResolutionWidth;
                height = settings.ResolutionHeight;
                return;
            }

            width = Screen.width;
            height = Screen.height;
        }

        // Read before SetResolution lands (it takes effect a frame later), so this is the "before" state.
        private void Remember(FullScreenMode mode, int width, int height)
        {
            _windowApplied = true;
            _modeRequested = mode;
            _widthRequested = width;
            _heightRequested = height;
            _modeSeen = Screen.fullScreenMode;
            _widthSeen = Screen.width;
            _heightSeen = Screen.height;
        }
    }
}
