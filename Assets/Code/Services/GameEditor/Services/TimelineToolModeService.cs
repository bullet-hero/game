using System;
using BH.Services.GameEditor.Models;
using UniRx;

namespace BH.Services.GameEditor.Services
{
    // The mode is PER-TIMELINE, one slot per TimelineToolScope (ToolResetOnTabChange answers "changed under
    // the cursor"). Snapping stays GLOBAL: both toggles are about a GRID. Modes a timeline cannot take behave
    // as Selection, via Resolve.

    /// <summary>
    /// The active timeline tool (mutually exclusive "timeline-tool-*" buttons) and whether snapping applies.
    /// Session state, not persisted, like GizmosModeService.
    /// </summary>
    public class TimelineToolModeService : IDisposable
    {
        // Beat snapping is its own toggle, not more candidates under the magnet: the magnet aligns to OTHER
        // CONTENT, the grid to the MUSIC. It starts ON and has no subdivision setting: you snap to the grid
        // you can SEE (Docs/Editor/TIMELINES.md).

        private static readonly int ScopeCount = System.Enum.GetValues(typeof(TimelineToolScope)).Length;

        private readonly TimelineToolMode[] _modes = new TimelineToolMode[ScopeCount];

        private readonly Subject<TimelineToolScope> _onModeChanged = new();
        private readonly Subject<bool> _onSnapChanged = new();
        private readonly Subject<bool> _onBeatSnapChanged = new();

        public bool SnapEnabled { get; private set; } = true;

        public bool BeatSnapEnabled { get; private set; } = true;

        /// <summary> Which scope moved. A view compares it against its own and re-reads
        /// <see cref="GetMode"/>; the mode is not carried, so there is one answer rather than
        /// an event payload that can disagree with the state behind it. </summary>
        public IObservable<TimelineToolScope> OnModeChanged => _onModeChanged;

        public IObservable<bool> OnSnapChanged => _onSnapChanged;
        public IObservable<bool> OnBeatSnapChanged => _onBeatSnapChanged;

        /// <summary> The tool chosen on one timeline. Selection until something else is. </summary>
        public TimelineToolMode GetMode(TimelineToolScope scope) => _modes[(int)scope];

        public void SetMode(TimelineToolScope scope, TimelineToolMode mode)
        {
            if (_modes[(int)scope] == mode) return;
            _modes[(int)scope] = mode;
            _onModeChanged.OnNext(scope);
        }

        /// <summary> Back to the tool a click means everywhere. What a tab change runs while
        /// ToolResetOnTabChange is on. </summary>
        public void ResetMode(TimelineToolScope scope) => SetMode(scope, TimelineToolMode.Selection);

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

        public void ToggleBeatSnap() => SetBeatSnap(!BeatSnapEnabled);

        public void SetBeatSnap(bool enabled)
        {
            if (BeatSnapEnabled == enabled) return;
            BeatSnapEnabled = enabled;
            _onBeatSnapChanged.OnNext(enabled);
        }

        /// <summary> One scope's mode, or Selection when the asking timeline can't honour it. </summary>
        public TimelineToolMode Resolve(TimelineToolScope scope, TimelineToolModeMask supported)
        {
            var mode = GetMode(scope);
            var flag = mode switch
            {
                TimelineToolMode.Edges => TimelineToolModeMask.Edges,
                TimelineToolMode.Scissors => TimelineToolModeMask.Scissors,
                TimelineToolMode.Marquee => TimelineToolModeMask.Marquee,
                _ => TimelineToolModeMask.Selection,
            };
            return (supported & flag) != 0 ? mode : TimelineToolMode.Selection;
        }

        public void Dispose()
        {
            _onModeChanged.Dispose();
            _onSnapChanged.Dispose();
            _onBeatSnapChanged.Dispose();
        }
    }
}
