using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.Shared.UI
{
    // TabView shows its arrows from UpdateButtons, called only when a rect SIZE moves; headers re-measure
    // after captions and fonts load without moving the container, so the arrows go stale. TabView's two
    // comparisons are restated off each header's rect (private; a synthetic event would bubble).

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

        // The left arrow also needs a scrolled strip: TabView scrolls by translating the container, so x = 0
        // is the start.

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

        // Measured off the HEADERS' union (the container is stretched, TabView's boundingBox is internal),
        // off `layout` not transformed rects: the scroll translate would change the answer per position.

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
