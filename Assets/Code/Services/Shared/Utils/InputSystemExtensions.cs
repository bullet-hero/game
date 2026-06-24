using System;
using UniRx;
using UnityEngine.InputSystem;

namespace BH.Services.Shared.Utils
{
    public static class InputSystemExtensions
    {
        public static IDisposable SubscribeStarted(this InputAction action, Action<InputAction.CallbackContext> handler)
        {
            if (action == null) throw new ArgumentNullException(nameof(action));
            if (handler == null) throw new ArgumentNullException(nameof(handler));

            action.started += handler;
            return Disposable.Create(() => action.started -= handler);
        }
        
        public static IDisposable SubscribeCanceled(this InputAction action, Action<InputAction.CallbackContext> handler)
        {
            if (action == null) throw new ArgumentNullException(nameof(action));
            if (handler == null) throw new ArgumentNullException(nameof(handler));

            action.canceled += handler;
            return Disposable.Create(() => action.canceled -= handler);
        }
        
        public static IDisposable SubscribePerformed(this InputAction action, Action<InputAction.CallbackContext> handler)
        {
            if (action == null) throw new ArgumentNullException(nameof(action));
            if (handler == null) throw new ArgumentNullException(nameof(handler));

            action.performed += handler;
            return Disposable.Create(() => action.performed -= handler);
        }
    }
}