using System;
using System.Threading;
using BH.Core.Models;
using BH.Core.Services;
using BH.Core.Utils;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Services;
using BH.GamePlayer.Models;
using BH.SDK.Models;
using BH.SDK.Rules;
using BH.Services.Root;
using BH.Services.Root.Models;
using BH.Services.Root.Services;
using BH.Services.Shared;
using Cysharp.Threading.Tasks;
using UniRx;
using VContainer.Unity;

namespace BH.Services.GameEditor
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

        private readonly CompositeDisposable _disposables;

        public EditorService(GameData gameData, LevelLoaderService levelLoader, PlayData playData, LevelEditor editor,
            OperationBuffer operationBuffer, PlayerService playerService, UserLogger logger)
        {
            _gameData = gameData;
            _levelLoader = levelLoader;
            _playData = playData;
            _editor = editor;
            _operationBuffer = operationBuffer;
            _playerService = playerService;
            _logger = logger;

            _disposables = new CompositeDisposable(4);
        }
        
        public void Initialize()
        {
            _playerService.LevelTimeSimulated.Subscribe(OnTimeSimulated).AddTo(_disposables);
            _disposables.Add(Disposable.Create(_playerService.DisposeLevel));
            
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
            
            var level = await _levelLoader.LoadLevel(info.LevelDirectory, token);
            
            _gameData.SetMeta(info);
            _gameData.SetPlayerInfo(LevelPlayerInfo.Default);
            _gameData.SetLevel(level);
            
            await _playerService.InitLevel(token);
        }
        public async UniTask CreateLevelAsync(Level level, LevelMeta meta, CancellationToken token = new())
        {
            if (_playData.levelInitialized)
                DisposeLevel();
            
            var newDirectory = PathUtils.GetLevelDirectoryInfo(meta.LevelGuid);
            var metaInfo = new LevelMetaInfo(newDirectory, meta);
            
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

            var levelDirectory = _gameData.MetaInfo.LevelDirectory;
            _levelLoader.ValidateLevelDirectory(levelDirectory);
            await _levelLoader.SaveMetaInfo(levelDirectory, _gameData.MetaInfo.Meta);
            await _levelLoader.SaveLevel(levelDirectory, _gameData.Level);
            
            _logger.Info("Level saved");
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