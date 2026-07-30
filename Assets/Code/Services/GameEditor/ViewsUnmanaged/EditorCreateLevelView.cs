using System;
using System.Threading;
using BH.GameEditor.Composites.Values;
using BH.SDK.Generators;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Values;
using BH.SDK.Serialization.Serializers;
using BH.Services.GameEditor.Inspector.Contextual;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Views;
using BH.Services.Shared.UI;
using BH.Shared.Async;
using BH.Shared.Collections;
using BH.Shared.Extensions;
using BH.Shared.Primitives;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    public class EditorCreateLevelView : View
    {
        private readonly EditorService _editorService;
        private readonly ViewManager _manager;
        private readonly StringLocalizedEditorView _localizedEditor;

        private readonly ButtonMaskGroupWrapper _presetGroupWrapper;
        private readonly Button _createLevel;
        private readonly StringValueView _levelName;
        private readonly StringValueView _levelDescription;
        private readonly DropdownField _levelFormat;
        private readonly DropdownField _metadataFormat;

        private readonly AsyncRunner<ClickEvent> _createLevelRunner;

        private readonly CompositeDisposable _disposables;

        // No live domain object to Bind against yet (nothing's been created) - these are the
        // seed values StringValueView/StringLocalizedEditorView write into via ValueChanged/
        // EditLocalizedRequested, read back at Create time.
        private IString _currentName = new StringValue();
        private IString _currentDescription = new StringValue();

        public EditorCreateLevelView(EditorService editorService, ViewManager manager,
            StringLocalizedEditorView localizedEditor, VisualElement root) : base(root)
        {
            _editorService = editorService;
            _manager = manager;
            _localizedEditor = localizedEditor;
            var mask = new BitMask64(false, false);
            mask.Set(0, true);
            _presetGroupWrapper = new ButtonMaskGroupWrapper(mask);

            _createLevel = root.Q<Button>("create-level");
            _levelName = new StringValueView(root.Q<VisualElement>("parameters-level-name-value"));
            _levelDescription = new StringValueView(root.Q<VisualElement>("parameters-level-description-value"));
            _levelFormat = root.Q<DropdownField>("create-level-format");
            _metadataFormat = root.Q<DropdownField>("create-metadata-format");

            _createLevelRunner = new AsyncRunner<ClickEvent>(OnCreateLevel);

            _disposables = new CompositeDisposable(8);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            _presetGroupWrapper.Add(Root, "preset-btn-empty");
            _presetGroupWrapper.Add(Root, "preset-btn-test");
            _presetGroupWrapper.AddTo(_disposables);

            _createLevel.SubscribeCallback<ClickEvent>(_createLevelRunner.CallAsync).AddTo(_disposables);
            _createLevelRunner.AddTo(_disposables);

            _levelName.ValueChanged.Subscribe(OnNameChanged).AddTo(_disposables);
            _levelName.EditLocalizedRequested.Subscribe(_ => OnEditLocalizedNameRequested()).AddTo(_disposables);
            _levelDescription.ValueChanged.Subscribe(OnDescriptionChanged).AddTo(_disposables);
            _levelDescription.EditLocalizedRequested.Subscribe(_ => OnEditLocalizedDescriptionRequested()).AddTo(_disposables);

            _levelName.Bind(_currentName);
            _levelDescription.Bind(_currentDescription);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
            _levelName.Dispose();
            _levelDescription.Dispose();
        }

        private async UniTask OnCreateLevel(ClickEvent evt, CancellationToken token)
        {
            var mask = _presetGroupWrapper.Mask;
            Create(mask, out var level, out var meta);
            var levelFormat = ParseFormat(_levelFormat.value);
            var metaFormat = ParseFormat(_metadataFormat.value);
            await _editorService.CreateLevelAsync(level, meta, levelFormat, metaFormat, token);
            _manager.Hide<EditorSettingsView>();
        }

        private static SerializationType ParseFormat(string value) =>
            value == "Bson" ? SerializationType.Bson : SerializationType.Json;

        private readonly EmptyLevelGenerator _emptyLevelGenerator = new();
        private readonly TestLevelGenerator _testLevelGenerator = new();

        private void Create(BitMask64 mask, out Level level, out LevelMeta meta)
        {
            if (mask.Get(0))
            {
                var parameters = new EmptyLevelGenerator.InputParameters(_currentName, _currentDescription);
                level = _emptyLevelGenerator.GenerateLevel(parameters);
                meta = _emptyLevelGenerator.GenerateMeta(parameters);
            }
            else if (mask.Get(1))
            {
                var parameters = new TestLevelGenerator.InputParameters(_currentName, _currentDescription);
                level = _testLevelGenerator.GenerateLevel(parameters);
                meta = _testLevelGenerator.GenerateMeta(parameters);
            }
            else throw new ArgumentOutOfRangeException(nameof(mask));
        }

        private void OnNameChanged(IString value) => _currentName = value;
        private void OnDescriptionChanged(IString value) => _currentDescription = value;
        private void OnEditLocalizedNameRequested()
        {
            _localizedEditor.Open(_currentName, value =>
            {
                _currentName = value;
                _levelName.Bind(value);
            });
        }
        private void OnEditLocalizedDescriptionRequested()
        {
            _localizedEditor.Open(_currentDescription, value =>
            {
                _currentDescription = value;
                _levelDescription.Bind(value);
            });
        }
    }
}
