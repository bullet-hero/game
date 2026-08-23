using BH.GamePlayer.Models;
using BH.Services.Root;
using BH.Services.Root.Services;
using BH.Services.Root.Views;
using BH.Services.Shared;
using BH.Services.Shared.Utils;
using SimpleUITK;
using UnityEngine.UIElements;
using BH.Shared.Localization;

namespace BH.Services.Game.Views
{
    public class GameResultView : View
    {
        private readonly GameData _gameData;
        private readonly PlayerService _service;
        private readonly GameCycleService _levelService;
        private readonly ScopeManager _scopeManager;

        private readonly Label _statusText;
        private readonly Button _restart;
        private readonly Button _settings;
        private readonly Button _backToMenu;
        private readonly Button _backToEditor;
        private readonly Button _exitGame;

        private readonly ILocalizedText _text;

        public GameResultView(GameData gameData, PlayerService service, GameCycleService levelService,
            ScopeManager scopeManager, ILocalizedText text, VisualElement root) : base(root)
        {
            _text = text;
            _gameData = gameData;
            _service = service;
            _levelService = levelService;
            _scopeManager = scopeManager;

            _statusText = root.Q<Label>("status-text");
            _restart = root.Q<Button>("restart");
            _settings = root.Q<Button>("settings");
            _backToMenu = root.Q<Button>("back-to-menu");
            _backToEditor = root.Q<Button>("back-to-editor");
            _exitGame = root.Q<Button>("exit-game");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            _restart.RegisterCallback<ClickEvent>(Restart);
            _settings.RegisterCallback<ClickEvent>(Settings);
            _backToMenu.RegisterCallback<ClickEvent>(BackToMenu);
            _backToEditor.RegisterCallback<ClickEvent>(BackToEditor);
            _exitGame.RegisterCallback<ClickEvent>(ExitGame);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();

            _restart.UnregisterCallback<ClickEvent>(Restart);
            _settings.UnregisterCallback<ClickEvent>(Settings);
            _backToMenu.UnregisterCallback<ClickEvent>(BackToMenu);
            _backToEditor.UnregisterCallback<ClickEvent>(BackToEditor);
            _exitGame.UnregisterCallback<ClickEvent>(ExitGame);
        }

        protected override void ShowImpl()
        {
            base.ShowImpl();

            _statusText.text = _text.Get(_levelService.IsAlive
                ? "game_game-result_win"
                : "game_game-result_lose");

            // See GamePauseView.ShowImpl - same LaunchSource-driven single-button pattern.
            var source = _gameData.PlayerInfo.Initialized ? _gameData.PlayerInfo.LaunchSource : LaunchSource.Unknown;
            _backToMenu.style.display = source == LaunchSource.Menu ? DisplayStyle.Flex : DisplayStyle.None;
            _backToEditor.style.display = source == LaunchSource.Editor ? DisplayStyle.Flex : DisplayStyle.None;
            _exitGame.style.display = source == LaunchSource.Unknown ? DisplayStyle.Flex : DisplayStyle.None;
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
        private void BackToMenu(ClickEvent e)
        {
            _gameData.ClearPlayerInfo();
            _scopeManager.Load("Menu");
        }
        private void BackToEditor(ClickEvent e)
        {
            _scopeManager.Load("Editor");
        }
        private async void ExitGame(ClickEvent e)
        {
            _gameData.ClearPlayerInfo();
            await ApplicationUtils.QuitAsync();
        }
    }
}