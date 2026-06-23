using BH.Services.Root;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.Views;
using SimpleUITK;
using UnityEngine.UIElements;

namespace BH.Services.Game.Views
{
    public class GameResultView : View
    {
        private readonly PlayerService _service;
        private readonly GameCycleService _levelService;
        private readonly ScopeManager _scopeManager;

        private readonly Label _statusText;
        private readonly Button _restart;
        private readonly Button _settings;
        private readonly Button _exit;
        
        public GameResultView(PlayerService service, GameCycleService levelService,
            ScopeManager scopeManager, VisualElement root) : base(root)
        {
            _service = service;
            _levelService = levelService;
            _scopeManager = scopeManager;

            _statusText = root.Q<Label>("status-text");
            _restart = root.Q<Button>("restart");
            _settings = root.Q<Button>("settings");
            _exit = root.Q<Button>("exit");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            
            _restart.RegisterCallback<ClickEvent>(Restart);
            _settings.RegisterCallback<ClickEvent>(Settings);
            _exit.RegisterCallback<ClickEvent>(Exit);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            
            _restart.UnregisterCallback<ClickEvent>(Restart);
            _settings.UnregisterCallback<ClickEvent>(Settings);
            _exit.UnregisterCallback<ClickEvent>(Exit);
        }

        protected override void ShowImpl()
        {
            base.ShowImpl();

            _statusText.text = _levelService.IsAlive ? "Win" : "Lose";
        }

        private void Restart(ClickEvent e)
        {
            Manager.Show<GameView>();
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