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
    // AND THE STRIP HAS TO BE ABLE TO OVERFLOW AT ALL, which the move above quietly took away. A
    // ScrollView stretches its content container to the viewport's width, so the header container
    // landed in a box with a definite width and its tab headers - flex-shrink 1, like every element
    // in UI Toolkit - squeezed themselves into it instead. Nothing overflowed, so nothing scrolled,
    // and TabView.UpdateButtons never showed its own arrows either, since it decides on the same
    // overflow: the timeline's last tab (Prefab) was squashed away on a small window with no way to
    // reach it, which is one cause reading as two defects. Style.uss' `.tab-header-scroll` rules pin
    // the container and every header at flex-shrink 0, which is what turns a squeeze back into an
    // overflow.
    //
    // COMPACTING COMES BEFORE SCROLLING, and it is the half that actually answers the timeline
    // strip: five tabs without captions are five icons, some 300 points, which fits in any window
    // this editor opens in - so the arrows become the answer to a case that no longer happens
    // rather than the everyday way to reach a tab. It is opt-in per strip because it is not always
    // available: a tab with no icon compacts to a blank button, so a strip has to ASK for it and
    // then prove every tab in it carries one.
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

        /// <summary> Tags the header container while it draws its icons alone, so Style.uss can hide
        /// the captions. A plain class-list entry, never matched by USS - the shape `safe-area-bleed`
        /// already has. </summary>
        public const string CompactClass = "tab-header--compact";

        private readonly TabView _tabView;
        private readonly VisualElement _viewport;
        private readonly VisualElement _header;
        private readonly ScrollView _scroll;
        private readonly string _overlayName;
        private readonly List<VisualElement> _overlays;

        // Null unless this strip may compact. Held as the TABS rather than as their headers, since
        // the caption a hidden header has to offer as a tooltip lives on the tab.
        private readonly List<Tab> _compactable;

        /// <summary> Width the strip took with its captions drawn, NaN until it has been laid out
        /// once. Both directions are decided against it - see TabStripFit. </summary>
        private float _expandedWidth = float.NaN;

        private bool _compact;

        /// <summary> Width currently held clear on the right, NaN while nothing has been measured. </summary>
        private float _reserved = float.NaN;

        /// <param name="overlayName"> Name of the element each tab lays over the right end of the
        /// header, or null for a TabView with no such overlay - the left and right panels, which
        /// then get the scrolling half of this and nothing else. </param>
        /// <param name="compactToIcons"> Whether the strip may drop its captions when it runs out of
        /// room. Ignored unless every tab in it carries an icon. </param>
        public TabHeaderScroll(TabView tabView, string overlayName = null, bool compactToIcons = false)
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

            if (compactToIcons && EveryTabHasAnIcon(_tabView))
            {
                _compactable = _tabView.Query<Tab>().ToList();
                _header.RegisterCallback<GeometryChangedEvent>(OnHeaderGeometry);
                _scroll.contentViewport.RegisterCallback<GeometryChangedEvent>(OnFrameGeometry);
            }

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

        // ONE ICONLESS TAB DISQUALIFIES THE WHOLE STRIP, not itself: a row of four icons and one
        // empty square says less than a row that simply scrolls.
        private static bool EveryTabHasAnIcon(TabView tabView)
        {
            var tabs = tabView.Query<Tab>().ToList();
            if (tabs.Count == 0) return false;

            foreach (var tab in tabs)
            {
                var icon = tab.iconImage;
                if (icon.texture == null && icon.sprite == null
                    && icon.renderTexture == null && icon.vectorImage == null)
                    return false;
            }
            return true;
        }

        // Only a measurement taken while the captions are drawn describes the expanded strip - one
        // taken in compact mode describes the icons, and a strip that remembered that number would
        // never find its way back to its captions.
        private void OnHeaderGeometry(GeometryChangedEvent evt)
        {
            if (TabStripFit.AcceptsMeasurement(evt.newRect.width, _compact))
                _expandedWidth = evt.newRect.width;

            EvaluateCompact();
        }

        private void OnFrameGeometry(GeometryChangedEvent evt) => EvaluateCompact();

        private void EvaluateCompact()
        {
            if (_compactable == null) return;

            var compact = TabStripFit.ShouldCompact(
                _expandedWidth, _scroll.contentViewport.layout.width, _compact);
            if (compact == _compact) return;

            _compact = compact;
            _header.EnableInClassList(CompactClass, compact);
            ApplyTooltips();
        }

        // A caption has to stay reachable once it stops being drawn, and a Tab authors no tooltip of
        // its own that would do it - a `tooltip` attribute in UXML lands on the tab's CONTENT, not
        // on the button in the strip. Read off Tab.label at the moment it is applied, so it carries
        // whatever the localized binding has last written there.
        private void ApplyTooltips()
        {
            foreach (var tab in _compactable)
            {
                var header = tab.tabHeader;
                if (header == null) continue;

                var wanted = _compact ? tab.label : null;
                if (header.tooltip != wanted) header.tooltip = wanted;
            }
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

            if (_compactable != null)
            {
                _header.UnregisterCallback<GeometryChangedEvent>(OnHeaderGeometry);
                _scroll.contentViewport.UnregisterCallback<GeometryChangedEvent>(OnFrameGeometry);
                _header.RemoveFromClassList(CompactClass);
            }

            if (_overlays != null)
                foreach (var overlay in _overlays)
                    overlay.UnregisterCallback<GeometryChangedEvent>(OnOverlayGeometry);

            _viewport.hierarchy.Insert(0, _header);
            _scroll.RemoveFromHierarchy();
        }
    }
}