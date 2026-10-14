using System;
using BH.Services.Root.Services;
using BH.Services.Root.Views;
using BH.Services.Shared;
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
        private readonly Button _sandbox;
        private readonly Button _avatar;
        private readonly Button _achievements;
        private readonly Button _settings;

        // The corner button is outside the safe area (safe-area-ignore) so a thumb reaches it; the glyph is
        // padded back in. It opens the same confirmation Cancel does: a curved phone's corner gets brushed.
        private readonly Button _quit;
        
        public StartMenuView(KeybindingsService keybindings, ScopeManager scopeManager, VisualElement root) : base(root)
        {
            _keybindings = keybindings;
            _scopeManager = scopeManager;
            
            _story = Root.Q<Button>("story");
            _levels = Root.Q<Button>("levels");
            _multiplayer = Root.Q<Button>("multiplayer");
            _editor = Root.Q<Button>("editor");
            _sandbox = Root.Q<Button>("sandbox");
            _avatar = Root.Q<Button>("avatar");
            _achievements = Root.Q<Button>("achievements");
            _settings = Root.Q<Button>("settings");
            _quit = Root.Q<Button>("quit");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _story.RegisterCallback<ClickEvent>(OpenStory);
            _levels.RegisterCallback<ClickEvent>(OpenLevels);
            _multiplayer.RegisterCallback<ClickEvent>(OpenMultiplayer);
            _editor.RegisterCallback<ClickEvent>(OpenEditor);
            _sandbox.RegisterCallback<ClickEvent>(OpenSandbox);
            _avatar.RegisterCallback<ClickEvent>(OpenAvatar);
            _achievements.RegisterCallback<ClickEvent>(OpenAchievements);
            _settings.RegisterCallback<ClickEvent>(OpenSettings);
            _quit.RegisterCallback<ClickEvent>(OpenQuit);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _story.UnregisterCallback<ClickEvent>(OpenStory);
            _levels.UnregisterCallback<ClickEvent>(OpenLevels);
            _multiplayer.UnregisterCallback<ClickEvent>(OpenMultiplayer);
            _editor.UnregisterCallback<ClickEvent>(OpenEditor);
            _sandbox.UnregisterCallback<ClickEvent>(OpenSandbox);
            _avatar.UnregisterCallback<ClickEvent>(OpenAvatar);
            _achievements.UnregisterCallback<ClickEvent>(OpenAchievements);
            _settings.UnregisterCallback<ClickEvent>(OpenSettings);
            _quit.UnregisterCallback<ClickEvent>(OpenQuit);
        }

        private IDisposable _cancelDisposable;
        protected override void ShowImpl()
        {
            base.ShowImpl();
            _cancelDisposable = _keybindings.SubscribeCancelWindow(OpenCancelWindow);
        }
        protected override void HideImpl()
        {
            base.HideImpl();
            _cancelDisposable?.Dispose();
        }

        private void OpenCancelWindow()
        {
            Manager.Show<ExitGameView>();
        }
        private void OpenQuit(ClickEvent e)
        {
            OpenCancelWindow();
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
        private void OpenSandbox(ClickEvent e)
        {
            _scopeManager.Load("Sandbox");
        }
        private void OpenAvatar(ClickEvent e)
        {
            _scopeManager.Load("AvatarHub");
        }
        private void OpenAchievements(ClickEvent e)
        {
            Manager.Show<AchievementsView>();
        }
        private void OpenSettings(ClickEvent e)
        {
            Manager.Show<SettingsView>();
        }
    }
}