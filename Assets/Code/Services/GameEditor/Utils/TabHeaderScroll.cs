using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Utils
{
    // A TabView header has a FIXED width and the editor's strips carry a `#timeline-buttons` overlay: THE
    // BUTTONS WIN (a right margin measured off the overlay), THE TABS SCROLL (a ScrollView, content pinned
    // flex-shrink 0), COMPACTING COMES FIRST. Reasoning: Docs/Editor/EDITOR_VIEWS.md.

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

        // A caption must stay reachable once not drawn, and a UXML `tooltip` on a Tab lands on its CONTENT,
        // not the strip button: read off Tab.label when applied, so it carries the localized text.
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