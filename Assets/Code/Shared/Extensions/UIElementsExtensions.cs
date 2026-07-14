using System;
using UniRx;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Shared.Extensions
{
    public static class UIElementsExtensions
    {
        public static void SetBorderColor(this VisualElement element, Color color, float width)
        {
            element.style.borderTopColor = color;
            element.style.borderRightColor = color;
            element.style.borderBottomColor = color;
            element.style.borderLeftColor = color;
            element.style.borderTopWidth = width;
            element.style.borderRightWidth = width;
            element.style.borderBottomWidth = width;
            element.style.borderLeftWidth = width;
        }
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
        
        public static float GetProgress(this Scroller scroller)
            => math.unlerp(scroller.lowValue, scroller.highValue, scroller.value);
        
        public static IDisposable SubscribeValueChanged(this Scroller scroller, Action<float> callback)
        {
            if (scroller == null) throw new ArgumentNullException(nameof(scroller));
            if (callback == null) throw new ArgumentNullException(nameof(callback));

            scroller.valueChanged += callback;
            return Disposable.Create(() => scroller.valueChanged -= callback);
        }
        public static IDisposable SubscribeValueChanged(this Scroller scroller, Action callback)
        {
            if (scroller == null) throw new ArgumentNullException(nameof(scroller));
            if (callback == null) throw new ArgumentNullException(nameof(callback));

            scroller.valueChanged += Callback;
            return Disposable.Create(() => scroller.valueChanged -= Callback);

            void Callback(float value) => callback();
        }
        public static IDisposable SubscribeValueChanged(this Scroller scroller, Action<Scroller> callback)
        {
            if (scroller == null) throw new ArgumentNullException(nameof(scroller));
            if (callback == null) throw new ArgumentNullException(nameof(callback));

            scroller.valueChanged += Callback;
            return Disposable.Create(() => scroller.valueChanged -= Callback);

            void Callback(float value) => callback(scroller);
        }
        public static IDisposable SubscribeProgressChanged(this Scroller scroller, Action<float> callback)
        {
            if (scroller == null) throw new ArgumentNullException(nameof(scroller));
            if (callback == null) throw new ArgumentNullException(nameof(callback));

            scroller.valueChanged += Callback;
            return Disposable.Create(() => scroller.valueChanged -= Callback);

            void Callback(float value) => callback(scroller.GetProgress());
        }
    }
}