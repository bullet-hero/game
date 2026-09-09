using System;
using System.Threading;
using BH.Core.Models.Controls;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Settings;
using BH.SDK.Models.SettingGroups.Graphics;
using BH.Services.Shared;
using BH.Services.Shared.Controls;
using BH.Shared.Async;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using UnityEngine;
using VContainer.Unity;

namespace BH.Services.Root.Services
{
    // A WINDOW THE PLAYER DRAGGED IS A CHOICE, and until this existed it was the one display choice
    // the game threw away: the size setting could only ever be one of the rows the resolution
    // dropdown offered, so a window sized by hand survived exactly until something re-applied the
    // settings and put the stored numbers back. This records what the window IS, so the two agree.
    //
    // IT WRITES THE SETTING AND NEVER THE WINDOW, which is the same division of labour
    // FullscreenToggleService keeps: DisplayApplier is the only writer of Screen, and it compares
    // what it is asked for against what the window already is. That comparison is also what makes
    // this safe to feed back through OnSettingsChanged - the value written here is BY CONSTRUCTION
    // what the window already measures, so the apply that follows takes its early exit and calls
    // Screen.SetResolution not at all.
    //
    // THREE GATES, AND EACH ONE ANSWERS A DIFFERENT QUESTION.
    // - The PLATFORM: DisplayModeUtils.HonoursWindowSettings, the same gate DisplayApplier's own
    //   ApplyWindow, FullscreenToggleService and the settings rows use. A phone has one window and
    //   it is the screen, so without this every rotation would write the screen's size into
    //   settings.json and save it.
    // - The MODE, read off the ENGINE rather than off the setting: only a window has a size the
    //   player owns, and neither full-screen mode does - theirs is the display's. A MAXIMIZED window
    //   counts as a window here, because the setting has no maximized member any more (see
    //   WindowMode) and DisplayModeUtils.FromUnity reports it as Windowed: maximizing IS how a
    //   player asks for a window the size of their work area, and that is a size worth keeping.
    // - STILLNESS: a drag of a window corner produces a new size every frame, and a write per frame
    //   would be a save per frame. The size has to stop moving first.
    //
    // IT NEVER WRITES THE MODE, and with the maximized member gone there is nothing left for it to
    // write: dragging can only ever produce a window, and a window is what the setting already says.
    // Full screen is reached from the dropdown or from F11, both of which write the setting
    // themselves (FullscreenToggleService), and a mode switch is in flight for several frames during
    // which the engine reports Windowed - so a recorder that wrote modes would cancel the very F11
    // the player just pressed.
    //
    // AND IT IGNORES ITS OWN SIDE OF THE CONVERSATION. DisplayApplier.WriteRevision moves on every
    // Screen.SetResolution, and that resets the stillness timer here: the call lands a frame later,
    // so a recorder watching sizes alone would watch OUR write settle and store it as a choice.
    // Leaving full screen once was enough to teach the game that the player's window was the size of
    // their display.

    /// <summary> Stores the size of a window the player resized by hand, so it survives the next
    /// time the display settings are applied. Desktop only. </summary>
    public class WindowSizeRecorder : ITickable, IDisposable
    {
        /// <summary> How long the window has to hold still before its size is taken as a choice
        /// rather than as a frame of a drag. Real seconds - a paused level still resizes. </summary>
        public const float StillnessSeconds = 0.4f;

        private readonly GameData _gameData;
        private readonly ControlService _controls;
        private readonly FileLoaderService _fileLoader;
        private readonly DisplayApplier _display;

        private readonly AsyncRunner _saveRunner;

        private bool _honours;
        private int _width;
        private int _height;
        private int _revision;
        private float _still;

        public WindowSizeRecorder(GameData gameData, ControlService controls, FileLoaderService fileLoader,
            DisplayApplier display)
        {
            _gameData = gameData;
            _controls = controls;
            _fileLoader = fileLoader;
            _display = display;

            _saveRunner = new AsyncRunner(Save);
        }

        public void Dispose() => _saveRunner.Dispose();

        // THE DECISION, KEPT PURE AND OUT OF THE ENGINE so it can be exercised with no window at all
        // - the same shape FullscreenToggleService.Next and InputPlatformRules keep. Everything the
        // answer depends on is an argument, including the platform.

        /// <summary> Whether a window measuring <paramref name="width"/> x <paramref name="height"/>
        /// is a size worth storing over <paramref name="storedWidth"/> x
        /// <paramref name="storedHeight"/>. </summary>
        public static bool ShouldRecord(PlatformKind platform, WindowMode observedMode,
            int width, int height, int storedWidth, int storedHeight)
        {
            if (!DisplayModeUtils.HonoursWindowSettings(platform)) return false;
            if (observedMode != WindowMode.Windowed) return false;

            // A window with no area is a minimized one, and its size describes nothing.
            if (width <= DisplayGraphicsSettings.NativeResolution) return false;
            if (height <= DisplayGraphicsSettings.NativeResolution) return false;

            return width != storedWidth || height != storedHeight;
        }

        public void Tick()
        {
            // Resolved once and then never asked again: the platform cannot change inside a session,
            // and ControlService resolves it through UnityEngine.Device so the Device Simulator is
            // honoured - see the Screen orientation section of the root CLAUDE.md.
            if (!_honours)
            {
                _honours = DisplayModeUtils.HonoursWindowSettings(_controls.Platform);
                if (!_honours) return;
            }

            var width = Screen.width;
            var height = Screen.height;
            var revision = _display.WriteRevision;

            if (width != _width || height != _height || revision != _revision)
            {
                _width = width;
                _height = height;
                _revision = revision;
                _still = 0f;
                return;
            }

            // Already recorded, or never moved. Not reset to zero: a window that is simply sitting
            // there must not re-enter the branch below every StillnessSeconds.
            if (_still > StillnessSeconds) return;

            _still += Time.unscaledDeltaTime;
            if (_still <= StillnessSeconds) return;

            Record(width, height);
        }

        private void Record(int width, int height)
        {
            var display = _gameData.Settings?.Graphics?.Display;
            if (display == null) return;

            var observed = DisplayModeUtils.FromUnity(Screen.fullScreenMode);
            if (!ShouldRecord(_controls.Platform, observed, width, height,
                    display.ResolutionWidth, display.ResolutionHeight)) return;

            display.ResolutionWidth = width;
            display.ResolutionHeight = height;

            // The same pair every other writer of this file makes: the model now, the disk when the
            // debounce elapses. DisplayApplier is on the other end of SettingsChanged and will
            // compare these numbers against the window they were just read from, so nothing moves.
            _gameData.SettingsChanged();
            _saveRunner.CallAsync();

            BHLogger.Log<WindowSizeRecorder>($"Recorded window size: {width}x{height}");
        }

        private async UniTask Save(CancellationToken token)
        {
            await _fileLoader.DebounceSave(BasePathType.PersistentData, FileNames.SettingsFileName,
                _gameData.Settings, token: token);
        }
    }
}
