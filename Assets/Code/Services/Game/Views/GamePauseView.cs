using System;
using BH.GamePlayer.Models;
using BH.Services.Root;
using BH.Services.Root.Services;
using BH.Services.Root.Views;
using BH.Services.Shared;
using BH.Services.Shared.Utils;
using BH.Shared.Extensions;
using SimpleUITK;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace BH.Services.Game.Views
{
    public class GamePauseView : View
    {
        private readonly GameData _gameData;
        private readonly PlayerService _service;
        private readonly KeybindingsService _keybindings;
        private readonly ScopeManager _scopeManager;

        private readonly Label _pauseTitle;
        private readonly Button _close;
        private readonly Button _continue;
        private readonly Button _restart;
        private readonly Button _settings;
        private readonly Button _backToMenu;
        private readonly Button _backToEditor;
        private readonly Button _exitGame;

        // The dim area around the window is its own element here, a SIBLING of the window rather than
        // its parent - so this is what a press outside the pause menu lands on.
        private readonly VisualElement _overlay;

        private IDisposable _backdrop;

        public GamePauseView(GameData gameData, PlayerService service, KeybindingsService keybindings,
            ScopeManager scopeManager, VisualElement root) : base(root, ManagedMode.View)
        {
            _gameData = gameData;
            _service = service;
            _keybindings = keybindings;
            _scopeManager = scopeManager;

            _overlay = root.Q<VisualElement>("overlay");
            _pauseTitle = root.Q<Label>("pause-title");
            _close = root.Q<Button>("close");
            _continue = root.Q<Button>("continue");
            _restart = root.Q<Button>("restart");
            _settings = root.Q<Button>("settings");
            _backToMenu = root.Q<Button>("back-to-menu");
            _backToEditor = root.Q<Button>("back-to-editor");
            _exitGame = root.Q<Button>("exit-game");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _close.RegisterCallback<ClickEvent>(Continue);
            _continue.RegisterCallback<ClickEvent>(Continue);
            _restart.RegisterCallback<ClickEvent>(Restart);
            _settings.RegisterCallback<ClickEvent>(Settings);
            _backToMenu.RegisterCallback<ClickEvent>(BackToMenu);
            _backToEditor.RegisterCallback<ClickEvent>(BackToEditor);
            _exitGame.RegisterCallback<ClickEvent>(ExitGame);
            _backdrop = _overlay.SubscribeBackdropClose(Resume);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _close.UnregisterCallback<ClickEvent>(Continue);
            _continue.UnregisterCallback<ClickEvent>(Continue);
            _restart.UnregisterCallback<ClickEvent>(Restart);
            _settings.UnregisterCallback<ClickEvent>(Settings);
            _backToMenu.UnregisterCallback<ClickEvent>(BackToMenu);
            _backToEditor.UnregisterCallback<ClickEvent>(BackToEditor);
            _exitGame.UnregisterCallback<ClickEvent>(ExitGame);
            _backdrop?.Dispose();
        }

        private IDisposable _cancelDisposable;
        protected override void ShowImpl()
        {
            base.ShowImpl();
            _cancelDisposable = _keybindings.SubscribeCancel(Close);
            
            var source = _gameData.PlayerInfo.Initialized ? _gameData.PlayerInfo.LaunchSource : LaunchSource.Unknown;
            _backToMenu.style.display = source == LaunchSource.Menu ? DisplayStyle.Flex : DisplayStyle.None;
            _backToEditor.style.display = source == LaunchSource.Editor ? DisplayStyle.Flex : DisplayStyle.None;
            _exitGame.style.display = source == LaunchSource.Unknown ? DisplayStyle.Flex : DisplayStyle.None;
        }
        protected override void HideImpl()
        {
            base.HideImpl();
            _cancelDisposable?.Dispose();
        }

        private void Close(InputAction.CallbackContext ctx) => Resume();
        private void Continue(ClickEvent e) => Resume();
        private void Resume()
        {
            Hide();
            _service.Resume();
        }
        private void Restart(ClickEvent e)
        {
            Hide();
            _service.Restart();
        }
        private void Settings(ClickEvent e)
        {
            Manager.Show<SettingsView>();
        }
        private void BackToMenu(ClickEvent e)
        {
            _gameData.ClearPlayerInfo();
            _scopeManager.Load("Menu");
        }
        private void BackToEditor(ClickEvent e)
        {
            // PlayerInfo.LaunchSource must stay Editor here - EditorEntryPoint reads it to resume
            // the same level straight into EditorView instead of showing the level picker.
            _scopeManager.Load("Editor");
        }
        private async void ExitGame(ClickEvent e)
        {
            _gameData.ClearPlayerInfo();
            await ApplicationUtils.QuitAsync();
        }
    }
}