using BHSDK.Models;
using Core;
using Core.Services;
using SimpleUITK;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Content.Views
{
    public class SettingsView : View
    {
        private readonly Game _game;
        private readonly FileLoaderService _fileLoader;
        
        private readonly Button _back;
        private readonly Button _reset;
        private readonly ToggleButtonGroup _navigation;
        private readonly ScrollView _content;
        
        private readonly SettingsValues _values;
        
        // TODO add savings management
        public SettingsView(VisualElement root, Game game, FileLoaderService fileLoader) : base(root)
        {
            _game = game;
            _fileLoader = fileLoader;
            
            _back = Root.Q<Button>("back");
            _reset = Root.Q<Button>("reset");
            _navigation = Root.Q<ToggleButtonGroup>("navigation");
            _content = Root.Q<ScrollView>("content");
            
            _values = new SettingsValues(game, Root);
        }

        public override void InitializeImpl()
        {
            _back.RegisterCallback<ClickEvent>(Close);
            _reset.RegisterCallback<ClickEvent>(Reset);
            _values.Register();
        }
        public override void DisposeImpl()
        {
            _values.Unregister();
            _back.UnregisterCallback<ClickEvent>(Close);
            _reset.UnregisterCallback<ClickEvent>(Reset);
        }

        private static readonly InputAction CancelAction = InputSystem.actions.FindAction("Cancel");
        
        public override void ShowForce()
        {
            base.ShowForce();
            CancelAction.performed += Close;
        }
        public override void HideForce()
        {
            base.HideForce();
            CancelAction.performed -= Close;
        }

        private void Close(InputAction.CallbackContext ctx)
        {
            Manager.Show<StartMenuView>();
        }
        private void Close(ClickEvent e)
        {
            Manager.Show<StartMenuView>();
        }
        private void Reset(ClickEvent e)
        {
            _game.Settings = new UserSettings();
            _values.Push();
        }
    }
}