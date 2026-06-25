using System;
using BH.Services.Root;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.Views;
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
        private readonly Button _exit;
        
        public GamePauseView(GameData gameData, PlayerService service, KeybindingsService keybindings,
            ScopeManager scopeManager, VisualElement root) : base(root, ManagedMode.View)
        {
            _gameData = gameData;
            _service = service;
            _keybindings = keybindings;
            _scopeManager = scopeManager;
            
            _pauseTitle = root.Q<Label>("pause-title");
            _close = root.Q<Button>("close");
            _continue = root.Q<Button>("continue");
            _restart = root.Q<Button>("restart");
            _settings = root.Q<Button>("settings");
            _exit = root.Q<Button>("exit");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _close.RegisterCallback<ClickEvent>(Continue);
            _continue.RegisterCallback<ClickEvent>(Continue);
            _restart.RegisterCallback<ClickEvent>(Restart);
            _settings.RegisterCallback<ClickEvent>(Settings);
            _exit.RegisterCallback<ClickEvent>(Exit);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _close.UnregisterCallback<ClickEvent>(Continue);
            _continue.UnregisterCallback<ClickEvent>(Continue);
            _restart.UnregisterCallback<ClickEvent>(Restart);
            _settings.UnregisterCallback<ClickEvent>(Settings);
            _exit.UnregisterCallback<ClickEvent>(Exit);
        }
        
        private IDisposable _cancelDisposable;
        protected override void ShowImpl()
        {
            base.ShowImpl();
            _cancelDisposable = _keybindings.SubscribeCancel(Close);
        }
        protected override void HideImpl()
        {
            base.HideImpl();
            _cancelDisposable?.Dispose();
        }

        private void Close(InputAction.CallbackContext ctx)
        {
            Hide();
            _service.Resume();
        }
        private void Continue(ClickEvent e)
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
        private void Exit(ClickEvent e)
        {
            _scopeManager.Load("Menu");
        }
    }
}