using System;
using BH.Services.GameEditor.Models;
using UniRx;

namespace BH.Services.GameEditor.Services
{
    // The mode is GLOBAL rather than one per timeline, and that is the whole reason this is a
    // service instead of a field on BaseTimelineView. Only one tab of the bottom panel is visible
    // at a time, so a per-tab mode is invisible until the author switches tabs - and then the tool
    // silently changes under the cursor. Every tab renders the same value in its own copy of
    // "timeline-buttons", so the state stays readable after a switch.
    //
    // What IS per-timeline is which modes make sense at all (a keyframe point has no span to trim
    // and nothing to cut in half), and that is the mask Resolve takes: one tested rule for
    // "unsupported mode behaves as Selection" instead of a guard scattered across five views.

    /// <summary>
    /// Single source of truth for the active timeline tool (the mutually-exclusive
    /// "timeline-tool-*" buttons) and whether snapping ("timeline-snap", independent toggle, on by
    /// default) applies. Session state, deliberately not persisted - same shape as
    /// <see cref="GizmosModeService"/>.
    /// </summary>
    public class TimelineToolModeService : IDisposable
    {
        private readonly Subject<TimelineToolMode> _onModeChanged = new();
        private readonly Subject<bool> _onSnapChanged = new();

        public TimelineToolMode ActiveMode { get; private set; } = TimelineToolMode.Selection;
        public bool SnapEnabled { get; private set; } = true;

        public IObservable<TimelineToolMode> OnModeChanged => _onModeChanged;
        public IObservable<bool> OnSnapChanged => _onSnapChanged;

        public void SetMode(TimelineToolMode mode)
        {
            if (ActiveMode == mode) return;
            ActiveMode = mode;
            _onModeChanged.OnNext(mode);
        }

        public void ToggleSnap()
        {
            SnapEnabled = !SnapEnabled;
            _onSnapChanged.OnNext(SnapEnabled);
        }

        public void SetSnap(bool enabled)
        {
            if (SnapEnabled == enabled) return;
            SnapEnabled = enabled;
            _onSnapChanged.OnNext(SnapEnabled);
        }

        /// <summary> The active mode, or Selection when the asking timeline can't honour it. </summary>
        public TimelineToolMode Resolve(TimelineToolModeMask supported)
        {
            var flag = ActiveMode switch
            {
                TimelineToolMode.Trim => TimelineToolModeMask.Trim,
                TimelineToolMode.Blade => TimelineToolModeMask.Blade,
                _ => TimelineToolModeMask.Selection,
            };
            return (supported & flag) != 0 ? ActiveMode : TimelineToolMode.Selection;
        }

        public void Dispose()
        {
            _onModeChanged.Dispose();
            _onSnapChanged.Dispose();
        }
    }
}
