using BH.Services.Root.Services;
using BH.Services.Shared.UI;
using BH.Shared.Collections;
using BH.Shared.Extensions;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Views
{
    public class LevelSettingsView : View
    {
        private readonly EditorService _editorService;
        private readonly ScopeManager _scopeManager;
        
        private readonly Button _close;
        private readonly Button _quit;
        private readonly ButtonMaskGroup _buttonMaskGroup;
        
        private readonly CompositeDisposable _disposables;
        
        public LevelSettingsView(EditorService editorService, ScopeManager scopeManager, VisualElement root) : base(root)
        {
            _editorService = editorService;
            _scopeManager = scopeManager;
            _close = Root.Q<Button>("close");
            _quit = Root.Q<Button>("quit");
            
            var mask = new BitMask64(false, true);
            mask.Set(0, true);
            _buttonMaskGroup = new ButtonMaskGroup(mask);
            
            _disposables = new CompositeDisposable(8);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _close.SubscribeCallback<ClickEvent>(Close).AddTo(_disposables);
            _quit.SubscribeCallback<ClickEvent>(Quit).AddTo(_disposables);
            
            _buttonMaskGroup.Add(Root, "play", "play-view");
            _buttonMaskGroup.Add(Root, "metadata", "metadata-view");
            _buttonMaskGroup.Add(Root, "resources", "resources-view");
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _buttonMaskGroup.Clear();
            _disposables.Dispose();
        }

        private void Close(ClickEvent evt)
        {
            Hide();
        }
        private void Quit(ClickEvent evt)
        {
            _editorService.Save();
            _scopeManager.Load("Menu");
        }
    }
}