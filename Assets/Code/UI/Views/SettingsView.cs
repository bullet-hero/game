using UI.Base;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace UI.Views
{
    public class SettingsView : UIView
    {
        private readonly Button _back;
        private readonly Button _reset;
        
        public SettingsView(VisualElement root, UIManager manager) : base(root, manager)
        {
            _back = Root.Q<Button>("back");
            _reset = Root.Q<Button>("reset");
        }

        public override void Initialize()
        {
            _back.RegisterCallback<ClickEvent>(Close);
            _reset.RegisterCallback<ClickEvent>(Reset);
        }
        public override void Dispose()
        {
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
            
        }
    }
}