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

        private readonly Subject<TimelineToolMode> _onModeChanged = new();
        private readonly Subject<bool> _onSnapChanged = new();
        private readonly Subject<bool> _onBeatSnapChanged = new();

        public TimelineToolMode ActiveMode { get; private set; } = TimelineToolMode.Selection;
        public bool SnapEnabled { get; private set; } = true;

        public bool BeatSnapEnabled { get; private set; } = true;

        public IObservable<TimelineToolMode> OnModeChanged => _onModeChanged;
        public IObservable<bool> OnSnapChanged => _onSnapChanged;
        public IObservable<bool> OnBeatSnapChanged => _onBeatSnapChanged;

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

        public void ToggleBeatSnap() => SetBeatSnap(!BeatSnapEnabled);

        public void SetBeatSnap(bool enabled)
        {
            if (BeatSnapEnabled == enabled) return;
            BeatSnapEnabled = enabled;
            _onBeatSnapChanged.OnNext(enabled);
        }

        /// <summary> The active mode, or Selection when the asking timeline can't honour it. </summary>
        public TimelineToolMode Resolve(TimelineToolModeMask supported)
        {
            var flag = ActiveMode switch
            {
                TimelineToolMode.Edges => TimelineToolModeMask.Edges,
                TimelineToolMode.Scissors => TimelineToolModeMask.Scissors,
                TimelineToolMode.Marquee => TimelineToolModeMask.Marquee,
                _ => TimelineToolModeMask.Selection,
            };
            return (supported & flag) != 0 ? ActiveMode : TimelineToolMode.Selection;
        }

        public void Dispose()
        {
            _onModeChanged.Dispose();
            _onSnapChanged.Dispose();
            _onBeatSnapChanged.Dispose();
        }
    }
}
