using System.Threading;
using BH.GameEditor;
using BH.GameEditor.Operations;
using BH.GameEditor.Services;
using BH.SDK.Models.Values;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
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
        private readonly EditorSettings _editorSettings;
        private readonly LevelEditor _levelEditor;
        private readonly OperationPool _operationPool;

        private readonly TextField _levelNameField;
        private readonly TextField _levelDescriptionField;
        
        private readonly AsyncRunner<ChangeEvent<string>> _levelNameChangedRunner;
        private readonly AsyncRunner<ChangeEvent<string>> _levelDescriptionChangedRunner;
        
        private readonly CompositeDisposable _disposables;
        
        public LevelMetadataView(GameData gameData, EditorSettings editorSettings,
            LevelEditor levelEditor, OperationPool operationPool, VisualElement root) : base(root)
        {
            _gameData = gameData;
            _editorSettings = editorSettings;
            _levelEditor = levelEditor;
            _operationPool = operationPool;

            _levelNameField = root.Q<TextField>("metadata-level-name-field");
            _levelDescriptionField = root.Q<TextField>("metadata-level-description-field");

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
            _levelEditor.Execute(operation, _gameData);
            return UniTask.CompletedTask;
        }
        private UniTask LevelDescriptionUpdated(ChangeEvent<string> evt, CancellationToken token)
        {
            var operation = _operationPool.Get<OpMetaLevelDescription>();
            operation.Init(new StringValue(evt.newValue));
            _levelEditor.Execute(operation, _gameData);
            return UniTask.CompletedTask;
        }
    }
}