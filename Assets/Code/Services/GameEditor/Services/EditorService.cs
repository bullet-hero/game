using System;
using System.Threading;
using BH.Core.Models;
using BH.Core.Services;
using BH.Core.Utils;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Services;
using BH.GamePlayer;
using BH.GamePlayer.Models;
using BH.SDK.Models;
using BH.SDK.Rules;
using BH.SDK.Utils;
using BH.SDK.Serialization.Serializers;
using BH.SDK.Validations;
using BH.Services.Root.Models;
using BH.Services.Root.Services;
using BH.Services.Shared;
using Cysharp.Threading.Tasks;
using UniRx;
using VContainer.Unity;

namespace BH.Services.GameEditor.Services
{
    public class EditorService : IInitializable, IDisposable
    {
        private readonly GameData _gameData;
        private readonly LevelLoaderService _levelLoader;
        private readonly PlayData _playData;
        private readonly LevelEditor _editor;
        private readonly OperationBuffer _operationBuffer;
        private readonly PlayerService _playerService;
        private readonly UserLogger _logger;
        private readonly EditorAvatarService _editorAvatar;
        private readonly LevelPlayer _levelPlayer;

        // Owned rather than injected, same as in LevelLoaderService: validation is a pure function
        // of the data with nothing for a scope to configure.
        private readonly ValidationFacade _validation = new();

        private readonly CompositeDisposable _disposables;

        public EditorService(GameData gameData, LevelLoaderService levelLoader, PlayData playData, LevelEditor editor,
            OperationBuffer operationBuffer, PlayerService playerService, UserLogger logger,
            EditorAvatarService editorAvatar, LevelPlayer levelPlayer)
        {
            _gameData = gameData;
            _levelLoader = levelLoader;
            _playData = playData;
            _editor = editor;
            _operationBuffer = operationBuffer;
            _playerService = playerService;
            _logger = logger;
            _editorAvatar = editorAvatar;
            _levelPlayer = levelPlayer;

            _disposables = new CompositeDisposable(4);
        }

        public void Initialize()
        {
            // Objects are created by hand here, so outgrowing the per-frame buffers is routine
            // rather than an emergency - it only changes how the growth is reported. Reset on the
            // way out, same as EditorAudioMuteService/EditorPostProcessingService do with their flags.
            _levelPlayer.RoutineCapacityGrowth = true;
            _disposables.Add(Disposable.Create(() => _levelPlayer.RoutineCapacityGrowth = false));

            _playerService.LevelTimeSimulated.Subscribe(OnTimeSimulated).AddTo(_disposables);
            _disposables.Add(Disposable.Create(() =>
            {
                _editorAvatar.DestroyIfExists();
                
                if (_gameData.IsEditorRoundTrip)
                {
                    _playerService.ClearFrame();
                    return;
                }
                _playerService.DisposeLevel();
            }));

            _editor.UndoApplied.Subscribe(EditorUpdated).AddTo(_disposables);
            _editor.RedoApplied.Subscribe(EditorUpdated).AddTo(_disposables);
        }
        public void Dispose()
        {
            _disposables.Dispose();
        }
        
        private void OnTimeSimulated(PlayData playData)
        {
            // TODO add realization for playmode in editor
            
            if (playData.timeLevel > _playerService.SecondsLength)
            {
                playData.timeLevel = FrameRules.MinTime;
            }
            else if (playData.timeLevel < FrameRules.MinTime)
            {
                playData.timeLevel = FrameRules.MinTime;
                _playerService.Stop();
            }
        }
        private void EditorUpdated(LevelEditorOperation operation)
        {
            _playerService.ForceUpdate();
        }

        public async UniTask LoadLevelAsync(LevelMetaInfo info, CancellationToken token = new())
        {
            if (_playData.levelInitialized)
                DisposeLevel();

            var (level, levelFormat) = await _levelLoader.LoadLevel(info.LevelDirectory, token);

            _gameData.SetMeta(info.WithLevelFormat(levelFormat));
            _gameData.SetPlayerInfo(LevelPlayerInfo.Default);
            _gameData.SetLevel(level);

            await _playerService.InitLevel(token);
        }
        public async UniTask CreateLevelAsync(Level level, LevelMeta meta,
            SerializationType levelFormat = SerializationType.Json, SerializationType metaFormat = SerializationType.Json,
            CancellationToken token = new())
        {
            if (_playData.levelInitialized)
                DisposeLevel();

            var newDirectory = PathUtils.GetLevelDirectoryInfo(meta.LevelId);
            var metaInfo = new LevelMetaInfo(newDirectory, meta, levelFormat, metaFormat);

            _gameData.SetMeta(metaInfo);
            _gameData.SetPlayerInfo(LevelPlayerInfo.Default);
            _gameData.SetLevel(level);

            await _playerService.InitLevel(token);
        }

        private void DisposeLevel()
        {
            _operationBuffer.Clear();
            _playerService.DisposeLevel();
        }

        public async UniTask Save()
        {
            if (!_playData.levelInitialized) return;
            
            _gameData.AssertLevel();
            _gameData.AssertMeta();

            // Refresh the advisory per-frame capacity measurement (see LevelCapacityHint). Saving is
            // the only place it's recomputed - it's a whole-level sweep, and a stale hint costs
            // nothing worse than one reallocation at load time.
            _gameData.Level.Settings.LimitHints = LevelCapacityUtils.GetPeakUsage(_gameData.Level);

            // Saving is where a level gets held to the standard - it is the only moment the author
            // is present, the data is complete, and a finding can still be acted on. The loader only
            // reports (a player cannot fix anything); here we surface it to the person who can.
            // Still a report, not a gate: refusing to save would strand work, which is worse than
            // saving a level with a known problem in it.
            ReportValidation();

            var levelDirectory = _gameData.MetaInfo.LevelDirectory;
            _levelLoader.ValidateLevelDirectory(levelDirectory);
            await _levelLoader.SaveMetaInfo(levelDirectory, _gameData.MetaInfo.Meta, _gameData.MetaInfo.MetaFormat);
            await _levelLoader.SaveLevel(levelDirectory, _gameData.Level, _gameData.MetaInfo.LevelFormat);

            _logger.Info("Level saved");
        }
        private void ReportValidation()
        {
            var report = _validation.Validate(_gameData.Level);
            if (report.IsValid) return;

            if (report.HasErrors) _logger.Warn($"Level breaks the save format: {report}");
            else _logger.Info($"Level has non-blocking format issues: {report}");

            foreach (var issue in report.RuleIssues) _logger.Info(issue.ToString());
            foreach (var issue in report.GraphIssues) _logger.Info(issue.ToString());
        }

        public async UniTask Delete()
        {
            _gameData.AssertLevel();
            _gameData.AssertMeta();

            var levelDirectory = _gameData.MetaInfo.LevelDirectory;
            DisposeLevel();
            await _levelLoader.DeleteLevel(levelDirectory);
            
            _logger.Info("Level deleted");
        }
    }
}