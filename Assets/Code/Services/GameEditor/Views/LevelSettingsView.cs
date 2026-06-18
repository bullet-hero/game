using BH.Services.GameEditor.ViewsUnmanaged;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.UI;
using BH.Shared.Collections;
using SimpleUITK;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.GameEditor.Views
{
    public class LevelSettingsView : View, ITickable
    {
        private readonly ScopeManager _scopeManager;
        private readonly Button _quit;
        
        private readonly ButtonMaskGroup _buttonMaskGroup;
        private readonly EditorLevelsView _editorLevelsView;

        public LevelSettingsView(GameData gameData, GameEditorSettings gameEditorSettings, LevelsExplorer levelsExplorer,
            LevelsCache levelsCache, ScopeManager scopeManager, VisualElement root) : base(root)
        {
            _scopeManager = scopeManager;
            _quit = Root.Q<Button>("quit");

            var mask = new BitMask64(false, true);
            mask.Set(0, true);
            _buttonMaskGroup = new ButtonMaskGroup(mask);

            var editorLevelsRoot = Root.Q<VisualElement>("open-level-view");
            _editorLevelsView = new EditorLevelsView(gameData,
                gameEditorSettings, levelsExplorer, levelsCache, editorLevelsRoot);
        }
        
        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _quit.RegisterCallback<ClickEvent>(Quit);
            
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
            
            _quit.UnregisterCallback<ClickEvent>(Quit);
        }
        
        private void Quit(ClickEvent evt)
        {
            _scopeManager.Load("Menu");
        }

        public void Tick()
        {
            _editorLevelsView.Tick();
        }
    }
}