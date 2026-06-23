using System.Threading;
using BH.GameEditor;
using BH.GameEditor.Operations;
using BH.GameEditor.Services;
using BH.SDK.Models.Values;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Shared;
using BH.Shared.Async;
using BH.Shared.Extensions;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    public class LevelMetadataView : View
    {
        private readonly GameData _gameData;
        private readonly PlayerService _playerService;
        private readonly EditorSettings _editorSettings;
        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;

        private readonly TextField _levelNameField;
        private readonly TextField _levelDescriptionField;
        
        private readonly AsyncRunner<ChangeEvent<string>> _levelNameChangedRunner;
        private readonly AsyncRunner<ChangeEvent<string>> _levelDescriptionChangedRunner;
        
        private readonly CompositeDisposable _disposables;
        
        public LevelMetadataView(GameData gameData, PlayerService playerService, EditorSettings editorSettings,
            LevelEditor editor, OperationPool operationPool, VisualElement root) : base(root)
        {
            _gameData = gameData;
            _playerService = playerService;
            _editorSettings = editorSettings;
            _editor = editor;
            _operationPool = operationPool;

            _levelNameField = root.Q<TextField>("parameters-level-name");
            _levelDescriptionField = root.Q<TextField>("parameters-level-description");

            _levelNameChangedRunner = new AsyncRunner<ChangeEvent<string>>(LevelNameUpdated, _editorSettings.DirtyFieldDelay);
            _levelDescriptionChangedRunner = new AsyncRunner<ChangeEvent<string>>(LevelDescriptionUpdated, _editorSettings.DirtyFieldDelay);
            
            _disposables = new CompositeDisposable(4);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            
            _levelNameField.SubscribeCallbackValue(_levelNameChangedRunner.CallAsync).AddTo(_disposables);
            _levelDescriptionField.SubscribeCallbackValue(_levelDescriptionChangedRunner.CallAsync).AddTo(_disposables);

            _levelNameChangedRunner.AddTo(_disposables);
            _levelDescriptionChangedRunner.AddTo(_disposables);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
        }

        // TODO make this work with IString and load data
        
        private UniTask LevelNameUpdated(ChangeEvent<string> evt, CancellationToken token)
        {
            var operation = _operationPool.Get<OpMetaLevelName>();
            operation.Init(new StringValue(evt.newValue));
            _editor.Execute(operation, _gameData.Level, _gameData.MetaInfo.Meta, ref _playerService.LevelState);
            return UniTask.CompletedTask;
        }
        private UniTask LevelDescriptionUpdated(ChangeEvent<string> evt, CancellationToken token)
        {
            var operation = _operationPool.Get<OpMetaLevelDescription>();
            operation.Init(new StringValue(evt.newValue));
            _editor.Execute(operation, _gameData.Level, _gameData.MetaInfo.Meta, ref _playerService.LevelState);
            return UniTask.CompletedTask;
        }
    }
}