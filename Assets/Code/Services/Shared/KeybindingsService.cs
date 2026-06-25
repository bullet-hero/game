using System;
using BH.Services.Shared.Utils;
using UniRx;
using UnityEngine.InputSystem;

using Handler = System.Action<UnityEngine.InputSystem.InputAction.CallbackContext>;

namespace BH.Services.Shared
{
    public class KeybindingsService : IDisposable
    {
        private readonly InputAction CancelAction = InputSystem.actions.FindAction("Cancel");

        private readonly CompositeDisposable _disposables = new(4);
        
        public void Dispose()
        {
            _disposables.Dispose();
        }

        public IDisposable SubscribeCancel(Handler handler) => SubscribeImpl(CancelAction, handler);
        
        private IDisposable SubscribeImpl(InputAction action, Handler handler)
        {
            var disposableImpl = action.SubscribePerformed(handler);
            _disposables.Add(disposableImpl);

            var disposable = Disposable.Create(() =>
                { _disposables.Remove(disposableImpl); });
            
            return disposable;
        }
    }
}