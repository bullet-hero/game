#if UNITY_EDITOR || BH_PROFILING
using System.Collections.Generic;
using BH.Services.Root.Utils;
using BH.Services.Shared;
using BH.Services.Shared.Profiling;
using BH.Shared.Profiling;
using SimpleUITK;
using UnityEngine;
using VContainer.Unity;

namespace BH.Services.Root.Services
{
    // THE WHOLE TYPE IS BEHIND THE GATE, which is what makes "profiling costs a player nothing" true
    // by construction rather than by measurement: in a release build this file is empty, RootScope
    // never registers it, and there is no service to tick. The same reason `Specifics.Steam` compiles
    // out of a non-Steam build instead of checking a flag.
    //
    // WHY THIS EXISTS AT ALL. UI Toolkit's per-frame panel walk visits every element in the tree,
    // hidden subtrees included, and it happens INSIDE the engine - no marker this project can place
    // wraps it, so the Profiler shows the cost under `UpdatePanels` with nothing to attribute it to.
    // The size of the tree is what explains that number, and counting is the only way to get it.
    // Measured by hand before this existed: 18 318 elements on the editor screen, 18 211 of them in
    // closed windows, worth 4.6 ms of main thread. Docs/Plans/UI_PANEL_COST_PLAN.md is the record.
    //
    // THE FLAG GATES THE WALK, NOT THE LABEL - the rule InterfaceSettings already states for the
    // overlay's level block, and it matters more here: this walk is O(elements) over a tree that
    // routinely holds eighteen thousand of them. Off, nothing is counted.

    /// <summary> Counts what the UI Toolkit panel holds, slowly, while the overlay asks for it. </summary>
    public class PanelCensusService : ITickable
    {
        // Two seconds rather than the overlay's one: a tree changes when a screen or a window opens,
        // which is a human-scale event, and this walk is an order of magnitude heavier than the level
        // walk that already runs at one second.
        private const float Interval = 2f;

        private readonly GameData _gameData;
        private readonly ScreenPanel _panel;
        private readonly ViewManager _views;

        private readonly List<ViewCensusEntry> _entries = new(64);

        private float _elapsed;

        /// <summary> Elements in the whole panel as of the last census. </summary>
        public int Elements { get; private set; }

        /// <summary> How many of those sit inside a subtree hidden with <c>display: none</c>. </summary>
        public int HiddenElements { get; private set; }

        /// <summary> Registered views whose subtree is currently out of the panel. </summary>
        public int DetachedViews { get; private set; }

        /// <summary> One entry per registered view, heaviest first. Subtrees NEST, so these do not
        /// sum to <see cref="Elements"/> - each answers "what does this view hold". </summary>
        public IReadOnlyList<ViewCensusEntry> Views => _entries;

        public PanelCensusService(GameData gameData, ScreenPanel panel, ViewManager views)
        {
            _gameData = gameData;
            _panel = panel;
            _views = views;
        }

        public void Tick()
        {
            if (!_gameData.Settings.Interface.StatsProfiling)
            {
                // Cleared rather than left stale: switching the block off and on again must not show
                // numbers from before whatever the author changed in between.
                _elapsed = 0f;
                if (_entries.Count > 0) Clear();
                return;
            }

            _elapsed += Time.unscaledDeltaTime;
            if (_elapsed < Interval) return;
            _elapsed = 0f;

            Collect();
        }

        private void Collect()
        {
            if (_panel?.Root == null) return;

            Profile.BeginCensus();

            PanelCensus.Count(_panel.Root, out var total, out var hidden);
            Elements = total;
            HiddenElements = hidden;

            PanelCensus.Collect(_views.Registry.Values, _entries);

            var detached = 0;
            for (var i = 0; i < _entries.Count; i++)
                if (_entries[i].Detached)
                    detached++;
            DetachedViews = detached;

            // Sorted here rather than by the reader: the overlay shows the top few, and "which view
            // holds the most" is the one question this whole service exists to answer.
            _entries.Sort(static (a, b) => b.Elements.CompareTo(a.Elements));

            // Published as profiler counters as well as kept for the overlay: on a phone the overlay
            // is the only comfortable readout, but a `.raw` capture is what can be compared between
            // two runs, and a counter is the only form that survives into one.
            Profile.ReportPanelCensus(Elements, HiddenElements, DetachedViews);

            Profile.EndCensus();
        }

        private void Clear()
        {
            _entries.Clear();
            Elements = 0;
            HiddenElements = 0;
            DetachedViews = 0;
        }
    }
}
#endif