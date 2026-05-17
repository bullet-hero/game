using SimpleUITK;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Content.Views
{
    public class ExitGameView : View
    {
        private readonly Button _close;
        private readonly Button _quit;
        private readonly Button _cancel;
        
        public ExitGameView(VisualElement root) : base(root, ViewManagedMode.InStack)
        {
            _close = Root.Q<Button>("close");
            _quit = Root.Q<Button>("quit");
            _cancel = Root.Q<Button>("cancel");
        }

        public override void InitializeImpl()
        {
            _close.RegisterCallback<ClickEvent>(Close);
            _quit.RegisterCallback<ClickEvent>(Quit);
            _cancel.RegisterCallback<ClickEvent>(Close);
        }
        public override void DisposeImpl()
        {
            _close.UnregisterCallback<ClickEvent>(Close);
            _quit.UnregisterCallback<ClickEvent>(Quit);
            _cancel.UnregisterCallback<ClickEvent>(Close);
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