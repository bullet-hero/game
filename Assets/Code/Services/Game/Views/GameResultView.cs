using BH.GamePlayer.Models;
using BH.Services.Game.Services;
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
        private readonly CheckpointService _checkpoints;

        private readonly Label _statusText;
        private readonly Button _restart;
        private readonly Button _restartCheckpoint;
        private readonly Button _settings;
        private readonly Button _backToMenu;
        private readonly Button _backToEditor;
        private readonly Button _exitGame;

        private readonly ILocalizedText _text;

        public GameResultView(GameData gameData, PlayerService service, GameCycleService levelService,
            ScopeManager scopeManager, CheckpointService checkpoints, ILocalizedText text,
            VisualElement root) : base(root)
        {
            _text = text;
            _gameData = gameData;
            _service = service;
            _levelService = levelService;
            _scopeManager = scopeManager;
            _checkpoints = checkpoints;

            _statusText = root.Q<Label>("status-text");
            _restart = root.Q<Button>("restart");
            _restartCheckpoint = root.Q<Button>("restart-checkpoint");
            _settings = root.Q<Button>("settings");
            _backToMenu = root.Q<Button>("back-to-menu");
            _backToEditor = root.Q<Button>("back-to-editor");
            _exitGame = root.Q<Button>("exit-game");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            _restart.RegisterCallback<ClickEvent>(Restart);
            _restartCheckpoint.RegisterCallback<ClickEvent>(RestartCheckpoint);
            _settings.RegisterCallback<ClickEvent>(Settings);
            _backToMenu.RegisterCallback<ClickEvent>(BackToMenu);
            _backToEditor.RegisterCallback<ClickEvent>(BackToEditor);
            _exitGame.RegisterCallback<ClickEvent>(ExitGame);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();

            _restart.UnregisterCallback<ClickEvent>(Restart);
            _restartCheckpoint.UnregisterCallback<ClickEvent>(RestartCheckpoint);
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

            // Only on a LOSS, and only with a checkpoint behind the run: restarting from a
            // checkpoint after finishing the level is not a retry of anything, and with nothing
            // reached the button would be a second Restart under a different name.
            var canResume = !_levelService.IsAlive && _checkpoints.HasReached;
            _restartCheckpoint.style.display = canResume ? DisplayStyle.Flex : DisplayStyle.None;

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
        private void RestartCheckpoint(ClickEvent e)
        {
            Manager.Show<GameView>();
            _checkpoints.RestartFromCheckpoint();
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