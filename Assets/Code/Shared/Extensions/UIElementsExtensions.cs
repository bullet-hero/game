using System;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Shared.Extensions
{
    public static class UIElementsExtensions
    {
        public static IDisposable SubscribeCallback<TEvent>(this CallbackEventHandler handler,
            EventCallback<TEvent> callback, TrickleDown useTrickleDown = TrickleDown.NoTrickleDown)
            where TEvent : EventBase<TEvent>, new()
        {
            if (handler == null) throw new ArgumentNullException(nameof(handler));
            if (callback == null) throw new ArgumentNullException(nameof(callback));

            handler.RegisterCallback(callback, useTrickleDown);
            return Disposable.Create(() => handler.UnregisterCallback(callback, useTrickleDown));
        }
        
        public static IDisposable SubscribeCallback<TEvent, TUserArgs>(this CallbackEventHandler handler,
            EventCallback<TEvent, TUserArgs> callback, TUserArgs userArgs,
            TrickleDown useTrickleDown = TrickleDown.NoTrickleDown) where TEvent : EventBase<TEvent>, new()
        {
            if (handler == null) throw new ArgumentNullException(nameof(handler));
            if (callback == null) throw new ArgumentNullException(nameof(callback));

            handler.RegisterCallback(callback, userArgs, useTrickleDown);
            return Disposable.Create(() => handler.UnregisterCallback(callback, useTrickleDown));
        }
        
        public static IDisposable SubscribeCallbackValue<TValue>(this INotifyValueChanged<TValue> control,
            EventCallback<ChangeEvent<TValue>> callback, TrickleDown useTrickleDown = TrickleDown.NoTrickleDown)
        {
            if (control is not CallbackEventHandler handler)
                throw new ArgumentNullException(nameof(control));
            if (callback == null) throw new ArgumentNullException(nameof(callback));

            handler.RegisterCallback(callback, useTrickleDown);
            return Disposable.Create(() => handler.UnregisterCallback(callback, useTrickleDown));
        }
        public static IDisposable SubscribeCallbackValue<TValue, TUserArgs>(this INotifyValueChanged<TValue> control,
            EventCallback<ChangeEvent<TValue>, TUserArgs> callback, TUserArgs userArgs,
            TrickleDown useTrickleDown = TrickleDown.NoTrickleDown)
        {
            if (control is not CallbackEventHandler handler)
                throw new ArgumentNullException(nameof(control));
            if (callback == null) throw new ArgumentNullException(nameof(callback));

            handler.RegisterCallback(callback, userArgs, useTrickleDown);
            return Disposable.Create(() => handler.UnregisterCallback(callback, useTrickleDown));
        }
    }
}