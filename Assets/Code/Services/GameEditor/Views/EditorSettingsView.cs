using System;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.ViewsUnmanaged;
using BH.Services.Root;
using BH.Services.Root.Models;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.UI;
using BH.Shared.Collections;
using BH.Shared.Extensions;
using SimpleUITK;
using UniRx;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.GameEditor.Views
{
    public class EditorSettingsView : ViewParent, ITickable
    {
        private readonly KeybindingsService _keybindings;
        private readonly PlayData _playData;
        private readonly EditorService _editorService;
        private readonly ScopeManager _scopeManager;
        
        private readonly Button _close;
        private readonly Button _quit;
        private readonly ButtonMaskGroupWrapper _buttonGroupWrapper;
        
        private readonly EditorLevelsView _levelsView;
        private readonly EditorCreateLevelView _createLevelView;
        
        private readonly CompositeDisposable _disposables;
        
        public EditorSettingsView(GameData gameData, EditorSettings editorSettings, ViewManager manager,
            KeybindingsService keybindings, PlayData playData, LevelsExplorer levelsExplorer,
            LevelsCache levelsCache, EditorService editorService, ScopeManager scopeManager, VisualElement root) : base(root)
        {
            _keybindings = keybindings;
            _playData = playData;
            _editorService = editorService;
            _scopeManager = scopeManager;
            _close = Root.Q<Button>("close");
            _quit = Root.Q<Button>("quit");

            var mask = new BitMask64(false, true);
            mask.Set(0, true);
            _buttonGroupWrapper = new ButtonMaskGroupWrapper(mask);
            
            _levelsView = new EditorLevelsView(gameData, editorSettings, manager, levelsExplorer,
                levelsCache, editorService, Root.Q<VisualElement>("open-level-view"));
            _createLevelView = new EditorCreateLevelView(editorService, manager,
                Root.Q<VisualElement>("create-level-view"));

            AddChild(_levelsView);
            AddChild(_createLevelView);

            _disposables = new CompositeDisposable(8);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _close.SubscribeCallback<ClickEvent>(Close).AddTo(_disposables);
            _quit.SubscribeCallback<ClickEvent>(Quit).AddTo(_disposables);

            _buttonGroupWrapper.Add(Root, "home", "home-view");
            _buttonGroupWrapper.Add(Root, "open-level", _levelsView);
            _buttonGroupWrapper.Add(Root, "create-level", _createLevelView);
            _buttonGroupWrapper.Add(Root, "community", "community-view");
            _buttonGroupWrapper.Add(Root, "guidelines", "guidelines-view");
            _buttonGroupWrapper.AddTo(_disposables);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
        }
        public void Tick()
        {
            _levelsView.Tick();
        }

        private IDisposable _cancelDisposable;
        protected override void ShowImpl()
        {
            base.ShowImpl();
            if (_playData.levelInitialized)
            {
                _close.style.display = DisplayStyle.Flex;
                _cancelDisposable = _keybindings.SubscribeCancel(Close);
            }
            else
            {
                _close.style.display = DisplayStyle.None;
            }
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
            await _editorService.Save();
            _scopeManager.Load("Menu");
        }
    }
}