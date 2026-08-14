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

        // UI Toolkit cannot scissor-clip across a group transform, so a ScrollView's own clip falls
        // back to a STENCIL mask - and off Renderer2D that mask does not work: the content is laid
        // out, hit-testable and correctly positioned, and either never appears or is never clipped,
        // with nothing logged either way. Every symptom of it looks like a layout bug (a panel's
        // content drawn over the tab bar above it, a settings list spilling under the buttons below
        // it, an open dropdown showing no text) and none of them are.
        //
        // ScrollView tags its OWN contentContainer with GroupTransform, in its constructor. That
        // element exists in no `.uxml`, and `usage-hints` is an element attribute rather than a USS
        // property, so no selector reaches it either - clearing the hint in code is the only way.
        // Nothing depends on it for correctness; it is a scroll-performance optimization, and
        // dropping it puts the clip back on the scissor path, which needs no stencil and is
        // therefore independent of whichever renderer the project ships with.

        /// <summary> Puts this ScrollView's clipping back on the scissor path. </summary>
        public static void ClearGroupTransform(this ScrollView view)
        {
            if (view?.contentContainer == null) return;
            view.contentContainer.usageHints &= ~UsageHints.GroupTransform;
        }

        /// <summary> The same, for every ScrollView in a subtree (this element included). Safe to
        /// re-run: clearing an already-cleared hint is a no-op. </summary>
        public static void ClearGroupTransforms(this VisualElement root)
        {
            if (root == null) return;
            if (root is ScrollView self) self.ClearGroupTransform();
            root.Query<ScrollView>().ForEach(view => view.ClearGroupTransform());
        }

        // ScrollView is the hint's best-known source, not its only one: a control can set it on any
        // element it builds in code, and a dropdown menu is exactly that - built fresh per open, out of
        // elements no `.uxml` declares. Clearing only the ScrollViews inside one left its own containers
        // grouped, so the menu kept the stencil path and kept drawing nothing. Every element in a menu
        // is a handful, so the deep sweep costs nothing where it is used.

        /// <summary> Clears the group-transform hint on every element in a subtree, whatever set it. </summary>
        public static void ClearGroupTransformsDeep(this VisualElement root)
        {
            if (root == null) return;

            root.usageHints &= ~UsageHints.GroupTransform;
            if (root is ScrollView view) view.ClearGroupTransform();

            // hierarchy.Children(), not Children(): the second one is the CONTENT view, so on a
            // ScrollView it skips the viewport and the scrollers - the very elements a clip lives on.
            foreach (var child in root.hierarchy.Children())
                child.ClearGroupTransformsDeep();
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