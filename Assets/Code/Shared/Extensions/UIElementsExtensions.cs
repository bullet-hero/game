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
        
        // A MODAL'S ROOT IS ITS DIM BACKDROP, which is what makes this one line rather than a search
        // for "the area around the window": every modal in this project is an absolutely positioned
        // full-screen element with one translucent background and the window as its only child, so
        // "the press landed on the backdrop itself" is exactly `target == the root`. A press inside
        // the window bubbles up to that same root with the window as its target and is ignored here.
        //
        // POINTER DOWN, NOT CLICK, and that is the whole reason this is a helper rather than another
        // RegisterCallback beside the close button's own. UI Toolkit sends a ClickEvent to the common
        // ancestor of where the press went down and where it came up - so a drag that starts on a
        // handle inside the window and ends past its edge (a curve point, a gradient stop, a slider)
        // resolves to the backdrop and would close the modal in the middle of an edit. A press that
        // goes down on the backdrop cannot be that drag.

        /// <summary>
        /// Closes a modal when the press lands on its dim backdrop rather than on the window inside
        /// it - call this on the modal's own root with the same thing its close button does.
        /// </summary>
        public static IDisposable SubscribeBackdropClose(this VisualElement backdrop, Action close)
        {
            if (backdrop == null) throw new ArgumentNullException(nameof(backdrop));
            if (close == null) throw new ArgumentNullException(nameof(close));

            backdrop.RegisterCallback<PointerDownEvent>(Callback);
            return Disposable.Create(() => backdrop.UnregisterCallback<PointerDownEvent>(Callback));

            void Callback(PointerDownEvent evt)
            {
                if (!ReferenceEquals(evt.target, backdrop)) return;

                evt.StopPropagation();
                close();
            }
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
        
        // A per-element display check is NOT a substitute for this one: UI Toolkit resolves
        // display:none by skipping the whole subtree, so a hidden ancestor leaves every descendant's
        // own resolvedStyle.display at Flex and its layout at whatever it was before it went hidden.
        // Reading either of those on the element itself therefore reports "visible" for a subtree
        // that is not being laid out at all - which is exactly the case per-frame work wants to skip.

        /// <summary>
        /// True when this element and every one of its ancestors is displayed (nothing in the chain
        /// sits at display:none), i.e. this subtree is actually being laid out. Says nothing about
        /// panel attachment - check <c>panel != null</c> separately when that matters.
        /// </summary>
        public static bool IsDisplayedInHierarchy(this VisualElement element)
        {
            if (element == null) return false;

            for (var current = element; current != null; current = current.hierarchy.parent)
                if (current.resolvedStyle.display == DisplayStyle.None) return false;
            return true;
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