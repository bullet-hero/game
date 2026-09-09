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
    // THE WINDOW IS COMPARED AGAINST THE WINDOW, never against what this class last wrote.
    // `resizableWindow` and `allowFullscreenSwitch` are both on in ProjectSettings, so the player
    // moves the window without asking us - a drag of its corner, Alt+Enter - and a cache of our own
    // writes then describes a window that no longer exists. Applying the same setting afterwards did
    // nothing at all, which is what "the resolution setting does not work" was: the setting was
    // right and the comparison was against a stale memory of it.
    //
    // The memory is still needed for the case where the write does not LAND: Screen reports the old
    // size until the frame after SetResolution, and the Editor ignores the call outright. So a
    // request is repeated only once the window has actually MOVED since it was made - hence two
    // triples rather than one, what was asked for and what the window looked like when it was asked.
    //
    // A MODE THAT COVERS THE DISPLAY IS ALWAYS THE DISPLAY'S OWN RESOLUTION, authored or not
    // (DisplayModeUtils.CoversDisplay) - the stored pair describes a WINDOW, and such a mode has no
    // window to describe. Reading Screen.width instead answers with the size of the window at that
    // moment, so switching a small window to full screen asked for a small backbuffer stretched over
    // the whole display; reading the AUTHORED pair there did the same thing on purpose, which is
    // what left F11 on a letterboxed 640x480. Fewer pixels on a full screen is RenderScale's
    // question, and it is answered a few lines below. See ResolveSize.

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

        // EVERY WRITE OF THE WINDOW BUMPS THIS, and it exists for one reader: WindowSizeRecorder,
        // which has to tell a window the PLAYER moved from one this class just moved. The call lands
        // a frame later, so a reader comparing sizes alone would see our own write settle and store
        // it as a choice - which is how leaving full screen once taught the game that the player's
        // window was the size of their display.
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

        // THE MODE IS ASKED FIRST, AND THE AUTHORED SIZE SECOND, which is the reverse of what this
        // did. The stored resolution describes A WINDOW - it is what the player dragged the window
        // to, or picked for it - and a mode that COVERS THE DISPLAY has no window to size: its
        // resolution is the display's, and nothing else is a legal answer. Reading the authored pair
        // there is what put a 640x480 backbuffer on a full screen, which is the letterboxed, blurry
        // frame that F11 produced and which no amount of leaving and re-entering could clear.
        //
        // The player is not losing a control by this: rendering a full screen at fewer pixels is
        // UserSettings.Graphics.Display.RenderScale, which this same class owns and which composes
        // with the device's own - see the header. A resolution and a render scale are two different
        // questions and only one of them is about the window.
        //
        // A display reporting nothing, which happens while a mode switch is in flight, must not
        // become a 0x0 request: the window's own size is the fallback, exactly as it was before.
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

        // Both halves move together: what was asked for, and what the window looked like when it was
        // asked. Screen is read here rather than after SetResolution has landed on purpose - the
        // call takes effect a frame later, so this really is the "before" state, and it is what
        // tells a window the player moved apart from one that has simply not caught up yet.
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
