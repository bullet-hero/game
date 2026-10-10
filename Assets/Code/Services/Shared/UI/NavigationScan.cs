using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.Shared.UI
{
    // The pure half of focus navigation (which subtree owns it, what to focus first): a function of the TREE
    // alone. UINavigationService (Services.Root) is the only actor. Classes are READ, not matched by USS,
    // except `nav-visible`, written onto the ACTIVE LAYER, never the panel root.

    /// <summary>
    /// Which subtree owns focus navigation, and where focus should start inside it.
    /// </summary>
    public static class NavigationScan
    {
        /// <summary>Marks a subtree that owns navigation while it is displayed.</summary>
        public const string LayerClass = "nav-layer";

        /// <summary>Marks the element its layer should focus first, overriding the default rule.</summary>
        public const string FirstClass = "nav-first";

        /// <summary>Marks a subtree navigation must never enter.</summary>
        public const string SkipClass = "nav-skip";

        /// <summary>On the active layer (and on any registered ring scope) while the focus ring
        /// should be drawn.</summary>
        public const string VisibleClass = "nav-visible";

        // A dropdown list is added to the PANEL ROOT, so it belongs to no layer and the boundary would throw
        // the player out of it: stand aside while one is open. The class is Unity's own
        // (GenericDropdownMenu).
        private const string DropdownClass = "unity-base-dropdown";

        /// <summary> Whether a dropdown list is open anywhere under <paramref name="panelRoot"/>. </summary>
        public static bool IsDropdownOpen(VisualElement panelRoot)
        {
            if (panelRoot == null) return false;

            for (var i = 0; i < panelRoot.childCount; i++)
            {
                var child = panelRoot[i];
                if (child.ClassListContains(DropdownClass) && IsDisplayed(child)) return true;
            }

            return false;
        }

        // DEPTH-FIRST, LAST ONE WINS: document order IS paint order (ViewManager fronts a shown view), so no
        // priority table can disagree. A layer does not stop the descent into itself, so a modal authored
        // inside a screen works (game-pause-view beside game-screen).

        /// <summary> The innermost, last-painted displayed layer under <paramref name="container"/>,
        /// or null when nothing under it claims one. </summary>
        public static VisualElement FindLayer(VisualElement container)
        {
            if (container == null) return null;

            VisualElement found = null;

            for (var i = 0; i < container.childCount; i++)
            {
                var child = container[i];

                if (!IsDisplayed(child)) continue;
                if (child.ClassListContains(SkipClass)) continue;

                var nested = FindLayer(child);

                if (nested != null) found = nested;
                else if (child.ClassListContains(LayerClass)) found = child;
            }

            return found;
        }

        // Preference: the middle rung wants the first active BUTTON; a TextField landing first would eat
        // every key.

        /// <summary> What <paramref name="layer"/> should focus when it becomes active, or null when
        /// nothing in it can take focus. </summary>
        public static VisualElement FindFirstTarget(VisualElement layer)
        {
            if (layer == null) return null;

            return FindFirst(layer, MarkedFilter)
                   ?? FindFirst(layer, ButtonFilter)
                   ?? FindFirst(layer, AnyFilter);
        }

        // The tree half; NavigationGeometry is the arithmetic. Rects are in the LAYER's coordinates, so
        // scrolled content compares correctly against everything outside it.

        /// <summary> The navigable element lying in <paramref name="direction"/> from
        /// <paramref name="from"/>, or null when nothing does. </summary>
        public static VisualElement FindInDirection(VisualElement layer, VisualElement from,
            NavDirection direction)
        {
            if (layer == null || from == null) return null;

            var candidates = new List<VisualElement>();
            Collect(layer, candidates);
            if (candidates.Count == 0) return null;

            var origin = RectIn(layer, Anchor(candidates, from) ?? from);

            var rects = new List<Rect>(candidates.Count);
            foreach (var candidate in candidates) rects.Add(RectIn(layer, candidate));

            // The origin is in the list too and would always score as the nearest thing to itself,
            // so it is removed by making its own rectangle unreachable rather than by index - the
            // focused element may be an inner input whose index is not the one that matched.
            for (var i = 0; i < candidates.Count; i++)
                if (candidates[i] == from || candidates[i].Contains(from))
                    rects[i] = new Rect(float.NaN, float.NaN, 0f, 0f);

            var best = NavigationGeometry.FindBest(origin, rects, direction);
            return best >= 0 ? candidates[best] : null;
        }

        // Focus can sit on a composite control's inner input, which IS in the collected order, or on
        // the control itself, which is not - so an exact miss falls back to the nearest ancestor
        // that is.
        private static VisualElement Anchor(List<VisualElement> order, VisualElement from)
        {
            if (order.Contains(from)) return from;

            for (var e = from.parent; e != null; e = e.parent)
                if (order.Contains(e))
                    return e;

            return null;
        }

        private static Rect RectIn(VisualElement space, VisualElement element)
            => element.ChangeCoordinatesTo(space, element.contentRect);

        // A SCROLLED LIST IS SEARCHED BEFORE THE SCREEN AROUND IT: the card scrolled off the top is FURTHER
        // than the button above the viewport, so Up would leave the list. A move leaves a list only when it
        // has nothing that way.

        /// <summary> Where a directional move from <paramref name="from"/> should look first: the
        /// content of the nearest scrolling ancestor inside <paramref name="layer"/>, or null when
        /// there is none. </summary>
        public static VisualElement FindScrollScope(VisualElement layer, VisualElement from)
        {
            if (layer == null || from == null) return null;

            for (var element = from.parent; element != null && element != layer; element = element.parent)
                if (element is ScrollView scroll)
                    return scroll.contentContainer;

            return null;
        }

        // A control that reads its own axis KEEPS it (a slider takes Left/Right). A CARET OWNS BOTH AXES:
        // Navigate's Keyboard scheme is WASD too, so a typed `w` was an Up move. Nothing is trapped: text
        // fields are out of navigation and reached by pointer only.

        /// <summary> Whether the control <paramref name="from"/> sits in answers
        /// <paramref name="direction"/> itself. </summary>
        public static bool OwnsDirection(VisualElement layer, VisualElement from, NavDirection direction)
        {
            if (from == null) return false;

            for (var element = from; element != null && element != layer; element = element.parent)
            {
                if (IsTextEntry(element)) return true;

                var axis = SliderAxis(element);
                if (axis == null) continue;

                return axis.Value == SliderDirection.Horizontal
                    ? direction is NavDirection.Left or NavDirection.Right
                    : direction is NavDirection.Up or NavDirection.Down;
            }

            return false;
        }

        // MinMaxSlider has no `direction` of its own - it is horizontal by construction.
        private static SliderDirection? SliderAxis(VisualElement element) => element switch
        {
            Slider slider => slider.direction,
            SliderInt slider => slider.direction,
            MinMaxSlider => SliderDirection.Horizontal,
            _ => null,
        };

        /// <summary> The navigable element after (or before) <paramref name="from"/> in document
        /// order within <paramref name="layer"/>, or null at either end. </summary>
        public static VisualElement FindAdjacent(VisualElement layer, VisualElement from, bool forward)
        {
            if (layer == null || from == null) return null;

            var order = new List<VisualElement>();
            Collect(layer, order);

            // The focused element may be an inner input of a composite control, which the walk
            // reaches, or the control itself, which it does not - so an exact miss falls back to
            // whichever ancestor IS in the order.
            var index = order.IndexOf(from);
            if (index < 0)
            {
                for (var e = from.parent; e != null && index < 0; e = e.parent) index = order.IndexOf(e);
                if (index < 0) return null;
            }

            var next = index + (forward ? 1 : -1);
            return next >= 0 && next < order.Count ? order[next] : null;
        }

        /// <summary> Every navigable element under <paramref name="container"/>, in document order,
        /// appended to <paramref name="into"/>. </summary>
        public static void Collect(VisualElement container, List<VisualElement> into)
        {
            if (container == null || into == null) return;

            for (var i = 0; i < container.childCount; i++)
            {
                var child = container[i];

                if (!IsDisplayed(child)) continue;
                if (child.ClassListContains(SkipClass)) continue;
                if (child.ClassListContains(LayerClass)) continue;

                if (IsNavigable(child)) into.Add(child);

                Collect(child, into);
            }
        }

        /// <summary> The first navigable descendant matching <paramref name="accept"/>, in document
        /// order, without entering a nested layer or a skipped subtree. </summary>
        public static VisualElement FindFirst(VisualElement container, Func<VisualElement, bool> accept)
        {
            if (container == null || accept == null) return null;

            for (var i = 0; i < container.childCount; i++)
            {
                var child = container[i];

                if (!IsDisplayed(child)) continue;
                if (child.ClassListContains(SkipClass)) continue;

                // A nested layer's contents belong to that layer, not to this one - the same
                // boundary FindLayer draws, applied from the other side.
                if (child.ClassListContains(LayerClass)) continue;

                if (IsNavigable(child) && accept(child)) return child;

                var nested = FindFirst(child, accept);
                if (nested != null) return nested;
            }

            return null;
        }

        // NavigateFocusRing.IsNavigable restated (it is internal). delegatesFocus excludes COMPOSITE controls
        // (their inner __input child is reached by descending); `nav-skip` exists as excludeFromFocusRing is
        // internal.

        /// <summary> Whether the engine's own focus ring would consider this element a target. </summary>
        public static bool IsNavigable(VisualElement element)
            => element != null && element.canGrabFocus && element.tabIndex >= 0 && !element.delegatesFocus;

        // resolvedStyle, the pair: what NavigateFocusRing.IsActive tests, and right on a DETACHED element
        // too.

        /// <summary> Whether an element is drawn and enabled, the pair the engine's ring tests. </summary>
        public static bool IsDisplayed(VisualElement element)
            => element != null
               && element.resolvedStyle.display != DisplayStyle.None
               && element.enabledInHierarchy;

        // NO WAY TO TYPE, NO TARGET (no on-screen keyboard on desktop or console). tabIndex = -1 says it to
        // the ENGINE's ring yet a click still focuses; focusable = false would take the pointer too. Mirrors
        // UIFocusUtils.IsEditingText (walks UP from the focus; this walks DOWN from a layer).

        // A TAB STRIP IS THE ONLY WAY INTO A TABBED SCREEN and Tab, TabView, Tab.tabHeader ship focusable =
        // false: header row and content are two islands. Making the header focusable joins them (tabHeader is
        // public). Switching the tab is the owning screen's business, not done here.

        /// <summary> Makes every tab header under <paramref name="container"/> a navigation target.
        /// Answers how many it moved. </summary>
        public static int IncludeTabHeaders(VisualElement container)
        {
            if (container == null) return 0;

            var included = 0;

            for (var i = 0; i < container.childCount; i++)
            {
                var child = container[i];

                if (child is Tab { tabHeader: not null } tab && !tab.tabHeader.focusable)
                {
                    tab.tabHeader.focusable = true;
                    included++;
                }

                included += IncludeTabHeaders(child);
            }

            return included;
        }

        /// <summary> Whether this element is a text-entry control, in the sense that focusing it
        /// puts a caret somewhere. </summary>
        public static bool IsTextEntry(VisualElement element) => element switch
        {
            TextField or IntegerField or UnsignedIntegerField or FloatField or DoubleField
                or LongField or Vector2Field or Vector2IntField or Vector3Field or Vector3IntField
                or Vector4Field or RectField or RectIntField or BoundsField or BoundsIntField => true,
            _ => false,
        };

        /// <summary> Takes every text-entry control under <paramref name="container"/> out of
        /// directional navigation, leaving it clickable. Answers how many it moved. </summary>
        public static int ExcludeTextEntry(VisualElement container)
        {
            if (container == null) return 0;

            var excluded = 0;

            for (var i = 0; i < container.childCount; i++)
            {
                var child = container[i];

                if (IsTextEntry(child))
                {
                    excluded += Exclude(child);
                    continue;
                }

                excluded += ExcludeTextEntry(child);
            }

            return excluded;
        }

        // The field itself delegates focus, so it is not the element the ring would have taken -
        // its inner input is. Both are marked anyway: which descendant carries focus is a UI Toolkit
        // implementation detail, and one that has already changed between versions.
        private static int Exclude(VisualElement field)
        {
            var excluded = 0;

            if (field.tabIndex >= 0)
            {
                field.tabIndex = -1;
                excluded++;
            }

            for (var i = 0; i < field.childCount; i++) excluded += Exclude(field[i]);

            return excluded;
        }

        // Cached rather than written inline at the call sites: `FindFirstTarget` runs on every layer
        // change and a method group there allocates a fresh delegate each time.
        private static readonly Func<VisualElement, bool> MarkedFilter
            = element => element.ClassListContains(FirstClass);

        private static readonly Func<VisualElement, bool> ButtonFilter = element => element is Button;

        private static readonly Func<VisualElement, bool> AnyFilter = _ => true;
    }
}