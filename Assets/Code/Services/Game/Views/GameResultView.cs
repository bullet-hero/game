using System.Globalization;
using BH.GamePlayer.Models;
using BH.SDK.Models.Enums.Settings;
using BH.Services.Game.Services;
using BH.Services.Root.Services;
using BH.Services.Root.Views;
using BH.Services.Shared;
using BH.Services.Shared.Statistics;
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
        private readonly GameStatisticsService _statistics;

        private readonly Label _statusText;
        private readonly Button _restart;
        private readonly Button _restartCheckpoint;
        private readonly Button _settings;
        private readonly Button _backToOptions;
        private readonly Button _backToMenu;
        private readonly Button _backToEditor;
        private readonly Button _exitGame;

        private readonly Label _progressValue;
        private readonly Label _checkpointValue;
        private readonly Label _timeValue;
        private readonly Label _lengthValue;
        private readonly Label _hitsValue;
        private readonly Label _livesLeftValue;
        private readonly Label _streakValue;
        private readonly Label _speedValue;
        private readonly Label _livesModeValue;
        private readonly Label _botValue;
        private readonly Label _seedValue;
        private readonly Label _checkpointsValue;

        private readonly ILocalizedText _text;

        public GameResultView(GameData gameData, PlayerService service, GameCycleService levelService,
            ScopeManager scopeManager, CheckpointService checkpoints, GameStatisticsService statistics,
            ILocalizedText text, VisualElement root) : base(root)
        {
            _text = text;
            _gameData = gameData;
            _service = service;
            _levelService = levelService;
            _scopeManager = scopeManager;
            _checkpoints = checkpoints;
            _statistics = statistics;

            _statusText = root.Q<Label>("status-text");
            _restart = root.Q<Button>("restart");
            _restartCheckpoint = root.Q<Button>("restart-checkpoint");
            _settings = root.Q<Button>("settings");
            _backToOptions = root.Q<Button>("back-to-options");
            _backToMenu = root.Q<Button>("back-to-menu");
            _backToEditor = root.Q<Button>("back-to-editor");
            _exitGame = root.Q<Button>("exit-game");

            _progressValue = root.Q<Label>("result-progress-value");
            _checkpointValue = root.Q<Label>("result-checkpoint-value");
            _timeValue = root.Q<Label>("result-time-value");
            _lengthValue = root.Q<Label>("result-length-value");
            _hitsValue = root.Q<Label>("result-hits-value");
            _livesLeftValue = root.Q<Label>("result-lives-left-value");
            _streakValue = root.Q<Label>("result-streak-value");
            _speedValue = root.Q<Label>("result-speed-value");
            _livesModeValue = root.Q<Label>("result-lives-mode-value");
            _botValue = root.Q<Label>("result-bot-value");
            _seedValue = root.Q<Label>("result-seed-value");
            _checkpointsValue = root.Q<Label>("result-checkpoints-value");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            _restart.RegisterCallback<ClickEvent>(Restart);
            _restartCheckpoint.RegisterCallback<ClickEvent>(RestartCheckpoint);
            _settings.RegisterCallback<ClickEvent>(Settings);
            _backToOptions.RegisterCallback<ClickEvent>(BackToOptions);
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
            _backToOptions.UnregisterCallback<ClickEvent>(BackToOptions);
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
            _backToOptions.style.display = BackToOptionsNavigation.IsOffered(source)
                ? DisplayStyle.Flex : DisplayStyle.None;

            FillStatistics();
        }

        // READ FROM THE COLLECTOR RATHER THAN FROM THE RUN THAT JUST STOPPED, and asked for on the
        // spot. Both halves matter: the numbers are the collector's because a screen must not do its
        // own arithmetic over a run, and the sample is explicit because the ORDER of this view and
        // that service reacting to LevelStopped is not a contract either of them may lean on.
        private void FillStatistics()
        {
            var run = _statistics.CurrentRun;
            var info = _gameData.PlayerInfo;

            _progressValue.text = StatisticsMath.FormatProgress(run.BestProgress);
            _checkpointValue.text = DescribeCheckpoint();
            _timeValue.text = StatisticsMath.FormatSeconds(run.RealSeconds);
            _lengthValue.text = StatisticsMath.FormatSeconds(_service.SecondsDuration);

            _hitsValue.text = run.Hits.ToString(CultureInfo.InvariantCulture);
            _livesLeftValue.text = info.Immortality
                ? _text.Get("game_game-result_lives-infinite")
                : run.LivesLeft.ToString(CultureInfo.InvariantCulture);

            // The longest stretch survived without a hit, shown as a share of the LEVEL rather than
            // in frames: frames mean nothing to a player, and seconds would be a second clock next
            // to the run time right above it.
            // A COUNT of frames, not a position on the timeline, so it takes the share conversion -
            // ProgressOf would subtract the origin off a length and report one frame less.
            _streakValue.text = StatisticsMath.FormatProgress(
                StatisticsMath.ShareOfCount(run.LongestCleanFrames, run.FrameDuration));

            _speedValue.text = info.Speed.ToString("0.00", CultureInfo.InvariantCulture);
            _livesModeValue.text = info.Immortality
                ? _text.Get("game_game-result_lives-infinite")
                : info.LifeCount.ToString(CultureInfo.InvariantCulture);
            if (info.NoCollision)
                _livesModeValue.text += " · " + _text.Get("game_game-result_no-collision");

            _botValue.text = _text.Get(EnumKeys.Key(info.Initialized ? info.Bot : BotKind.None));

            _seedValue.text = run.Seed == 0
                ? _text.Get("game_game-result_seed-none")
                : run.Seed.ToString(CultureInfo.InvariantCulture);

            _checkpointsValue.text = _text.Get(info.UseCheckpoints
                ? "game_game-result_checkpoints-on"
                : "game_game-result_checkpoints-off");
        }

        // DERIVED FROM THE PLAYHEAD, never stored - the same rule CheckpointService itself follows.
        // Shown as a position in the level rather than as a frame number, since "3 / 7" is a thing a
        // player can compare against their last run and a frame is not.
        private string DescribeCheckpoint()
        {
            if (!_checkpoints.Enabled || !_checkpoints.HasReached || !_gameData.ValidLevel)
                return _text.Get("game_game-result_checkpoint-none");

            var checkpoints = _gameData.Level.Game.Events.Checkpoints;
            if (checkpoints == null || checkpoints.Count == 0)
                return _text.Get("game_game-result_checkpoint-none");

            var reached = _checkpoints.Reached;
            var index = checkpoints.IndexOf(reached);
            if (index < 0) return _text.Get("game_game-result_checkpoint-none");

            return string.Format(CultureInfo.InvariantCulture, "{0} / {1}", index + 1, checkpoints.Count);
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

        private void BackToOptions(ClickEvent e) => BackToOptionsNavigation.Go(_gameData, _scopeManager);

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