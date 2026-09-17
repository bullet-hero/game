using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.Shared.UI
{
    // WHY A TAB STRIP NEEDS TELLING TO LOOK AGAIN. `TabView` decides whether to show its two scroll
    // arrows in `UpdateButtons`, and the only thing that calls it is a `GeometryChangedEvent` on the
    // TabView's own header container or on its viewport - which early-outs unless the RECT SIZE
    // moved. Both of those are stretched by the layout around them, so on a docked panel neither
    // ever changes width again after the screen is first laid out.
    //
    // What DOES change is what is inside the strip: a tab header is measured from its caption, the
    // caption arrives from a localized binding that resolves off an Addressable table, and the font
    // it is measured in is not the final one until its glyphs are in the atlas. So the headers are
    // re-measured a frame or more after the first layout, the container they overflow keeps exactly
    // the width it had, and the answer TabView is still showing was computed from the measurement
    // before last. On the Settings screen that read as a pair of arrows on a strip that fits, which
    // went away the moment anything else on the screen resized - clicking a tab, for instance.
    //
    // THE RULE IS TABVIEW'S OWN, RESTATED RATHER THAN REACHED. `UpdateButtons` is private and the
    // arrows' `display` is written INLINE, which beats every USS rule, so there is no way to answer
    // this from a stylesheet and no supported way to ask the TabView to answer it again. Dispatching
    // a synthetic GeometryChangedEvent at it would work and was rejected: that event bubbles to
    // every ancestor with rects describing an element none of them asked about. Restating two
    // comparisons is smaller and says what it does.
    //
    // WHAT IS WATCHED IS EACH TAB HEADER, not the container - a header's own rect is exactly the
    // thing that moves when its caption is re-measured, and it is the signal TabView does not have.

    /// <summary> Keeps a TabView's scroll arrows in step with a strip whose CONTENT is re-measured
    /// after the strip itself has stopped changing size. </summary>
    public sealed class TabStripArrows : IDisposable
    {
        // The same epsilon TabView compares its own scrollable width against, so the two never
        // disagree about a strip that is a rounding error away from fitting.

        /// <summary> Overflow below this many points is not an overflow. </summary>
        public const float Threshold = 0.001f;

        private readonly VisualElement _header;
        private readonly VisualElement _viewport;
        private readonly VisualElement _next;
        private readonly VisualElement _previous;
        private readonly List<VisualElement> _watched = new();

        /// <summary> How far the strip can be scrolled: what it takes minus what it has, never
        /// negative. </summary>
        public static float ScrollableWidth(float stripWidth, float frameWidth)
            => Mathf.Max(0f, stripWidth - frameWidth);

        /// <summary> Whether the strip overflows its frame at all. Either width being unmeasured
        /// answers false - an arrow is never shown off a frame that has no size yet. </summary>
        public static bool NeedsArrows(float stripWidth, float frameWidth)
        {
            if (float.IsNaN(stripWidth) || float.IsNaN(frameWidth)) return false;
            if (stripWidth <= 0f || frameWidth <= 0f) return false;

            return ScrollableWidth(stripWidth, frameWidth) > Threshold;
        }

        // The left arrow has a second condition of its own, and it is the reason this is not one
        // answer for both: a strip that overflows but has not been scrolled yet has nothing to the
        // left of it. TabView scrolls by translating the header container, so a strip at its start
        // sits at x = 0 and every scrolled position is negative.

        /// <summary> Whether the PREVIOUS arrow is worth showing, given the strip's own translation. </summary>
        public static bool NeedsPrevious(bool needsArrows, float translateX)
            => needsArrows && translateX < 0f;

        /// <param name="tabView"> The strip to watch. Every step below is guarded by one null, so a
        /// UI Toolkit release that renames the header container or either arrow leaves the TabView
        /// working exactly as it shipped rather than throwing out of a screen's construction. </param>
        public TabStripArrows(TabView tabView)
        {
            _viewport = tabView?.contentViewport;
            _header = _viewport?.Q<VisualElement>(className: TabView.headerContainerClassName);
            if (_header == null) return;

            _next = _viewport.Q<VisualElement>(className: TabView.nextButtonUssClassName);
            _previous = _viewport.Q<VisualElement>(className: TabView.previousButtonUssClassName);
            if (_next == null || _previous == null)
            {
                _header = null;
                return;
            }

            foreach (var tab in tabView.Query<Tab>().ToList())
            {
                var tabHeader = tab.tabHeader;
                if (tabHeader == null) continue;

                _watched.Add(tabHeader);
                tabHeader.RegisterCallback<GeometryChangedEvent>(OnTabHeaderGeometry);
            }
        }

        private void OnTabHeaderGeometry(GeometryChangedEvent evt) => Refresh();

        // MEASURED OFF THE HEADERS, NOT OFF THE CONTAINER. The container is stretched to the frame by
        // the layout around it, so its own rect never reports the overflow - the tab headers inside
        // it are what stick out, and the right-most edge of them is how far the strip really
        // reaches. TabView asks `VisualElement.boundingBox` for the same number, and that property
        // is internal to UnityEngine.UIElements; the union of the children IS what it computes.
        //
        // Deliberately read off `layout` rather than off anything transformed: TabView scrolls the
        // strip by TRANSLATING the container, so a measure that saw the translate would answer a
        // different width at every scroll position - and the question here is how wide the strip is,
        // which does not change when it is scrolled.

        /// <summary> How far the strip's content reaches inside the container, in points. </summary>
        private float StripWidth()
        {
            var width = _header.layout.width;

            foreach (var child in _header.Children())
            {
                var edge = child.layout.xMax;
                if (!float.IsNaN(edge) && edge > width) width = edge;
            }

            return width;
        }

        // Writing display INLINE is not a liberty taken here, it is the only register TabView's own
        // answer is written in; anything softer would lose to it.

        /// <summary> Re-answers the arrow question from the strip as it measures right now. </summary>
        public void Refresh()
        {
            if (_header == null) return;

            var needed = NeedsArrows(StripWidth(), _viewport.layout.width);

            _next.style.display = needed ? DisplayStyle.Flex : DisplayStyle.None;
            _previous.style.display = NeedsPrevious(needed, _header.resolvedStyle.translate.x)
                ? DisplayStyle.Flex
                : DisplayStyle.None;
        }

        public void Dispose()
        {
            foreach (var tabHeader in _watched)
                tabHeader.UnregisterCallback<GeometryChangedEvent>(OnTabHeaderGeometry);

            _watched.Clear();
        }
    }
}
