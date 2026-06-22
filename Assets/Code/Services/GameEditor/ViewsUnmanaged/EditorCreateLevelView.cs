using System;
using System.Threading;
using BH.SDK.Generators;
using BH.SDK.Models;
using BH.SDK.Models.Values;
using BH.Services.GameEditor.Views;
using BH.Services.Shared.UI;
using BH.Shared.Collections;
using BH.Shared.Extensions;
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

        private readonly ButtonMaskGroup _presetMaskGroup;
        private readonly Button _createLevel;
        private readonly TextField _levelNameField;
        private readonly TextField _levelDescriptionField;
        
        private readonly CompositeDisposable _disposables;
        
        public EditorCreateLevelView(EditorService editorService, ViewManager manager,
            VisualElement root) : base(root)
        {
            _editorService = editorService;
            _manager = manager;
            var mask = new BitMask64(false, false);
            mask.Set(0, true);
            _presetMaskGroup = new ButtonMaskGroup(mask);

            _createLevel = root.Q<Button>("create-level");
            _levelNameField = root.Q<TextField>("parameters-level-name");
            _levelDescriptionField = root.Q<TextField>("parameters-level-description");
            
            _disposables = new CompositeDisposable(8);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            
            _presetMaskGroup.Add(Root, "preset-btn-empty");
            _presetMaskGroup.Add(Root, "preset-btn-test");
            _presetMaskGroup.AddTo(_disposables);

            _createLevel.SubscribeCallback<ClickEvent>(OnCreateLevel).AddTo(_disposables);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
        }

        private CancellationTokenSource _createLevelTokenSource = new();
        private async void OnCreateLevel(ClickEvent evt)
        {
            _createLevelTokenSource.Cancel();
            _createLevelTokenSource = new CancellationTokenSource();
            try
            {
                var mask = _presetMaskGroup.Mask;
                Create(mask, out var level, out var meta);
                await _editorService.CreateLevelAsync(level, meta, _createLevelTokenSource.Token);
                _manager.Hide<EditorSettingsView>();
            }
            catch (OperationCanceledException) { }
        }
        
        private readonly EmptyLevelGenerator _emptyLevelGenerator = new();
        private readonly TestLevelGenerator _testLevelGenerator = new();

        private void Create(BitMask64 mask, out Level level, out LevelMeta meta)
        {
            var levelName = new StringValue(_levelNameField.value);
            var levelDescription = new StringValue(_levelDescriptionField.value);
            
            if (mask.Get(0))
            {
                var parameters = new EmptyLevelGenerator.InputParameters(levelName, levelDescription);
                level = _emptyLevelGenerator.GenerateLevel(parameters);
                meta = _emptyLevelGenerator.GenerateMeta(parameters);
            }
            else if (mask.Get(1))
            {
                var parameters = new TestLevelGenerator.InputParameters(levelName, levelDescription);
                level = _testLevelGenerator.GenerateLevel(parameters);
                meta = _testLevelGenerator.GenerateMeta(parameters);
            }
            else throw new ArgumentOutOfRangeException(nameof(mask));
        }
    }
}