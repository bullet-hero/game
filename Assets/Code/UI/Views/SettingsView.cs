using UI.Base;
using UnityEngine.UIElements;

namespace UI.Views
{
    public class SettingsView : UIView
    {
        private Button _back;
        private Button _reset;
        
        public SettingsView(VisualElement root, UIManager manager) : base(root, manager)
        {
            
        }

        public override void Initialize()
        {
            _back = Root.Q<Button>("back");
            _reset = Root.Q<Button>("reset");
            
            _back.RegisterCallback<ClickEvent>(Close);
            _reset.RegisterCallback<ClickEvent>(Reset);
        }
        public override void Dispose()
        {
            _back.UnregisterCallback<ClickEvent>(Close);
            _reset.UnregisterCallback<ClickEvent>(Reset);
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