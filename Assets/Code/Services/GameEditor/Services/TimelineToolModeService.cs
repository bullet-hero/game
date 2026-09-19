using System;
using BH.Services.GameEditor.Models;
using UniRx;

namespace BH.Services.GameEditor.Services
{
    // THE MODE IS PER-TIMELINE, one slot per TimelineToolScope, and it used to be one global
    // value. The argument for the global one was real and is answered rather than ignored: only
    // one tab is visible at a time, so a per-tab mode is invisible until the author switches -
    // and then the tool has silently changed under the cursor. What answers it is
    // EditorTimelineSettings.ToolResetOnTabChange, ON by default, which puts the tab arrived at
    // back on Selection (TimelineToolTabResetService). With it off the author has asked for the
    // opposite and each tab keeps what was last chosen on it - which is the whole point of the
    // split: a blade belongs to the timeline it cuts on, not to the editor.
    //
    // SNAPPING STAYS GLOBAL, both toggles. They are preferences about a GRID rather than tools:
    // the magnet asks "line this up with other content" and the beat toggle "line it up with the
    // music", and neither question changes because a different tab is up.
    //
    // What IS per-timeline in the older sense is which modes make sense at all (a keyframe point
    // has no span to trim and nothing to cut in half), and that is the mask Resolve takes: one
    // tested rule for "unsupported mode behaves as Selection" instead of a guard scattered across
    // six views.

    /// <summary>
    /// Single source of truth for the active timeline tool (the mutually-exclusive
    /// "timeline-tool-*" buttons) and whether snapping ("timeline-snap", independent toggle, on by
    /// default) applies. Session state, deliberately not persisted - same shape as
    /// <see cref="GizmosModeService"/>.
    /// </summary>
    public class TimelineToolModeService : IDisposable
    {
        // Beat snapping is its own toggle rather than more candidates under the magnet, because the
        // two answer different questions: the magnet lines things up with OTHER CONTENT (clip edges,
        // markers, the level's end), the beat grid lines them up with the MUSIC. An author placing a
        // clip against its neighbour and an author placing it on the downbeat want opposite things
        // from the same drag, and folding both into one button makes the nearer answer win.
        //
        // It starts ON, and its button lives in the Beat window rather than on the five timeline
        // toolbars. A level with no tempo map simply has no beats to offer, so the toggle costs
        // nothing until one exists; once one does, an author who went and set a grid wants the grid.
        // It used to start off, on the argument that a control doing nothing is better discovered by
        // pressing it - which traded one confusion for a worse one, a beat grid drawn across every
        // ruler that nothing snapped to.
        //
        // There is no subdivision setting, deliberately. It existed, cycling 1/1 through 1/8, and it
        // answered a question nobody asks: what an author snaps to is the grid they can SEE, and a
        // finer grid they cannot see is not a snapping preference but a different grid. Anything
        // finer than a beat is authored by moving the segment's own tempo, not by a second number
        // that silently multiplies it.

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
