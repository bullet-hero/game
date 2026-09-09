using BH.Services.Shared.UI;
using UnityEngine.UIElements;

namespace BH.Services.Shared.Utils
{
    /// <summary>
    /// Guards global keyboard shortcuts (Delete, Space, ...) that are bound as raw InputSystem
    /// actions and therefore fire regardless of UI Toolkit focus - without this, e.g. Delete-ing a
    /// character while renaming an object in a TextField also deletes the selected object/keyframe,
    /// and Space typed into a text field also toggles play/pause.
    /// </summary>
    public static class UIFocusUtils
    {
        /// <summary> True if the current UI Toolkit focus is inside a field that accepts raw
        /// keyboard text/character input - walks up from the focused element since focus on a
        /// composite field (Vector2Field, RectField, ...) actually lands on one of its inner
        /// sub-fields, not the composite field itself. </summary>
        public static bool IsEditingText(VisualElement root)
        {
            var focused = root?.panel?.focusController?.focusedElement as VisualElement;

            while (focused != null)
            {
                switch (focused)
                {
                    case TextField:
                    case IntegerField:
                    case UnsignedIntegerField:
                    case FloatField:
                    case DoubleField:
                    case LongField:
                    case Vector2Field:
                    case Vector2IntField:
                    case Vector3Field:
                    case Vector3IntField:
                    case Vector4Field:
                    case RectField:
                    case RectIntField:
                    case BoundsField:
                    case BoundsIntField:
                        return true;
                }

                focused = focused.parent;
            }

            return false;
        }

        /// <summary> True if the current UI Toolkit focus is on the given container itself or on
        /// one of its descendants - walks up from the focused element for the same reason as
        /// IsEditingText/IsUsingSlider. </summary>
        public static bool IsFocusInside(VisualElement container)
        {
            var focused = container?.panel?.focusController?.focusedElement as VisualElement;

            while (focused != null)
            {
                if (focused == container) return true;
                focused = focused.parent;
            }

            return false;
        }

        // "Nothing is focused" is the ordinary state of this screen - a VisualElement is not focusable
        // unless it asks to be, so clicking the viewport focuses nothing at all. That is why this
        // asks whether focus is somewhere ELSE rather than whether it is here: a guard written the
        // other way round would deny the avatar its input for the whole session until the author
        // happened to click a focusable control.

        /// <summary> True if something is focused and it is NOT inside <paramref name="container"/>. </summary>
        public static bool IsFocusOutside(VisualElement container)
        {
            var focused = container?.panel?.focusController?.focusedElement as VisualElement;
            if (focused == null) return false;

            while (focused != null)
            {
                if (focused == container) return false;
                focused = focused.parent;
            }

            return true;
        }

        /// <summary> True if the current UI Toolkit focus is inside a slider/scrollbar that
        /// consumes raw keyboard input (arrow keys, ...) itself - walks up from the focused
        /// element for the same reason as IsEditingText (focus can land on an inner sub-element,
        /// e.g. a Scroller's drag container, not the Slider/ScrollView itself). </summary>
        public static bool IsUsingSlider(VisualElement root)
        {
            var focused = root?.panel?.focusController?.focusedElement as VisualElement;

            while (focused != null)
            {
                switch (focused)
                {
                    case Slider:
                    case SliderInt:
                    case Scroller:
                    case ScrollView:
                        return true;
                }

                focused = focused.parent;
            }

            return false;
        }

        /// <summary> Registers a capture-phase guard on <paramref name="root"/> that swallows
        /// NavigationMoveEvent (the arrow-key/Tab/gamepad-stick focus-switching event UI Toolkit's
        /// runtime panel generates by default) before it reaches any focusable element or the
        /// panel's built-in focus-switch handling - disabling keyboard/gamepad focus navigation
        /// for the whole subtree under root, while leaving mouse-click focus and everything else
        /// (typing in a focused TextField, etc.) untouched. </summary>
        public static void DisableFocusNavigation(VisualElement root)
        {
            root.RegisterCallback<NavigationMoveEvent>(OnNavigationMove, TrickleDown.TrickleDown);
        }

        // A MARKED SUBTREE IS THE ONE EXCEPTION, and it is what lets a screen inside the editor
        // navigate while the editor around it stays deliberately dead. The editor kills navigation
        // for a real reason - `RawView` and `FrameHierarchyView` handle all four arrows themselves,
        // and letting the ring move as well would move a selection twice per press - but that
        // reason does not extend to its two full-screen settings screens, which are ordinary
        // button-and-field screens and hold the only way out of the editor for a player who arrived
        // with a pad.
        //
        // `nav-layer` is read rather than a second class invented, because it already means exactly
        // this: navigation happens here.
        private static void OnNavigationMove(NavigationMoveEvent e)
        {
            if (e.target is VisualElement target && IsInsideNavigationLayer(target)) return;

            e.StopPropagation();
            ((VisualElement)e.currentTarget).focusController?.IgnoreEvent(e);
#pragma warning disable CS0618 // Type or member is obsolete
            e.PreventDefault();
#pragma warning restore CS0618 // Type or member is obsolete
        }

        private static bool IsInsideNavigationLayer(VisualElement element)
        {
            for (var e = element; e != null; e = e.parent)
                if (e.ClassListContains(NavigationScan.LayerClass))
                    return true;

            return false;
        }
    }
}