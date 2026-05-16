using UI.Base;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace UI.Views
{
    public class ExitGameView : UIView
    {
        private readonly Button _close;
        private readonly Button _quit;
        private readonly Button _cancel;
        
        public ExitGameView(VisualElement root, UIManager manager) : base(root, manager)
        {
            _close = Root.Q<Button>("close");
            _quit = Root.Q<Button>("quit");
            _cancel = Root.Q<Button>("cancel");
        }

        public override void Initialize()
        {
            _close.RegisterCallback<ClickEvent>(Close);
            _quit.RegisterCallback<ClickEvent>(Quit);
            _cancel.RegisterCallback<ClickEvent>(Close);
        }
        public override void Dispose()
        {
            _close.UnregisterCallback<ClickEvent>(Close);
            _quit.UnregisterCallback<ClickEvent>(Quit);
            _cancel.UnregisterCallback<ClickEvent>(Close);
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
        }
        private void Close(ClickEvent e)
        {
            Hide();
        }
        private void Quit(ClickEvent e)
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            UnityEngine.Application.Quit();
#endif
        }
    }
}