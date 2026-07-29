using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Composites.Values;
using BH.GameEditor.Operations;
using BH.GameEditor.Services;
using BH.SDK.Models.Interfaces.Values;
using BH.Services.GameEditor.Inspector.Contextual;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    public class LevelMetadataView : View
    {
        private readonly GameData _gameData;
        private readonly LevelEditor _levelEditor;
        private readonly OperationPool _operationPool;
        private readonly StringLocalizedEditorView _localizedEditor;

        private readonly StringValueView _levelName;
        private readonly StringValueView _levelDescription;

        private readonly CompositeDisposable _disposables;

        public LevelMetadataView(GameData gameData, LevelEditor levelEditor, OperationPool operationPool,
            StringLocalizedEditorView localizedEditor, VisualElement root) : base(root)
        {
            _gameData = gameData;
            _levelEditor = levelEditor;
            _operationPool = operationPool;
            _localizedEditor = localizedEditor;

            _levelName = new StringValueView(root.Q<VisualElement>("metadata-level-name-value"));
            _levelDescription = new StringValueView(root.Q<VisualElement>("metadata-level-description-value"));

            _disposables = new CompositeDisposable(4);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            _levelName.ValueChanged.Subscribe(OnLevelNameChanged).AddTo(_disposables);
            _levelName.EditLocalizedRequested.Subscribe(NameRequested).AddTo(_disposables);
            _levelDescription.ValueChanged.Subscribe(OnLevelDescriptionChanged).AddTo(_disposables);
            _levelDescription.EditLocalizedRequested.Subscribe(DescriptionRequested).AddTo(_disposables);
            
            _levelEditor.AnyApplied.Subscribe(AnyApplied).AddTo(_disposables);
            
            return;
            void NameRequested(Unit _) => OnEditLocalizedNameRequested();
            void DescriptionRequested(Unit _) => OnEditLocalizedDescriptionRequested();
            void AnyApplied(LevelEditorOperation _) => RefreshFields();
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
            _levelName.Dispose();
            _levelDescription.Dispose();
        }
        protected override void ShowImpl()
        {
            base.ShowImpl();
            RefreshFields();
        }

        private void RefreshFields()
        {
            if (!_gameData.ValidLevel) return;

            var meta = _gameData.MetaInfo.Meta;
            _levelName.Bind(meta.LevelName);
            _levelDescription.Bind(meta.LevelDescription);
        }

        private void OnLevelNameChanged(IString value)
        {
            var operation = _operationPool.Get<OpMetaLevelName>();
            operation.Init(value);
            _levelEditor.Execute(operation, _gameData);
        }
        private void OnLevelDescriptionChanged(IString value)
        {
            var operation = _operationPool.Get<OpMetaLevelDescription>();
            operation.Init(value);
            _levelEditor.Execute(operation, _gameData);
        }
        private void OnEditLocalizedNameRequested()
        {
            _localizedEditor.Open(_gameData.MetaInfo.Meta.LevelName, OnLevelNameChanged);
        }
        private void OnEditLocalizedDescriptionRequested()
        {
            _localizedEditor.Open(_gameData.MetaInfo.Meta.LevelDescription, OnLevelDescriptionChanged);
        }
    }
}
