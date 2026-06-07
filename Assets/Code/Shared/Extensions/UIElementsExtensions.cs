using System;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Shared.Extensions
{
    public static class UIElementsExtensions
    {
        public static IDisposable SubscribeCallback<TEventType>(this CallbackEventHandler handler,
            EventCallback<TEventType> callback, TrickleDown useTrickleDown = TrickleDown.NoTrickleDown)
            where TEventType : EventBase<TEventType>, new()
        {
            if (handler == null) throw new ArgumentNullException(nameof(handler));
            if (callback == null) throw new ArgumentNullException(nameof(callback));

            handler.RegisterCallback(callback, useTrickleDown);
            return Disposable.Create(() => handler.UnregisterCallback(callback, useTrickleDown));
        }
        
        public static IDisposable SubscribeCallback<TEventType, TUserArgsType>(this CallbackEventHandler handler,
            EventCallback<TEventType, TUserArgsType> callback, TUserArgsType userArgs, TrickleDown useTrickleDown = TrickleDown.NoTrickleDown)
            where TEventType : EventBase<TEventType>, new()
        {
            if (handler == null) throw new ArgumentNullException(nameof(handler));
            if (callback == null) throw new ArgumentNullException(nameof(callback));

            handler.RegisterCallback(callback, userArgs, useTrickleDown);
            return Disposable.Create(() => handler.UnregisterCallback(callback, useTrickleDown));
        }
    }
}