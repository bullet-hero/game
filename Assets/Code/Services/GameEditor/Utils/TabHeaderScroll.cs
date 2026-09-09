using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Utils
{
    // A TabView's header strip has a FIXED width and a growing number of tabs, and the editor's own
    // strips also carry a row of tool buttons laid over the right end of that same band (the five
    // timeline tabs each author a `#timeline-buttons` block, absolutely positioned at `bottom: 100%`
    // over the header). Nothing arbitrated between the two: the tabs were laid out across the whole
    // width and the buttons simply painted on top of whichever ones reached that far.
    //
    // Two decisions, and keeping them apart is the point.
    //
    // THE BUTTONS WIN. They are reserved out of the strip as a right margin, measured off the
    // overlay itself rather than written down as a number - the block holds a different count of
    // buttons per tab, and `--size-editor-tool-strip` moves. Only the ACTIVE tab is laid out at all
    // (every other `Tab` is `display: none`), so whichever overlay reports a geometry is the one
    // covering the header right now, which is what makes one measurement enough.
    //
    // THE TABS SCROLL, and this adds a SECOND way of doing it rather than replacing the first. UI
    // Toolkit's own answer is a pair of RepeatButtons that step the strip along
    // (`unity-tab-view__next-button`); this wraps the header container in a real ScrollView, which
    // gives the strip the drag this project's every other list already has. `Style.uss` used to say
    // it hid the pair and could not: `TabView.UpdateButtons` writes their `display` INLINE whenever
    // the strip overflows, which beats every USS rule, so the arrows are always there on a strip
    // this narrow. They are styled rather than fought (see the tabview block in `Style.uss`), and
    // Unity's own scrolling is not fought either - the transform the pair animates and the
    // ScrollView's own offset are two independent things and neither undoes the other.
    //
    // The header container is REPARENTED rather than rebuilt, since TabView holds the reference and
    // adds every tab header to it; Dispose puts it back.

    /// <summary> Makes one TabView's header strip scroll horizontally, and holds the right end of
    /// it clear of whatever the active tab lays over that band. </summary>
    public sealed class TabHeaderScroll : IDisposable
    {
        /// <summary> Tags the ScrollView this builds, so Style.uss can reach it - it exists only in
        /// code, so there is no markup to carry a class. </summary>
        public const string ScrollClass = "tab-header-scroll";

        private readonly TabView _tabView;
        private readonly VisualElement _viewport;
        private readonly VisualElement _header;
        private readonly ScrollView _scroll;
        private readonly string _overlayName;
        private readonly List<VisualElement> _overlays;

        /// <summary> Width currently held clear on the right, NaN while nothing has been measured. </summary>
        private float _reserved = float.NaN;

        /// <param name="overlayName"> Name of the element each tab lays over the right end of the
        /// header, or null for a TabView with no such overlay - the left and right panels, which
        /// then get the scrolling half of this and nothing else. </param>
        public TabHeaderScroll(TabView tabView, string overlayName = null)
        {
            _tabView = tabView;
            _viewport = tabView?.contentViewport;
            _header = _viewport?.Q<VisualElement>(className: TabView.headerContainerClassName);

            // Every step below is guarded by this one null: a UI Toolkit release that renames the
            // header container leaves the TabView working exactly as it shipped rather than throwing
            // out of a screen's construction.
            if (_header == null) return;

            _scroll = new ScrollView(ScrollViewMode.Horizontal)
            {
                horizontalScrollerVisibility = ScrollerVisibility.Hidden,
                verticalScrollerVisibility = ScrollerVisibility.Hidden,
            };
            _scroll.AddToClassList(ScrollClass);

            _viewport.hierarchy.Insert(0, _scroll);
            _scroll.Add(_header);

            _tabView.activeTabChanged += OnActiveTabChanged;

            if (string.IsNullOrEmpty(overlayName)) return;

            _overlayName = overlayName;
            _overlays = _tabView.Query<VisualElement>(overlayName).ToList();
            foreach (var overlay in _overlays)
                overlay.RegisterCallback<GeometryChangedEvent>(OnOverlayGeometry);
        }

        private void OnOverlayGeometry(GeometryChangedEvent evt)
        {
            if (evt.target is VisualElement overlay)
                Reserve(overlay.layout.width);
        }

        // A tab switch shows an overlay that was display:none until this moment, so its own geometry
        // event is what usually lands the new width - this covers the case where it already has one
        // (a tab shown, left and come back to), which fires nothing.
        private void OnActiveTabChanged(Tab previous, Tab current)
        {
            ScrollActiveIntoView();

            if (_overlayName == null || current == null) return;

            var overlay = current.Q<VisualElement>(_overlayName);
            if (overlay != null) Reserve(overlay.layout.width);
        }

        private void Reserve(float width)
        {
            if (float.IsNaN(width) || width <= 0f) return;
            if (!float.IsNaN(_reserved) && Mathf.Approximately(_reserved, width)) return;

            _reserved = width;
            _scroll.style.marginRight = width;
        }

        // Selecting a tab that is scrolled out of sight - the command palette and the selection
        // rules both do it - has to bring it back, or the editor changes what it is showing with no
        // visible tab to say so.
        private void ScrollActiveIntoView()
        {
            var index = _tabView.selectedTabIndex;
            if (index < 0 || index >= _header.hierarchy.childCount) return;

            _scroll.ScrollTo(_header.hierarchy.ElementAt(index));
        }

        public void Dispose()
        {
            if (_header == null) return;

            _tabView.activeTabChanged -= OnActiveTabChanged;

            if (_overlays != null)
                foreach (var overlay in _overlays)
                    overlay.UnregisterCallback<GeometryChangedEvent>(OnOverlayGeometry);

            _viewport.hierarchy.Insert(0, _header);
            _scroll.RemoveFromHierarchy();
        }
    }
}