using BH.Services.GameEditor.ViewsUnmanaged;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.UI;
using BH.Shared.Collections;
using BH.Shared.Extensions;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.GameEditor.Views
{
    public class EditorSettingsView : View, ITickable
    {
        private readonly EditorService _editorService;
        private readonly ScopeManager _scopeManager;
        
        private readonly Button _close;
        private readonly Button _quit;
        private readonly ButtonMaskGroup _buttonMaskGroup;
        private readonly EditorLevelsView _editorLevelsView;
        
        private readonly CompositeDisposable _disposables;
        
        public EditorSettingsView(GameData gameData, EditorSettings editorSettings,
            LevelsExplorer levelsExplorer, LevelsCache levelsCache, EditorService editorService,
            ScopeManager scopeManager, VisualElement root) : base(root)
        {
            _editorService = editorService;
            _scopeManager = scopeManager;
            _close = Root.Q<Button>("close");
            _quit = Root.Q<Button>("quit");

            var mask = new BitMask64(false, true);
            mask.Set(0, true);
            _buttonMaskGroup = new ButtonMaskGroup(mask);

            var editorLevelsRoot = Root.Q<VisualElement>("open-level-view");
            _editorLevelsView = new EditorLevelsView(gameData, editorSettings,
                levelsExplorer, levelsCache, editorService, editorLevelsRoot);

            _disposables = new CompositeDisposable(8);
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _close.SubscribeCallback<ClickEvent>(Close).AddTo(_disposables);
            _quit.SubscribeCallback<ClickEvent>(Quit).AddTo(_disposables);

            _buttonMaskGroup.Add(Root, "home", "home-view");
            _buttonMaskGroup.Add(Root, "open-level", _editorLevelsView);
            _buttonMaskGroup.Add(Root, "create-level", "create-level-view");
            _buttonMaskGroup.Add(Root, "community", "community-view");
            _buttonMaskGroup.Add(Root, "guidelines", "guidelines-view");

            _editorLevelsView.Initialize();
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _editorLevelsView.Dispose();
            _buttonMaskGroup.Clear();
            _disposables.Dispose();
        }
        public void Tick()
        {
            _editorLevelsView.Tick();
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