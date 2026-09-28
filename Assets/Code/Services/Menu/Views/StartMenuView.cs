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
        private readonly Button _quickSetup;
        private readonly Button _settings;

        // THE CORNER BUTTON, and it is deliberately outside the safe area. It is marked
        // safe-area-ignore in the markup so SafeAreaService leaves it at the physical corner,
        // where a thumb reaches without looking; the glyph inside it is padded back in so the
        // cross itself stays fully visible on a curved screen. Hit area and artwork are two
        // different rectangles here, and that is the point.
        //
        // It opens the same confirmation Cancel does rather than quitting outright, for the
        // reason it sits where it sits: a button in the corner of a curved phone is a button
        // that gets brushed.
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
            _quickSetup = Root.Q<Button>("quick-setup");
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
            _quickSetup.RegisterCallback<ClickEvent>(OpenQuickSetup);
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
            _quickSetup.UnregisterCallback<ClickEvent>(OpenQuickSetup);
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
        private void OpenQuickSetup(ClickEvent e)
        {
            Manager.Show<QuickSetupView>();
        }
        private void OpenSettings(ClickEvent e)
        {
            Manager.Show<SettingsView>();
        }
    }
}