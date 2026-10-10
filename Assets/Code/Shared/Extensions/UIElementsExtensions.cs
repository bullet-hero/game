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

        // Killed at the PANEL ROOT in the trickle-down phase, so one call covers a screen and no
        // subscriber has to know. A caption write dispatches a ChangeEvent<string> that bubbles to
        // the field. See Docs/Issues/LOCALIZATION_HISTORY.md.

        /// <summary> Stops a caption's own text changes from reaching the field around it as value
        /// changes. Call once per panel root. </summary>
        public static void StopLabelValueEchoes(this VisualElement root)
        {
            if (root == null) throw new ArgumentNullException(nameof(root));

            root.RegisterCallback<ChangeEvent<string>>(StopLabelValueEcho, TrickleDown.TrickleDown);
        }

        // Label, not TextElement: the text element INSIDE a TextField or a DropdownField is a plain
        // TextElement (or a PopupTextElement) and reports the control's real value, while a caption
        // is always a Label. Stopping every TextElement would silence typing.

        /// <summary> True when a <see cref="ChangeEvent{T}"/> of string is a caption talking about
        /// itself rather than a control reporting a value. </summary>
        public static bool IsLabelValueEcho(IEventHandler target) => target is Label;

        private static void StopLabelValueEcho(ChangeEvent<string> evt)
        {
            if (IsLabelValueEcho(evt.target)) evt.StopPropagation();
        }

        // A modal's root is its dim backdrop, so "pressed the backdrop" is `target == root`. PointerDown,
        // not click: a drag from inside the window ending outside clicks the common ancestor, the backdrop.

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

        // A per-element display check is no substitute: display:none skips the whole subtree, so a
        // descendant of a hidden ancestor still reads Flex on its own.

        /// <summary>
        /// True when this element and every ancestor is displayed, i.e. the subtree is laid out. Says
        /// nothing about panel attachment (check <c>panel != null</c>).
        /// </summary>
        public static bool IsDisplayedInHierarchy(this VisualElement element)
        {
            if (element == null) return false;

            for (var current = element; current != null; current = current.hierarchy.parent)
                if (current.resolvedStyle.display == DisplayStyle.None)
                    return false;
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