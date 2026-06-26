using System;
using BH.Services.Shared;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace BH.Services.Menu.Views
{
    public class ExitGameView : View
    {
        private readonly KeybindingsService _keybindings;
        
        private readonly Button _close;
        private readonly Button _quit;
        private readonly Button _cancel;
        
        public ExitGameView(KeybindingsService keybindings, VisualElement root) : base(root, ManagedMode.View)
        {
            _keybindings = keybindings;
            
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

        private IDisposable _cancelDisposable;
        protected override void ShowImpl()
        {
            base.ShowImpl();
            _cancelDisposable = _keybindings.SubscribeCancel(Close);
        }
        protected override void HideImpl()
        {
            base.HideImpl();
            _cancelDisposable?.Dispose();
        }

        private void Close(InputAction.CallbackContext ctx)
        {
            Hide();
        }
        private void Close(ClickEvent e)
        {
            Hide();
        }
        private async void Quit(ClickEvent e)
        {
            await UniTask.DelayFrame(3); // for fix error on Android, need some time to update swapchains (buggy Unity)
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            UnityEngine.Application.Quit();
#endif
        }
    }
}