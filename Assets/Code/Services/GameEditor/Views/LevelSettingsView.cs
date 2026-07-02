using System;
using BH.Core.Services;
using BH.GameEditor;
using BH.GameEditor.Services;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.ViewsUnmanaged;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.UI;
using BH.Shared.Collections;
using BH.Shared.Extensions;
using SimpleUITK;
using UniRx;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Views
{
    public class LevelSettingsView : ViewParent
    {
        private readonly EditorService _editor;
        private readonly KeybindingsService _keybindings;
        private readonly ScopeManager _scopeManager;
        
        private readonly Button _close;
        private readonly Button _quit;
        private readonly ButtonMaskGroupWrapper _buttonGroupWrapper;
        
        private readonly LevelMetadataView _metadataView;
        private readonly LevelDangerousView _dangerousView;
        
        private readonly CompositeDisposable _disposables;
        
        public LevelSettingsView(EditorService editor, GameData gameData, KeybindingsService keybindings,
            EditorSettings editorSettings, ViewManager manager, LevelEditor levelEditor,
            OperationPool operationPool, ScopeManager scopeManager, VisualElement root) : base(root)
        {
            _editor = editor;
            _keybindings = keybindings;
            _scopeManager = scopeManager;
            _close = Root.Q<Button>("close");
            _quit = Root.Q<Button>("quit");
            
            var mask = new BitMask64(false, true);
            mask.Set(0, true);
            _buttonGroupWrapper = new ButtonMaskGroupWrapper(mask);

            _metadataView = new LevelMetadataView(gameData, editorSettings,
                levelEditor, operationPool, root.Q<VisualElement>("metadata-view"));
            _dangerousView = new LevelDangerousView(manager, editor,
                root.Q<VisualElement>("delete-level-window"), root.Q<VisualElement>("dangerous-view"));
            
            AddChild(_metadataView);
            AddChild(_dangerousView);
            
            _disposables = new CompositeDisposable(8);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _close.SubscribeCallback<ClickEvent>(Close).AddTo(_disposables);
            _quit.SubscribeCallback<ClickEvent>(Quit).AddTo(_disposables);
            
            _buttonGroupWrapper.Add(Root, "play", "play-view");
            _buttonGroupWrapper.Add(Root, "metadata", _metadataView);
            _buttonGroupWrapper.Add(Root, "resources", "resources-view");
            _buttonGroupWrapper.Add(Root, "dangerous-zone", _dangerousView);
            _buttonGroupWrapper.AddTo(_disposables);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
        }

        private IDisposable _cancelDisposable;
        protected override void ShowImpl()
        {
            base.ShowImpl();
            _cancelDisposable = _keybindings.SubscribeCancel(Close);
        }
        protected override void HideImpl()
        {
            base.HideImpl();
            _cancelDisposable?.Dispose();
        }

        private void Close(InputAction.CallbackContext ctx)
        {
            Hide();
        }
        private void Close(ClickEvent evt)
        {
            Hide();
        }
        private async void Quit(ClickEvent evt)
        {
            await _editor.Save();
            _scopeManager.Load("Menu");
        }
    }
}