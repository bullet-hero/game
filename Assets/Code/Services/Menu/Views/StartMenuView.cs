using System;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.Views;
using SimpleUITK;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace BH.Services.Menu.Views
{
    public class StartMenuView : View
    {
        private readonly KeybindingsService _keybindings;
        private readonly ScopeManager _scopeManager;
        
        private readonly Button _story;
        private readonly Button _levels;
        private readonly Button _multiplayer;
        private readonly Button _editor;
        private readonly Button _settings;
        
        public StartMenuView(KeybindingsService keybindings, ScopeManager scopeManager, VisualElement root) : base(root)
        {
            _keybindings = keybindings;
            _scopeManager = scopeManager;
            
            _story = Root.Q<Button>("story");
            _levels = Root.Q<Button>("levels");
            _multiplayer = Root.Q<Button>("multiplayer");
            _editor = Root.Q<Button>("editor");
            _settings = Root.Q<Button>("settings");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _story.RegisterCallback<ClickEvent>(OpenStory);
            _levels.RegisterCallback<ClickEvent>(OpenLevels);
            _multiplayer.RegisterCallback<ClickEvent>(OpenMultiplayer);
            _editor.RegisterCallback<ClickEvent>(OpenEditor);
            _settings.RegisterCallback<ClickEvent>(OpenSettings);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _story.UnregisterCallback<ClickEvent>(OpenStory);
            _levels.UnregisterCallback<ClickEvent>(OpenLevels);
            _multiplayer.UnregisterCallback<ClickEvent>(OpenMultiplayer);
            _editor.UnregisterCallback<ClickEvent>(OpenEditor);
            _settings.UnregisterCallback<ClickEvent>(OpenSettings);
        }

        private IDisposable _cancelDisposable;
        protected override void ShowImpl()
        {
            base.ShowImpl();
            _cancelDisposable = _keybindings.SubscribeCancel(OpenCancelWindow);
        }
        protected override void HideImpl()
        {
            base.HideImpl();
            _cancelDisposable?.Dispose();
        }

        private void OpenCancelWindow(InputAction.CallbackContext ctx)
        {
            Manager.Show<ExitGameView>();
        }
        private void OpenStory(ClickEvent e)
        {
            
        }
        private void OpenLevels(ClickEvent e)
        {
            Manager.Show<LevelsView>();
        }
        private void OpenMultiplayer(ClickEvent e)
        {
            
        }
        private void OpenEditor(ClickEvent e)
        {
            _scopeManager.Load("Editor");
        }
        private void OpenSettings(ClickEvent e)
        {
            Manager.Show<SettingsView>();
        }
    }
}