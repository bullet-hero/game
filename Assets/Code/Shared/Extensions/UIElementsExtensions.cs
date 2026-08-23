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

        // A FIELD'S CAPTION AND ITS VALUE ARE THE SAME EVENT, and nothing but this tells them apart.
        // `BaseField<T>.label` writes through to `labelElement.text`; `TextElement.text` IS
        // `((INotifyValueChanged<string>)this).value`, and that setter DISPATCHES a
        // `ChangeEvent<string>` whenever the element sits on a panel. The event bubbles, so it
        // reaches the field itself, where a `ChangeEvent<string>` callback cannot tell it from the
        // player having picked a new value - and reads the CAPTION as the value.
        //
        // Localization is what made it fire. A caption only changes when the language does, and an
        // authored English `label="Language"` equals its own English entry, so nothing moved until a
        // language was picked. Then the language dropdown wrote its own caption into
        // `GeneralSettings.Language` ("Язык"), which matches no locale, so the fallback took the UI
        // straight back to English - and the English caption wrote "Language" over the setting.
        //
        // Killed at the PANEL ROOT in the TRICKLE-DOWN phase, which is what makes one call cover a
        // whole screen: the event dies before it reaches the caption or any of its ancestors, so no
        // subscriber anywhere in the tree has to know this exists. That beats filtering inside each
        // subscription helper, which would leave every raw `RegisterValueChangedCallback` exposed.
        // Nothing loses anything: a Label has a `value` only because every TextElement implements
        // `INotifyValueChanged<string>`, and no code here listens for one.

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