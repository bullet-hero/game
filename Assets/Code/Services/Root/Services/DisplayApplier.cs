using BH.Core.Models.Controls;
using BH.Core.Utils;
using BH.GamePlayer;
using BH.GamePlayer.Utils;
using BH.SDK.Models.SettingGroups.Graphics;
using BH.Shared.Logging;
using UnityEngine;

namespace BH.Services.Root.Services
{
    // ONE OWNER PER RESOURCE, which is the whole reason the render scale MOVED here rather than
    // gaining a second writer. SettingsApplier used to push LevelPlayerSettings' per-device value
    // into the live URP asset at boot and restore it on dispose; the player now has a render-scale
    // control of their own, and two independent writers of one shared project asset is exactly the
    // desync LevelPlayerSettings' own header warns about. So this type took the whole job -
    // SettingsApplier still owns WHEN it happens, the same way it owns AntiAliasingApplier's moment.
    //
    // THE TWO VALUES COMPOSE, they do not compete. LevelPlayerSettings says what this class of
    // device can take (a phone is authored lower than a desktop); the player's setting says what
    // they want on top of that. Multiplying keeps both meaningful and makes the shipped default -
    // 1.0 - change nothing at all, which is what lets this ship without re-tuning either platform.
    //
    // WINDOW MODE AND RESOLUTION NEED NO RESTORE, and that is the difference from the render scale
    // rather than an oversight: the render scale is a shared PROJECT ASSET whose mutation outlives
    // Play mode in the Editor, while the window is the player's own and putting it back on dispose
    // would be the game fighting them. Both are desktop-only - a phone has one window and it is the
    // screen - and DisplayModeUtils.HonoursWindowSettings is the one place that is decided.
    //
    // Resolution is written LAST and only when authored, because Screen.SetResolution recreates the
    // swapchain: an unauthored resolution (the zero sentinel) must set the mode alone and leave the
    // display's own size in place, or a fresh install would resize the window it was just given.

    // VSYNC IS WRITTEN ON EVERY PLATFORM, unlike the window, and that is not an oversight: Unity
    // ignores vSyncCount on Android and iOS entirely, so a phone reads the player's Off default and
    // nothing happens - while making the write desktop-only would leave whatever QualitySettings
    // ships with in place there. SettingsApplier used to force it to 0 unconditionally, which is
    // what that Off default now says instead.
    //
    // IT OUTRANKS THE FRAMERATE POLICY one level up: targetFrameRate is ignored whenever vSyncCount
    // is non-zero. The settings screen disables those rows rather than letting them lie, and the
    // two writes stay with their own owners - the cap is SettingsApplier's, this is not.

    /// <summary> Applies the player's display choices - render scale, window mode, window
    /// resolution and vsync - and restores the render scale when the session ends. </summary>
    public class DisplayApplier
    {
        private readonly LevelPlayerSettings _playerSettings;

        private bool _renderScaleApplied;
        private float _renderScaleBefore;
        private float _renderScaleWritten;

        private bool _windowApplied;
        private FullScreenMode _windowModeWritten;
        private int _widthWritten;
        private int _heightWritten;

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

            var renderScale = Mathf.Clamp(
                _playerSettings.RenderScale * settings.RenderScale,
                LevelPlayerSettings.MinRenderScale, LevelPlayerSettings.MaxRenderScale);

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

            var width = settings.HasResolution() ? settings.ResolutionWidth : Screen.width;
            var height = settings.HasResolution() ? settings.ResolutionHeight : Screen.height;

            if (_windowApplied
                && mode == _windowModeWritten
                && width == _widthWritten
                && height == _heightWritten) return;

            // Nothing to do at boot when the window already is what the settings ask for - and at
            // boot it usually is, since the mode's default is what ProjectSettings itself ships.
            if (!_windowApplied
                && mode == Screen.fullScreenMode
                && width == Screen.width
                && height == Screen.height)
            {
                _windowApplied = true;
                _windowModeWritten = mode;
                _widthWritten = width;
                _heightWritten = height;
                return;
            }

            Screen.SetResolution(width, height, mode);

            _windowApplied = true;
            _windowModeWritten = mode;
            _widthWritten = width;
            _heightWritten = height;

            BHLogger.Log<DisplayApplier>($"Set window: {width}x{height} {mode}");
        }
    }
}
