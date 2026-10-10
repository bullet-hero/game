using System;
using System.Threading;
using BH.Core.Models.Controls;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Settings;
using BH.Services.Shared;
using BH.Services.Shared.Controls;
using BH.Services.Shared.Keybindings;
using BH.Shared.Async;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using UniRx;
using VContainer.Unity;

namespace BH.Services.Root.Services
{
    // App-wide, bound only where HonoursWindowSettings holds. It writes the SETTING, never
    // Screen.fullScreen, and remembers both sides for the session: Docs/Architecture/WINDOW_AND_DISPLAY.md.

    /// <summary> Binds <see cref="ShortcutId.ToggleFullscreen"/> to the player's window-mode
    /// setting, on the platforms that have a window to toggle. </summary>
    public class FullscreenToggleService : IInitializable, IDisposable
    {
        private readonly KeybindingsService _keybindings;
        private readonly GameData _gameData;
        private readonly ControlService _controls;
        private readonly FileLoaderService _fileLoader;

        private readonly AsyncRunner _saveRunner;
        private readonly Subject<WindowMode> _toggled = new();

        private IDisposable _subscription;

        // The two halves of the gesture, seeded with what the game ships so the very first press
        // has an answer whichever side the player starts on.
        private WindowMode _fullScreen = WindowMode.FullScreenWindow;
        private WindowMode _windowed = WindowMode.Windowed;

        public FullscreenToggleService(KeybindingsService keybindings, GameData gameData,
            ControlService controls, FileLoaderService fileLoader)
        {
            _keybindings = keybindings;
            _gameData = gameData;
            _controls = controls;
            _fileLoader = fileLoader;

            _saveRunner = new AsyncRunner(Save);
        }

        /// <summary> Fires when the key actually moved the window mode. The settings screen listens
        /// so its own dropdown does not go stale under a player who presses F11 while it is
        /// open. </summary>
        public IObservable<WindowMode> Toggled => _toggled;

        public void Initialize()
        {
            if (!DisplayModeUtils.HonoursWindowSettings(_controls.Platform)) return;

            _subscription = _keybindings.On(ShortcutId.ToggleFullscreen).Subscribe(_ => Toggle());
        }

        public void Dispose()
        {
            _subscription?.Dispose();
            _saveRunner.Dispose();

            _toggled.OnCompleted();
            _toggled.Dispose();
        }

        // Static so it is testable without a window. Both sides are written on every press, so a mode
        // changed from the dropdown between presses is what F11 returns to.

        /// <summary> The mode a press moves to, updating whichever half of the pair the current mode
        /// belongs to. </summary>
        public static WindowMode Next(WindowMode current, ref WindowMode fullScreen, ref WindowMode windowed)
        {
            if (DisplayModeUtils.CoversDisplay(current))
            {
                fullScreen = current;
                return windowed;
            }

            windowed = current;
            return fullScreen;
        }

        private void Toggle()
        {
            var display = _gameData.Settings?.Graphics?.Display;
            if (display == null) return;

            var current = display.WindowMode;
            var next = Next(current, ref _fullScreen, ref _windowed);
            if (next == current) return;

            display.WindowMode = next;

            // The change lands NOW - SettingsApplier is on this event and hands DisplayApplier the
            // whole group - and the file catches up when the debounce elapses. A window that waited
            // for the disk to answer a key press would be the wrong way round.
            _gameData.SettingsChanged();
            _saveRunner.CallAsync();
            _toggled.OnNext(next);

            BHLogger.Log<FullscreenToggleService>($"Toggled window mode: {current} -> {next}");
        }

        // The same debounced write the settings screen makes, against the same file and the same
        // model - which is what keeps a mode toggled with F11 and one picked from the dropdown a
        // single kind of change rather than two.
        private async UniTask Save(CancellationToken token)
        {
            await _fileLoader.DebounceSave(BasePathType.PersistentData, FileNames.SettingsFileName,
                _gameData.Settings, token: token);
        }
    }
}
