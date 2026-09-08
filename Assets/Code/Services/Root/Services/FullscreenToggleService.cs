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
    // F11, EVERYWHERE THE GAME HAS A WINDOW. It is app-wide rather than per screen for the reason
    // the panel and KeybindingsService are: the thing it acts on is the window the whole game is
    // drawn in, which outlives every screen swap, and a player who learns the key on the menu must
    // find it in a run and in the editor.
    //
    // "ONLY WHERE IT MAKES SENSE" IS ONE QUESTION AND IT IS ASKED ONCE, at Initialize:
    // DisplayModeUtils.HonoursWindowSettings, which is already what greys the whole Display group on
    // the settings screen. On a phone there is one window and it is the screen; on WebGL the browser
    // owns F11 and will not give it back. Neither platform SUBSCRIBES at all, so the shortcut is not
    // "bound and silently inert" there - nothing is listening, and the row in Settings > Keybindings
    // is the same row that describes every other desktop-only affordance.
    //
    // IT WRITES THE SETTING, NEVER Screen.fullScreen, and that is the load-bearing decision here.
    // DisplayApplier is the only writer of the window (its own header says so) and it compares what
    // it is asked for against what the window IS - so a poke at the engine behind its back would be
    // undone by the next unrelated settings change, and the dropdown on the settings screen would
    // have been describing a window that no longer existed in the meantime. Changing the setting
    // instead makes the toggle exactly the gesture the dropdown is, spelled with one key.
    //
    // IT REMEMBERS BOTH SIDES, so F11 twice puts a player back where they started. Coming out of
    // ExclusiveFullScreen returns to ExclusiveFullScreen rather than to the generic borderless one,
    // and a maximised window comes back maximised. The memory is SESSION-ONLY and deliberately not
    // persisted: it describes a gesture in progress, not a preference, and the preference is the
    // setting itself - which is saved, since a window mode chosen with F11 is as much a choice as
    // one picked from the dropdown.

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

        // THE DECISION AND THE MEMORY, kept static and out of the engine so it can be exercised
        // without a window - the same reason InputPlatformRules takes its platform as an argument.
        // Both sides are written on every press, not only the side being left: a mode changed from
        // the dropdown between two presses has to be what F11 comes back to.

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
