using BH.GameEditor;
using BH.GameEditor.Services;
using BH.Services.GameEditor.ViewsUnmanaged;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.UI;
using BH.Shared.Collections;
using BH.Shared.Extensions;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Views
{
    public class LevelSettingsView : ViewParent
    {
        private readonly EditorService _editorService;
        private readonly ScopeManager _scopeManager;
        
        private readonly Button _close;
        private readonly Button _quit;
        private readonly ButtonMaskGroup _buttonMaskGroup;
        
        private readonly LevelMetadataView _metadataView;
        private readonly LevelDangerousView _dangerousView;
        
        private readonly CompositeDisposable _disposables;
        
        public LevelSettingsView(EditorService editorService, GameData gameData, EditorSettings editorSettings,
            LevelEditor editor, OperationPool operationPool, ScopeManager scopeManager, VisualElement root) : base(root)
        {
            _editorService = editorService;
            _scopeManager = scopeManager;
            _close = Root.Q<Button>("close");
            _quit = Root.Q<Button>("quit");
            
            var mask = new BitMask64(false, true);
            mask.Set(0, true);
            _buttonMaskGroup = new ButtonMaskGroup(mask);

            _metadataView = new LevelMetadataView(gameData, editorSettings,
                editor, operationPool, root.Q<VisualElement>("metadata-view"));
            _dangerousView = new LevelDangerousView(root.Q<VisualElement>("delete-level-window"), root.Q<VisualElement>("dangerous-view"));
            
            AddChild(_metadataView);
            AddChild(_dangerousView);
            
            _disposables = new CompositeDisposable(8);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _close.SubscribeCallback<ClickEvent>(Close).AddTo(_disposables);
            _quit.SubscribeCallback<ClickEvent>(Quit).AddTo(_disposables);
            
            _buttonMaskGroup.Add(Root, "play", "play-view");
            _buttonMaskGroup.Add(Root, "metadata", _metadataView);
            _buttonMaskGroup.Add(Root, "resources", "resources-view");
            _buttonMaskGroup.Add(Root, "dangerous-zone", _dangerousView);
            _buttonMaskGroup.AddTo(_disposables);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
        }

        private void Close(ClickEvent evt)
        {
            Hide();
        }
        private async void Quit(ClickEvent evt)
        {
            await _editorService.Save();
            _scopeManager.Load("Menu");
        }
    }
}