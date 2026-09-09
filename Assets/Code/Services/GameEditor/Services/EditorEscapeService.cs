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
    // THE WAY OUT OF THE EDITOR FOR SOMEBODY HOLDING A GAMEPAD, and it exists because there was
    // none. Leaving is `_scopeManager.Load("Menu")` behind the Quit button inside
    // `EditorSettingsView`/`LevelSettingsView`, and both of those are opened by a toolbar button
    // with a pointer. The editor deliberately kills focus navigation (`EditorScope.ConfigureUI`
    // calls `UIFocusUtils.DisableFocusNavigation`, because `RawView` and `FrameHierarchyView` handle
    // the arrows themselves), so a player who picked "Editor" from the menu with a pad arrived
    // somewhere with no reachable exit at all.
    //
    // What it does NOT do is make the editor navigable. It opens the one screen that already holds
    // Quit; that screen carries `nav-layer`, so navigation comes alive under it and nowhere else -
    // see the exception in `UIFocusUtils.OnNavigationMove`.
    //
    // TWO GESTURES, and the second is not redundant. Back is the obvious one and costs nothing, but
    // it is also what every open panel and every mode consumes first, so on a busy screen it may
    // never reach here. Start is what a console player presses to find a way out, it is bound to
    // nothing else in this project, and it is unconditional.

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

        // ANYTHING ELSE OPEN GETS THE PRESS. This is an OBSERVER of Back rather than something Back
        // closes (`SubscribeCancelWindow`), so it sees every press including the ones a window is
        // about to answer, and it has to decline all of those itself. Two questions, because
        // neither covers the other: `HasCancelWindow` is exactly "something is claiming Back", and
        // `ActiveLayer` catches the surfaces that carry `nav-layer` without subscribing to Back at
        // all - the context menu and the confirmation windows. The layer is sampled from the
        // PREVIOUS frame's walk, so one closed during this very press still counts as open.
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