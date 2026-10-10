using System;
using BH.SDK.Models.Enums.Controls;
using BH.Services.GameEditor.Views;
using BH.Services.Root.Services;
using BH.Services.Root.Utils;
using BH.Services.Shared;
using BH.Services.Shared.Controls;
using BH.Services.Shared.Utils;
using SimpleUITK;
using UniRx;
using UnityEngine.InputSystem;
using VContainer.Unity;

namespace BH.Services.GameEditor.Services
{
    // The way out of the editor for a gamepad: focus navigation is off here (EditorScope.ConfigureUI), so
    // Quit was unreachable. This opens the screen holding Quit (nav-layer, UIFocusUtils.OnNavigationMove).
    // Two gestures: Back is consumed first by panels and modes; Start is bound to nothing else.

    /// <summary>
    /// Opens the editor's settings screen - the one holding Quit - when a player with a gamepad has
    /// no other way to leave.
    /// </summary>
    public class EditorEscapeService : IInitializable, ITickable, IDisposable
    {
        private readonly CompositeDisposable _disposables = new();

        private readonly KeybindingsService _keybindings;
        private readonly ViewManager _viewManager;
        private readonly ScreenPanel _panel;
        private readonly UINavigationService _navigation;

        public EditorEscapeService(KeybindingsService keybindings, ViewManager viewManager,
            ScreenPanel panel, UINavigationService navigation)
        {
            _keybindings = keybindings;
            _viewManager = viewManager;
            _panel = panel;
            _navigation = navigation;
        }

        public void Initialize()
        {
            _keybindings.SubscribeCancel(OnCancel).AddTo(_disposables);
        }

        public void Tick()
        {
            var pad = Gamepad.current;
            if (pad == null) return;

            if (ControlBindings.WasPressed(GamepadButtonMask.Start, pad)) Open();
        }

        public void Dispose() => _disposables.Dispose();

        // Anything else open gets the press. This OBSERVES Back (SubscribeCancelWindow), so it declines
        // itself: HasCancelWindow = something claims Back; ActiveLayer = nav-layer surfaces that do not
        // (context menu, confirmations), sampled from the PREVIOUS frame's walk.
        private void OnCancel()
        {
            if (_keybindings.HasCancelWindow) return;
            if (_navigation.ActiveLayer != null) return;
            if (UIFocusUtils.IsEditingText(_panel.Root)) return;

            Open();
        }

        // The editor's own settings screen rather than the level's: it is the one that exists with
        // no level open, and `EditorEntryPoint` already shows it on a cold entry for that reason.
        // Showing an already-shown view is a no-op in `ViewManager`, so a second press is harmless.
        private void Open()
        {
            if (_viewManager.IsVisible<EditorSettingsView>()) return;
            if (_viewManager.IsVisible<LevelSettingsView>()) return;

            _viewManager.Show<EditorSettingsView>();
        }
    }
}