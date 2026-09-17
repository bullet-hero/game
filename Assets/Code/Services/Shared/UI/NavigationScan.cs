using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.Shared.UI
{
    // The pure half of focus navigation: which subtree owns it, and what inside that subtree should
    // be focused first. Everything here is a function of the element TREE alone - no panel, no
    // layout, no input - which is what makes it testable with a detached hierarchy and no editor
    // running, the discipline `InputPlatformRules` and `OrientationMath` already keep for their own
    // per-platform answers.
    //
    // `Services.Root`'s `UINavigationService` is the only thing that acts on these answers. It lives
    // there because it owns the panel root; the answers live HERE because the level editor needs two
    // of them as well - its escape hatch marks one screen a layer while the rest of that screen stays
    // deliberately un-navigable.
    //
    // THE CLASSES ARE READ, NEVER MATCHED. Three of the four are `ClassListContains` tests and have
    // no stylesheet entry at all, exactly like `safe-area-bleed`/`safe-area-ignore`: a screen opts in
    // by wearing a class in its own `.uxml`, with no registration and no C# per screen. The fourth,
    // `nav-visible`, IS matched by USS and is written by the service onto the ACTIVE LAYER - never
    // onto the panel root, which cost a full restyle of the whole tree per toggle; see
    // `UINavigationService.SetNavigationVisible` and the block beside `.portrait` in `Style.uss`.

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

        // AN OPEN DROPDOWN IS NOT PART OF ANY SCREEN. UI Toolkit adds its list straight to the PANEL
        // ROOT (measured: a child of the visual tree carrying this class, a sibling of both hosts),
        // so it belongs to no navigation layer at all - and the boundary, which pushes focus back
        // into the active layer, threw the player out of the list the instant they opened it.
        //
        // The list brings its own navigation, so the correct thing is to stand aside entirely while
        // one is open. The class is Unity's own (`GenericDropdownMenu`), which is why it is a string
        // here rather than something this project sets.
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

        // DEPTH-FIRST, AND THE LAST ONE WINS, because document order IS paint order. A view shown
        // later is authored later in `Root.uxml`, and `ViewManager` brings a shown view to the front
        // of its own parent when `AutoSorting` is on - so reading the live child order is reading
        // what the renderer actually paints last, and no table of "which overlay outranks which" can
        // exist to disagree with it.
        //
        // A layer does not stop the descent into ITSELF, which is what makes a modal authored inside
        // a screen work: `game-pause-view` is a SIBLING of `game-screen` inside the same host, and
        // `dangerous-action-container` sits in `overlay-host` - one rule finds both.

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

        // Order of preference, and the middle rung is the one carrying the requirement that a screen
        // starts on its first active BUTTON. A `Toggle` or a `TextField` earlier in the tree is a
        // worse place to land: the level browser's search field is the first focusable element on
        // that screen, and starting there would type every key press into it instead of moving.

        /// <summary> What <paramref name="layer"/> should focus when it becomes active, or null when
        /// nothing in it can take focus. </summary>
        public static VisualElement FindFirstTarget(VisualElement layer)
        {
            if (layer == null) return null;

            return FindFirst(layer, MarkedFilter)
                   ?? FindFirst(layer, ButtonFilter)
                   ?? FindFirst(layer, AnyFilter);
        }

        // The tree half of the search; `NavigationGeometry` is the arithmetic half, kept apart from
        // it so the arithmetic is testable with plain rectangles and this part is testable with a
        // detached hierarchy. Rectangles are taken in the LAYER's own coordinates, so a scrolled
        // container's contents compare correctly against everything outside it.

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

        // A SCROLLED LIST IS SEARCHED BEFORE THE SCREEN AROUND IT, and geometry alone cannot say so.
        // The level browser's results sit directly under the filter row, so the card scrolled just
        // off the top of the viewport is FURTHER from the focused card than the Refresh button
        // above the viewport is - by exactly the distance the list has scrolled. Pressing Up
        // therefore left the list instead of scrolling it, and the player could not get back to the
        // top at all: there was no longer anything below to walk down from.
        //
        // Searching the scrolling container first says the real rule - a directional move leaves a
        // list only when the list has nothing that way - and it costs nothing anywhere else, since a
        // layer with no ScrollView in it answers null and takes the same path as before.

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

        // A CONTROL THAT READS ITS OWN AXIS KEEPS IT. A focused slider answers Left and Right by
        // moving its value - that is what the control IS - so a directional move along that axis is
        // not a navigation move at all and must reach the slider instead of being spent on the ring.
        // Consuming every direction is otherwise correct and is what stops a ScrollView from paging
        // (see `NavigationGeometry`'s header); this is the one exception, and it is a property of the
        // control rather than of the screen.
        //
        // The cross axis still navigates, which is what lets a player leave a slider at all.
        //
        // A CARET OWNS BOTH AXES, and that is not a convenience - `UI/Navigate`'s Keyboard scheme is
        // bound to WASD as well as the arrows, so every `w` typed into a field was ALSO an Up move
        // and the ring took the focus out of the field mid-word. The arrows were the same defect
        // worn differently: they moved the ring instead of the caret. Nothing can be trapped by
        // swallowing all four, because `ExcludeTextEntry` takes every text field out of directional
        // navigation - the only way focus reaches one is a click or a tap, which is a player who has
        // a pointer to leave with.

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

        // `NavigateFocusRing.IsNavigable` restated, because that type is `internal` and cannot be
        // called. `delegatesFocus` is what excludes a COMPOSITE control - a Toggle, a DropdownField,
        // a Slider, a TextField all delegate to an inner `__input` child, and the ring lands on that
        // child rather than on the control. This walk reaches the same child by descending, so both
        // agree without either knowing about the other.
        //
        // `excludeFromFocusRing` is the fourth term the engine tests and it is `internal` as well,
        // which is the entire reason `nav-skip` exists rather than being a wrapper over it.

        /// <summary> Whether the engine's own focus ring would consider this element a target. </summary>
        public static bool IsNavigable(VisualElement element)
            => element != null && element.canGrabFocus && element.tabIndex >= 0 && !element.delegatesFocus;

        // `resolvedStyle` rather than `style`, and the pair rather than either alone: this is exactly
        // what `NavigateFocusRing.IsActive` tests, so an element this returns false for is one the
        // engine would refuse to focus anyway. It answers correctly on a DETACHED element too -
        // an inline `style.display` resolves with no panel and no layout pass, which is what keeps
        // every rule above unit-testable.

        /// <summary> Whether an element is drawn and enabled, the pair the engine's ring tests. </summary>
        public static bool IsDisplayed(VisualElement element)
            => element != null
               && element.resolvedStyle.display != DisplayStyle.None
               && element.enabledInHierarchy;

        // A FIELD IS NOT A NAVIGATION TARGET WHILE THERE IS NO WAY TO TYPE INTO IT. A pad reaching a
        // text field can focus it and edit it - the Input System delivers a submit and the field
        // takes it - but there is no on-screen keyboard on a desktop or a console, so what the
        // player gets is a caret they cannot fill and a control the ring then has to be steered back
        // out of. Until a virtual keyboard exists, fields are reachable by pointer and by nothing
        // else.
        //
        // `tabIndex = -1` is how that is said, and it is said to the ENGINE'S ring rather than to
        // this file's: `NavigateFocusRing.IsNavigable` tests `tabIndex >= 0`, so a negative index
        // removes an element from directional navigation while leaving a mouse click free to focus
        // it - the focus controller does not consult the ring for a pointer press. Setting
        // `focusable = false` instead would take the pointer away too.
        //
        // The type list mirrors `UIFocusUtils.IsEditingText`, which asks the same question from the
        // other end (is the player typing right now, so a polled shortcut must hold its fire). Two
        // lists is one more than ideal; one list cannot serve both, because that one walks UP from
        // the focused element and this one walks DOWN from a layer.

        // A TAB STRIP IS THE ONLY WAY INTO A TABBED SCREEN, AND UNITY SHIPS IT UNREACHABLE. `Tab`,
        // `TabView` and `Tab.tabHeader` are all `focusable = false`, so on the settings screen the
        // header row (Back, the per-tab reset and its `?`) and the CONTENT of the open tab are two
        // islands with nothing focusable between them: a pad walks the header row forever and never
        // reaches a single dropdown or slider. Making the header focusable is what joins them, and
        // it lands the focus exactly where a mouse player would click.
        //
        // `Tab.tabHeader` is public, so no reflection is needed - `TabHeaderScroll` in this project
        // already reaches for it, for the neighbouring reason that a `tooltip` authored in UXML
        // lands on the tab's CONTENT rather than on the button in the strip.
        //
        // Switching the tab is not done here: the header is a focus target, and what a submit on it
        // means belongs to the screen that owns the TabView.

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