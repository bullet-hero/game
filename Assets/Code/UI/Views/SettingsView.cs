using BHSDK.Models;
using Core;
using UI.Base;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace UI.Views
{
    public class SettingsView : UIView
    {
        private readonly Game _game;
        private readonly Button _back;
        private readonly Button _reset;
        private readonly ToggleButtonGroup _navigation;
        private readonly ScrollView _content;
        
        private readonly SettingsValues _values;
        
        // TODO add savings management
        public SettingsView(VisualElement root, UIManager manager, Game game) : base(root, manager)
        {
            _game = game;
            _back = Root.Q<Button>("back");
            _reset = Root.Q<Button>("reset");
            _navigation = Root.Q<ToggleButtonGroup>("navigation");
            _content = Root.Q<ScrollView>("content");
            _values = new SettingsValues(game, Root);
        }

        public override void Initialize()
        {
            _back.RegisterCallback<ClickEvent>(Close);
            _reset.RegisterCallback<ClickEvent>(Reset);
            _values.Register();
        }
        public override void Dispose()
        {
            _values.Unregister();
            _back.UnregisterCallback<ClickEvent>(Close);
            _reset.UnregisterCallback<ClickEvent>(Reset);
        }

        private static readonly InputAction CancelAction = InputSystem.actions.FindAction("Cancel");
        
        public override void Show()
        {
            base.Show();
            CancelAction.performed += Close;
        }
        public override void Hide()
        {
            base.Hide();
            CancelAction.performed -= Close;
        }

        private void Close(InputAction.CallbackContext ctx)
        {
            Hide();
            Manager.Show<StartMenuView>();
        }
        private void Close(ClickEvent e)
        {
            Hide();
            Manager.Show<StartMenuView>();
        }
        private void Reset(ClickEvent e)
        {
            _game.Settings = new UserSettings();
            _values.Push();
        }
    }
}