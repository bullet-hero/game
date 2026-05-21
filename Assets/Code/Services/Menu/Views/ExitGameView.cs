using SimpleUITK;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace BH.Services.Menu.Views
{
    public class ExitGameView : View
    {
        private readonly Button _close;
        private readonly Button _quit;
        private readonly Button _cancel;
        
        public ExitGameView(VisualElement root) : base(root, ManagedMode.View)
        {
            _close = Root.Q<Button>("close");
            _quit = Root.Q<Button>("quit");
            _cancel = Root.Q<Button>("cancel");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _close.RegisterCallback<ClickEvent>(Close);
            _quit.RegisterCallback<ClickEvent>(Quit);
            _cancel.RegisterCallback<ClickEvent>(Close);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _close.UnregisterCallback<ClickEvent>(Close);
            _quit.UnregisterCallback<ClickEvent>(Quit);
            _cancel.UnregisterCallback<ClickEvent>(Close);
        }

        private static readonly InputAction CancelAction = InputSystem.actions.FindAction("Cancel");
        
        protected override void ShowImpl()
        {
            base.ShowImpl();
            CancelAction.performed += Close;
        }
        protected override void HideImpl()
        {
            base.HideImpl();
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