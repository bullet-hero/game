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
    // Records a window the player dragged into the SETTING, never the window and never the mode; gated
    // by platform, engine mode and stillness, and ignoring DisplayApplier.WriteRevision (its own writes).
    // Docs/Architecture/WINDOW_AND_DISPLAY.md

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
